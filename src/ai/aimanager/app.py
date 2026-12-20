"""HTTP API of the AI service. Only the Spring game server calls it (shared internal token).

POST /v1/chat       one question -> answer, action button, evidence, usage
POST /v1/feedback   thumbs up/down for a trace
POST /internal/reindex  re-chunk the corpus and sync changed chunks into Qdrant
GET  /health
Run:  uvicorn aimanager.app:app --host 0.0.0.0 --port 8765
"""

from __future__ import annotations

import hmac
import logging
from contextlib import asynccontextmanager
from typing import Any, Literal

from fastapi import Depends, FastAPI, Header, HTTPException
from pydantic import BaseModel, Field

from aimanager.games import MUSICTYCOON
from aimanager.service import Service, build
from aimanager.settings import get_settings
from aimanager.tools import snapshot as snap

log = logging.getLogger("aimanager")


class ChatRequest(BaseModel):
    conversationId: str = Field(min_length=1, max_length=64)
    message: str = Field(min_length=1, max_length=400)
    token: str = Field(default="", description="per-question read-only game token (scope ai-read); online game only")
    userKey: str = Field(min_length=1, max_length=64, description="opaque per-user key; hashed before tracing")
    entry: str = Field(default="", max_length=32)
    game: Literal["musictycoon", "artiston"] = MUSICTYCOON
    snapshot: dict[str, Any] | None = Field(default=None, description="ARTIST ON only: state summary from the app")


class Evidence(BaseModel):
    id: str
    section: str


class ChatResponse(BaseModel):
    answer: str
    outcome: str
    route: str | None
    action: dict[str, str] | None
    evidence: list[Evidence]
    tools: list[str]
    usage: dict[str, Any]
    latencyMs: float
    traceId: str
    corpusVersion: str


class FeedbackRequest(BaseModel):
    traceId: str = Field(min_length=1, max_length=64)
    score: int = Field(ge=-1, le=1)
    reason: str | None = Field(default=None, max_length=200)


_service: Service | None = None


def service() -> Service:
    if _service is None:
        raise HTTPException(503, "not ready")
    return _service


def set_service(svc: Service) -> None:
    global _service
    _service = svc


def internal_auth(x_internal_token: str = Header(default="")) -> None:
    expected = service().settings.internal_token
    if not hmac.compare_digest(x_internal_token.encode(), expected.encode()):
        raise HTTPException(401, "bad internal token")


@asynccontextmanager
async def lifespan(_: FastAPI):
    if _service is None:
        svc = build(get_settings())
        log.info("reindex: %s", svc.reindex())
        set_service(svc)
    yield
    if _service is not None:
        _service.tracer.flush()


app = FastAPI(title="AI 매니저", lifespan=lifespan)


@app.get("/health")
def health() -> dict[str, Any]:
    svc = _service
    return {"status": "UP" if svc else "STARTING", "corpusVersion": svc.corpus_version if svc else None,
            "games": sorted(svc.graphs) if svc else []}


@app.post("/v1/chat", response_model=ChatResponse, dependencies=[Depends(internal_auth)])
async def chat(req: ChatRequest) -> ChatResponse:
    svc = service()
    graph = svc.graphs.get(req.game)
    if graph is None:
        raise HTTPException(404, "game not served")
    snapshot = None
    if graph.profile.uses_snapshot:
        if req.snapshot is not None:
            try:
                snapshot = snap.validate(req.snapshot)
            except snap.SnapshotError as e:
                raise HTTPException(422, f"bad snapshot: {e}") from e
        # No snapshot is allowed: rule questions still work, state questions get the "reopen the app" fallback.
    elif not req.token:
        raise HTTPException(422, "token required")
    key = f"{req.game}:{req.userKey}:{req.conversationId}"
    history = svc.memory.get(key)
    state = await graph.run(req.message, history, req.token, req.entry, svc.settings.graph_timeout_seconds,
                            snapshot=snapshot)
    if state.get("outcome") == "answered":
        svc.memory.append(key, req.message, state["answer"])
    usage = state.get("usage") or []
    totals = {
        "calls": len(usage),
        "inputTokens": sum(u["input"] for u in usage),
        "outputTokens": sum(u["output"] for u in usage),
        "cacheReadTokens": sum(u["cache_read"] for u in usage),
        "costUsd": round(sum(u["cost_usd"] for u in usage), 6),
    }
    state["game"] = req.game
    trace_id = svc.tracer.new_trace_id()
    svc.tracer.record(trace_id, svc.tracer.user_hash(req.userKey), req.conversationId, state)
    draft = state.get("draft") or {}
    used = set(draft.get("evidence") or [])
    chunks = state.get("chunks") or []
    evidence = [Evidence(id=c["id"], section=c["section"]) for c in chunks if c["id"] in used]
    return ChatResponse(
        answer=state.get("answer", ""), outcome=state.get("outcome", "fallback"),
        route=(state.get("plan") or {}).get("route"), action=state.get("action"), evidence=evidence,
        tools=[r["name"] for r in state.get("tool_results") or [] if r["ok"]], usage=totals,
        latencyMs=state.get("total_ms", 0.0), traceId=trace_id, corpusVersion=svc.versions.get(req.game, ""),
    )


@app.post("/v1/feedback", dependencies=[Depends(internal_auth)])
def feedback(req: FeedbackRequest) -> dict[str, bool]:
    service().tracer.feedback(req.traceId, req.score, req.reason)
    return {"ok": True}


@app.post("/internal/reindex", dependencies=[Depends(internal_auth)])
def reindex() -> dict[str, Any]:
    return service().reindex()
