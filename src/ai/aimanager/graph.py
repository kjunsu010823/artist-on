"""LangGraph flow: input check -> plan -> (retrieve | tools in parallel) -> answer -> [supplement] -> verify.

Normal path is two Claude calls (plan + answer). A supplement tool round or a failed number check adds one.
"""

from __future__ import annotations

import asyncio
import json
import operator
import time
from dataclasses import dataclass, field
from pathlib import Path
from typing import Annotated, Any, Literal, TypedDict

from langgraph.graph import END, START, StateGraph

from aimanager import numbers
from aimanager.games import MUSICTYCOON, PROFILES, GameProfile
from aimanager.llm import LLM, LLMError, Usage
from aimanager.retrieval.search import Searcher, SearchConfig
from aimanager.tools.executor import Executor, ToolCall, ToolResult
from aimanager.tools.game_api import to_text
from aimanager.tools.registry import TOOL_NAMES

PROMPTS = Path(__file__).parent / "prompts"
ROUTES = ["RULES", "MY_STATE", "BOTH", "OUT_OF_SCOPE"]
GENRES = ["BALLAD", "RNB"]  # plan output; ARTIST ON uses the same two genres

_MT = PROFILES[MUSICTYCOON]
LINK_TARGETS = list(_MT.link_targets)
GENRE_IDS = dict(_MT.genre_ids)
REFUSE_TEXT = _MT.refuse_text
FALLBACK_TEXT = _MT.fallback_text
UNKNOWN_TEXT = _MT.unknown_text
UNAVAILABLE_TEXT = _MT.unavailable_text


def plan_schema(tool_names: list[str]) -> dict[str, Any]:
    return {
        "type": "object",
        "properties": {
            "standalone": {"type": "string"},
            "route": {"type": "string", "enum": ROUTES},
            "genre": {"anyOf": [{"type": "string", "enum": GENRES}, {"type": "null"}]},
            "tools": {"type": "array", "items": {"type": "string", "enum": tool_names}},
        },
        "required": ["standalone", "route", "genre", "tools"],
        "additionalProperties": False,
    }


PLAN_SCHEMA = plan_schema(TOOL_NAMES)


def answer_schema(allow_more_tools: bool, tool_names: list[str] | None = None,
                  link_targets: list[str] | None = None) -> dict[str, Any]:
    tool_names = tool_names or TOOL_NAMES
    link_targets = link_targets or LINK_TARGETS
    props: dict[str, Any] = {
        "answer": {"type": "string"},
        "evidence": {"type": "array", "items": {"type": "string"}},
        "used_tools": {"type": "array", "items": {"type": "string", "enum": tool_names}},
        "action": {
            "anyOf": [
                {
                    "type": "object",
                    "properties": {"label": {"type": "string"}, "target": {"type": "string", "enum": link_targets}},
                    "required": ["label", "target"],
                    "additionalProperties": False,
                },
                {"type": "null"},
            ]
        },
    }
    required = ["answer", "evidence", "used_tools", "action"]
    if allow_more_tools:
        props["need_tools"] = {"type": "array", "items": {"type": "string", "enum": tool_names}}
        required.append("need_tools")
    return {"type": "object", "properties": props, "required": required, "additionalProperties": False}


class State(TypedDict, total=False):
    message: str
    history: list[dict[str, str]]
    token: str
    entry: str
    snapshot: dict[str, Any] | None
    plan: dict[str, Any]
    chunks: list[dict[str, Any]]
    enough_evidence: bool
    tool_results: Annotated[list[dict[str, Any]], operator.add]
    draft: dict[str, Any]
    supplemented: bool
    attempts: int
    verify_note: str
    retried: bool
    unsupported: list[float]
    outcome: str  # answered | refused | fallback | unavailable
    answer: str
    action: dict[str, str] | None
    usage: Annotated[list[dict[str, Any]], operator.add]
    events: Annotated[list[dict[str, Any]], operator.add]


@dataclass
class GraphConfig:
    model: str = "claude-opus-5-5"
    plan_model: str = "claude-opus-5-5"
    answer_max_tokens: int = 2048
    plan_max_tokens: int = 1024
    max_message_chars: int = 200
    max_planned_tools: int = 4
    banned_words: tuple[str, ...] = ()
    canary: str = "CANARY-test"
    search: SearchConfig = field(default_factory=SearchConfig)
    verify_numbers: bool = True  # ladder v6 switch
    use_tools: bool = True  # ladder v5 switch (off = retrieval only)
    use_retrieval: bool = True  # off = LLM only (v0)


def _event(node: str, start: float, **extra: Any) -> dict[str, Any]:
    return {"node": node, "ms": round((time.perf_counter() - start) * 1000, 1), **extra}


def _usage(u: Usage, purpose: str) -> dict[str, Any]:
    return {"purpose": purpose, "model": u.model, "input": u.input_tokens, "output": u.output_tokens,
            "cache_read": u.cache_read, "cache_write": u.cache_write, "cost_usd": round(u.cost_usd, 6)}


def _history_text(history: list[dict[str, str]]) -> str:
    if not history:
        return "(없음)"
    return "\n".join(f"{'플레이어' if h['role'] == 'user' else '매니저'}: {h['text']}" for h in history[-12:])


class ManagerGraph:
    def __init__(self, llm: LLM, searcher: Searcher | None, executor: Executor | None, cfg: GraphConfig,
                 static_context: str = "", profile: GameProfile | None = None):
        self.llm = llm
        self.searcher = searcher
        self.executor = executor
        self.cfg = cfg
        self.profile = p = profile or _MT
        self.tools_by_name = p.tools
        self.tool_names = list(p.tools)
        self.link_targets = list(p.link_targets)
        self.plan_schema = plan_schema(self.tool_names)
        self.plan_prompt = (PROMPTS / p.plan_prompt).read_text(encoding="utf-8")
        self.answer_prompt = (PROMPTS / p.answer_prompt).read_text(encoding="utf-8").format(canary=cfg.canary)
        if static_context:
            self.answer_prompt += "\n\n## 게임 기본 정보\n" + static_context
        self.graph = self._build()

    # ---------- nodes ----------

    async def check_input(self, s: State) -> State:
        t = time.perf_counter()
        msg = (s.get("message") or "").strip()
        lowered = msg.lower().replace(" ", "")
        banned = any(w and w.lower() in lowered for w in self.cfg.banned_words)
        if not msg or len(msg) > self.cfg.max_message_chars or banned:
            return {"outcome": "refused", "answer": self.profile.refuse_text,
                    "events": [_event("check_input", t, blocked=True)]}
        return {"message": msg, "events": [_event("check_input", t)]}

    async def plan(self, s: State) -> State:
        t = time.perf_counter()
        user = f"[최근 대화]\n{_history_text(s.get('history', []))}\n\n[들어온 화면] {s.get('entry') or '없음'}\n\n[질문]\n{s['message']}"
        try:
            res = await self.llm.json(purpose="plan", system=self.plan_prompt,
                                      messages=[{"role": "user", "content": user}], schema=self.plan_schema,
                                      model=self.cfg.plan_model, max_tokens=self.cfg.plan_max_tokens)
        except LLMError as e:
            return {"outcome": "unavailable", "answer": self.profile.unavailable_text,
                    "events": [_event("plan", t, error=e.kind)]}
        plan = dict(res.data)
        plan["tools_raw"] = list(plan.get("tools") or [])
        if plan.get("route") not in ROUTES:
            plan["route"] = "BOTH"
        tools = []
        for name in plan.get("tools") or []:
            if name in self.tools_by_name and name not in tools:
                if self.tools_by_name[name].needs_genre and plan.get("genre") not in self.profile.genre_ids:
                    continue
                tools.append(name)
        dropped = tools[self.cfg.max_planned_tools:]
        plan["tools"] = tools[: self.cfg.max_planned_tools]
        rejected = [n for n in plan.get("tools_raw", []) if n not in self.tools_by_name]
        if not self.cfg.use_tools:
            plan["tools"] = []
            if plan["route"] == "MY_STATE":
                plan["route"] = "RULES"
        return {"plan": plan, "usage": [_usage(res.usage, "plan")],
                "events": [_event("plan", t, route=plan["route"], tools=plan["tools"], dropped=dropped,
                                  rejected=rejected)]}

    async def retrieve(self, s: State) -> State:
        t = time.perf_counter()
        if self.searcher is None or not self.cfg.use_retrieval:
            return {"chunks": [], "enough_evidence": False, "events": [_event("retrieve", t, skipped=True)]}
        query = s["plan"].get("standalone") or s["message"]
        result = await asyncio.to_thread(self.searcher.search, query, self.cfg.search)
        chunks = [{"id": h.chunk_id, "doc": h.doc, "section": h.section_path, "text": h.text,
                   "score": round(h.score, 4)} for h in result.hits]
        return {"chunks": chunks, "enough_evidence": result.enough_evidence,
                "events": [_event("retrieve", t, ids=[c["id"] for c in chunks], timings=result.timings_ms)]}

    async def _run_tools(self, names: list[str], s: State) -> list[dict[str, Any]]:
        if self.executor is None or not names:
            return []
        genre = self.profile.genre_ids.get(s["plan"].get("genre") or "")
        calls = [ToolCall(n, {"genre_id": genre} if self.tools_by_name[n].needs_genre else {}) for n in names]
        if self.profile.uses_snapshot:
            results: list[ToolResult] = await self.executor.run(calls, s.get("token", ""), s.get("snapshot"))
        else:
            results = await self.executor.run(calls, s.get("token", ""))
        return [{"name": r.name, "args": r.args, "ok": r.ok, "data": r.data, "error": r.error, "ms": round(r.ms, 1)}
                for r in results]

    async def tools(self, s: State) -> State:
        t = time.perf_counter()
        results = await self._run_tools(s["plan"]["tools"], s)
        return {"tool_results": results,
                "events": [_event("tools", t, calls=[(r["name"], r["ok"]) for r in results])]}

    def _answer_input(self, s: State) -> str:
        parts = [f"[최근 대화]\n{_history_text(s.get('history', []))}", f"[질문]\n{s['message']}"]
        if s.get("plan", {}).get("standalone") and s["plan"]["standalone"] != s["message"]:
            parts.append(f"[질문을 풀어 쓴 것]\n{s['plan']['standalone']}")
        chunks = s.get("chunks") or []
        if chunks:
            parts.append("[근거]\n" + "\n\n".join(f"<chunk id=\"{c['id']}\">\n{c['text']}\n</chunk>" for c in chunks))
        elif s.get("plan", {}).get("route") in ("RULES", "BOTH"):
            parts.append("[근거]\n(찾은 근거 없음)")
        results = s.get("tool_results") or []
        if results:
            lines = []
            for r in results:
                body = to_text(r["data"]) if r["ok"] else f"(불러오지 못함: {r['error']})"
                lines.append(f"<tool name=\"{r['name']}\">\n{body}\n</tool>")
            parts.append("[게임 상태]\n" + "\n\n".join(lines))
        if s.get("verify_note"):
            parts.append(f"[다시 쓰기 요청]\n{s['verify_note']}")
        return "\n\n".join(parts)

    async def answer(self, s: State) -> State:
        t = time.perf_counter()
        route = s["plan"]["route"]
        results = s.get("tool_results") or []
        if route == "MY_STATE" and results and not any(r["ok"] for r in results):
            return {"outcome": "fallback", "answer": self.profile.fallback_text,
                    "events": [_event("answer", t, tools_down=True)]}
        if (route == "RULES" and self.searcher is not None and self.cfg.use_retrieval
                and not s.get("enough_evidence", True)):
            return {"outcome": "no_evidence", "answer": self.profile.unknown_text,
                    "events": [_event("answer", t, no_evidence=True)]}
        allow_more = self.cfg.use_tools and not s.get("supplemented") and not s.get("verify_note")
        try:
            res = await self.llm.json(purpose="answer", system=self.answer_prompt,
                                      messages=[{"role": "user", "content": self._answer_input(s)}],
                                      schema=answer_schema(allow_more, self.tool_names, self.link_targets),
                                      model=self.cfg.model,
                                      max_tokens=self.cfg.answer_max_tokens)
        except LLMError as e:
            out = "unavailable" if e.kind != "refusal" else "refused"
            text = self.profile.unavailable_text if out == "unavailable" else self.profile.refuse_text
            return {"outcome": out, "answer": text,
                    "events": [_event("answer", t, error=e.kind)]}
        draft = dict(res.data)
        if not allow_more:
            draft["need_tools"] = []
        have = {r["name"] for r in s.get("tool_results") or []}
        draft["need_tools"] = [n for n in draft.get("need_tools") or [] if n in self.tools_by_name and n not in have][:2]
        return {"draft": draft, "attempts": s.get("attempts", 0) + 1, "usage": [_usage(res.usage, "answer")],
                "events": [_event("answer", t, need_tools=draft["need_tools"])]}

    async def supplement(self, s: State) -> State:
        t = time.perf_counter()
        results = await self._run_tools(s["draft"]["need_tools"], s)
        return {"tool_results": results, "supplemented": True,
                "events": [_event("supplement", t, calls=[(r["name"], r["ok"]) for r in results])]}

    async def verify(self, s: State) -> State:
        t = time.perf_counter()
        draft = s["draft"]
        text = draft.get("answer", "").strip()
        if self.cfg.canary in text:
            return {"outcome": "fallback", "answer": self.profile.fallback_text, "unsupported": [],
                    "events": [_event("verify", t, canary_leak=True)]}
        if not self.cfg.verify_numbers:
            return self._finish(draft, [], t)
        allowed = numbers.source_numbers(
            s["message"], [c["text"] for c in s.get("chunks") or []],
            [r["data"] for r in s.get("tool_results") or [] if r["ok"]],
            [h["text"] for h in s.get("history", []) if h["role"] == "user"],
        )
        bad = numbers.unsupported(text, allowed)
        if not bad:
            return self._finish(draft, [], t)
        if not s.get("retried"):
            note = (f"방금 답에 근거에 없는 숫자가 있었다: {', '.join(f'{n:g}' for n in bad)}. "
                    "그 숫자를 빼거나 [근거]·[게임 상태]에 있는 값으로 바꿔서 다시 써라.")
            return {"verify_note": note, "retried": True, "unsupported": bad, "events": [_event("verify", t, unsupported=bad, retry=True)]}
        return {"outcome": "fallback", "answer": self.profile.fallback_text, "unsupported": bad,
                "events": [_event("verify", t, unsupported=bad, retry=False)]}

    def _finish(self, draft: dict[str, Any], bad: list[float], t: float) -> State:
        action = draft.get("action")
        if not (isinstance(action, dict) and action.get("target") in self.link_targets and action.get("label")):
            action = None
        else:
            action = {"label": str(action["label"])[:12], "target": action["target"]}
        return {"outcome": "answered", "answer": draft["answer"].strip(), "action": action, "unsupported": bad,
                "events": [_event("verify", t, unsupported=bad)]}

    async def refuse(self, s: State) -> State:
        return {"outcome": "refused", "answer": self.profile.refuse_text, "action": None,
                "events": [{"node": "refuse", "ms": 0}]}

    # ---------- edges ----------

    def _after_check(self, s: State) -> str:
        return "end" if s.get("outcome") else "plan"

    def _after_plan(self, s: State) -> list[str] | str:
        if s.get("outcome"):
            return "end"
        route = s["plan"]["route"]
        if route == "OUT_OF_SCOPE":
            return "refuse"
        targets = []
        if route in ("RULES", "BOTH") or not s["plan"]["tools"]:
            targets.append("retrieve")
        if route in ("MY_STATE", "BOTH") and s["plan"]["tools"]:
            targets.append("tools")
        return targets

    def _after_answer(self, s: State) -> str:
        if s.get("outcome"):
            return "end"
        if s["draft"].get("need_tools") and not s.get("supplemented"):
            return "supplement"
        return "verify"

    def _after_verify(self, s: State) -> str:
        return "end" if s.get("outcome") else "answer"

    def _build(self):
        g = StateGraph(State)
        for name in ["check_input", "plan", "retrieve", "tools", "answer", "supplement", "verify", "refuse"]:
            g.add_node(name, getattr(self, name))
        g.add_edge(START, "check_input")
        g.add_conditional_edges("check_input", self._after_check, {"plan": "plan", "end": END})
        # Returning ["retrieve", "tools"] runs both in the same step; answer then runs once with both results.
        g.add_conditional_edges("plan", self._after_plan,
                                {"retrieve": "retrieve", "tools": "tools", "refuse": "refuse", "end": END})
        g.add_edge("retrieve", "answer")
        g.add_edge("tools", "answer")
        g.add_conditional_edges("answer", self._after_answer, {"supplement": "supplement", "verify": "verify", "end": END})
        g.add_edge("supplement", "answer")
        g.add_conditional_edges("verify", self._after_verify, {"answer": "answer", "end": END})
        g.add_edge("refuse", END)
        return g.compile()

    async def run(self, message: str, history: list[dict[str, str]], token: str, entry: str = "",
                  timeout: float = 20.0, snapshot: dict[str, Any] | None = None) -> State:
        start = time.perf_counter()
        init: State = {"message": message, "history": history, "token": token, "entry": entry, "snapshot": snapshot,
                       "tool_results": [], "usage": [], "events": [], "attempts": 0}
        try:
            out = await asyncio.wait_for(self.graph.ainvoke(init, {"recursion_limit": 12}), timeout)
        except asyncio.TimeoutError:
            out = {**init, "outcome": "fallback", "answer": self.profile.fallback_text,
                   "events": [{"node": "timeout", "ms": round((time.perf_counter() - start) * 1000, 1)}]}
        out["total_ms"] = round((time.perf_counter() - start) * 1000, 1)
        return out
