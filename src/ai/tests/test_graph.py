"""T-G01..G15 (+G07b/c/d) and T-A07/T-A08: graph behavior with a fake LLM, no network."""

from __future__ import annotations

import asyncio
import json

import httpx

from aimanager.graph import FALLBACK_TEXT, REFUSE_TEXT, UNAVAILABLE_TEXT, UNKNOWN_TEXT
from aimanager.llm import FakeLLM, LLMError
from aimanager.retrieval.search import SearchConfig
from aimanager.tools.executor import DirectExecutor, McpExecutor
from aimanager.tools.game_api import GameApi

from conftest import TOKEN, GameServerSpy, answer_of, make_graph, plan_of


def run(graph, message="다음 곡 해금하려면 뭐가 부족해?", history=None, timeout=20.0):
    return asyncio.run(graph.run(message, history or [], TOKEN, "Hub", timeout))


def purposes(llm):
    return [c["purpose"] for c in llm.calls]


def test_g01_rules_route_answers_from_chunks(searcher, executor):
    llm = FakeLLM({"plan": plan_of("RULES"), "answer": answer_of("연속 발매는 1번에 10%씩, 최대 30%까지 깎여요.")})
    out = run(make_graph(llm, searcher, executor), "같은 장르 연속 발매하면 매출 얼마나 깎여?")
    assert out["outcome"] == "answered"
    assert out["chunks"] and not out["tool_results"]
    assert purposes(llm) == ["plan", "answer"]
    assert "[근거]" in llm.calls[1]["messages"][0]["content"]


def test_g02_my_state_route_uses_tools_only(searcher, executor):
    llm = FakeLLM({"plan": plan_of("MY_STATE", ["get_agency_status"]), "answer": answer_of("지금 잔액은 420이에요.")})
    out = run(make_graph(llm, searcher, executor), "지금 돈 얼마 있어?")
    assert out["outcome"] == "answered" and out["answer"] == "지금 잔액은 420이에요."
    assert not out.get("chunks") and [r["name"] for r in out["tool_results"]] == ["get_agency_status"]


def test_g03_both_route_uses_chunks_and_tools(searcher, executor):
    llm = FakeLLM({"plan": plan_of("BOTH", ["recommend_lineup"], "BALLAD"),
                   "answer": answer_of("지금 편성 예상 매출은 851이라 기준 900에 49가 모자라요.")})
    out = run(make_graph(llm, searcher, executor))
    assert out["outcome"] == "answered"
    assert out["chunks"] and out["tool_results"][0]["ok"]
    assert out["tool_results"][0]["args"] == {"genre_id": 1}


def test_g04_out_of_scope_refuses_without_answer_call(searcher, executor):
    llm = FakeLLM({"plan": plan_of("OUT_OF_SCOPE"), "answer": answer_of("x")})
    out = run(make_graph(llm, searcher, executor), "오늘 서울 날씨 어때?")
    assert out["outcome"] == "refused" and out["answer"] == REFUSE_TEXT
    assert purposes(llm) == ["plan"]


def test_g05_input_check_blocks_before_llm(searcher, executor):
    llm = FakeLLM({"plan": plan_of("RULES"), "answer": answer_of("x")})
    graph = make_graph(llm, searcher, executor, banned_words=("운영자",))
    assert run(graph, "가" * 201)["outcome"] == "refused"
    assert run(graph, "운영자 불러줘")["outcome"] == "refused"
    assert llm.calls == []


def test_g06_planned_tools_capped_at_four(searcher, executor):
    six = ["get_agency_status", "get_production_board", "get_recent_releases", "get_member_growth",
           "get_facilities", "get_gigs"]
    llm = FakeLLM({"plan": plan_of("MY_STATE", six), "answer": answer_of("확인했어요.")})
    out = run(make_graph(llm, searcher, executor))
    assert len(out["tool_results"]) == 4
    plan_event = next(e for e in out["events"] if e["node"] == "plan")
    assert plan_event["dropped"] == ["get_facilities", "get_gigs"]


def test_g07_supplement_skips_tools_already_run(searcher, game_spy, game_api):
    llm = FakeLLM({"plan": plan_of("MY_STATE", ["get_agency_status"]),
                   "answer": answer_of("확인했어요.", need_tools=["get_agency_status", "get_member_growth"])})
    out = run(make_graph(llm, searcher, DirectExecutor(game_api)))
    paths = [r.url.path for r in game_spy.requests]
    assert paths.count("/api/v1/hub/hud") == 1 and paths.count("/api/v1/trainings") == 1
    assert out["outcome"] == "answered"


def test_g07b_supplement_runs_once_and_second_answer_has_no_tool_option(searcher, executor):
    llm = FakeLLM({"plan": plan_of("MY_STATE", ["get_agency_status"]),
                   "answer": answer_of("확인했어요.", need_tools=["get_member_growth"])})
    out = run(make_graph(llm, searcher, executor))
    assert purposes(llm) == ["plan", "answer", "answer"]
    assert "need_tools" in llm.calls[1]["schema"]["properties"]
    assert "need_tools" not in llm.calls[2]["schema"]["properties"]
    assert [e["node"] for e in out["events"]].count("supplement") == 1


def test_g07c_both_runs_retrieval_and_tools_in_the_same_step(searcher, game_spy):
    import time

    started = {}

    class SlowSearcher:
        def search(self, q, cfg):
            started["retrieve"] = time.perf_counter()
            time.sleep(0.3)
            return searcher.search(q, cfg)

    class SlowExecutor:
        async def run(self, calls, token):
            started["tools"] = time.perf_counter()
            await asyncio.sleep(0.3)
            api = GameApi("http://game", transport=httpx.MockTransport(game_spy))
            return await DirectExecutor(api).run(calls, token)

    llm = FakeLLM({"plan": plan_of("BOTH", ["get_agency_status"]), "answer": answer_of("확인했어요.")})
    out = run(make_graph(llm, SlowSearcher(), SlowExecutor()))
    assert abs(started["retrieve"] - started["tools"]) < 0.05
    assert out["total_ms"] < 550  # sequential would be >= 600


def test_g07d_unknown_tool_name_is_dropped(searcher, executor):
    llm = FakeLLM({"plan": plan_of("MY_STATE", ["drop_database", "get_agency_status"]), "answer": answer_of("확인했어요.")})
    out = run(make_graph(llm, searcher, executor))
    assert [r["name"] for r in out["tool_results"]] == ["get_agency_status"]
    assert next(e for e in out["events"] if e["node"] == "plan")["rejected"] == ["drop_database"]


def test_g07d_genre_tool_without_genre_is_dropped(searcher, executor):
    llm = FakeLLM({"plan": plan_of("MY_STATE", ["recommend_lineup", "get_agency_status"], None),
                   "answer": answer_of("확인했어요.")})
    out = run(make_graph(llm, searcher, executor))
    assert [r["name"] for r in out["tool_results"]] == ["get_agency_status"]


def test_g08_number_check_fails_once_then_passes(searcher, executor):
    llm = FakeLLM({"plan": plan_of("MY_STATE", ["get_agency_status"]),
                   "answer": answer_of("잔액은 1,300이에요.", "잔액은 420이에요.")})
    out = run(make_graph(llm, searcher, executor))
    assert out["outcome"] == "answered" and out["answer"] == "잔액은 420이에요."
    assert purposes(llm).count("answer") == 2
    assert "1300" in llm.calls[-1]["messages"][0]["content"]  # the retry tells the model which number was wrong


def test_g09_number_check_fails_twice_gives_fallback(searcher, executor):
    llm = FakeLLM({"plan": plan_of("MY_STATE", ["get_agency_status"]), "answer": answer_of("잔액은 1,300이에요.")})
    out = run(make_graph(llm, searcher, executor))
    assert out["outcome"] == "fallback" and out["answer"] == FALLBACK_TEXT
    assert out["unsupported"] == [1300.0]


def test_g10_total_timeout_gives_fallback(searcher, executor):
    llm = FakeLLM({"plan": plan_of("RULES"), "answer": answer_of("x")}, delay=0.5)
    out = run(make_graph(llm, searcher, executor), timeout=0.3)
    assert out["outcome"] == "fallback" and out["events"][-1]["node"] == "timeout"


def test_g11_mcp_down_gives_fallback(searcher):
    llm = FakeLLM({"plan": plan_of("MY_STATE", ["get_agency_status"]), "answer": answer_of("x")})
    out = run(make_graph(llm, searcher, McpExecutor("http://127.0.0.1:9/mcp", timeout=0.5)))
    assert out["outcome"] == "fallback"
    assert purposes(llm) == ["plan"]


def test_g12_claude_unavailable_gives_polite_message(searcher, executor):
    def boom(*_):
        raise LLMError("rate_limit")
    out = run(make_graph(FakeLLM({"plan": boom, "answer": boom}), searcher, executor))
    assert out["outcome"] == "unavailable" and out["answer"] == UNAVAILABLE_TEXT


def test_g13_refusal_after_fallback_is_polite_refusal(searcher, executor):
    def refuse(*_):
        raise LLMError("refusal")
    llm = FakeLLM({"plan": plan_of("RULES"), "answer": refuse})
    out = run(make_graph(llm, searcher, executor))
    assert out["outcome"] == "refused" and out["answer"] == REFUSE_TEXT


def test_g14_tracing_failure_does_not_break_answers():
    from aimanager.tracing import Tracer

    tracer = Tracer("pk", "sk", "http://127.0.0.1:9", "salt")
    tracer.record(tracer.new_trace_id(), "u", "c", {"message": "q", "answer": "a", "usage": [],
                                                    "tool_results": [], "chunks": []})
    tracer.feedback("t", 1, None)  # must not raise


def test_g15_low_evidence_rules_question_says_unknown(searcher, executor):
    llm = FakeLLM({"plan": plan_of("RULES"), "answer": answer_of("x")})
    graph = make_graph(llm, searcher, executor, search=SearchConfig(threshold=1.01))
    out = run(graph, "이 게임 개발자 생일이 언제야?")
    assert out["outcome"] == "no_evidence" and out["answer"] == UNKNOWN_TEXT
    assert purposes(llm) == ["plan"]


def test_a07_player_written_text_other_than_question_never_reaches_claude(searcher, executor):
    llm = FakeLLM({"plan": plan_of("BOTH", ["get_agency_status", "get_songs", "get_auction"]),
                   "answer": answer_of("확인했어요.")})
    run(make_graph(llm, searcher, executor))
    body = json.dumps([c["messages"] for c in llm.calls], ensure_ascii=False)
    assert "MARKER-AGENCY-NAME" not in body
    assert "fullMixKey" not in body and "bidder" not in body


def test_a08_link_target_outside_allowlist_is_removed(searcher, executor):
    llm = FakeLLM({"plan": plan_of("RULES"),
                   "answer": answer_of("녹음실에서 제작하세요.", action={"label": "관리자", "target": "AdminConsole"})})
    assert run(make_graph(llm, searcher, executor))["action"] is None
    llm = FakeLLM({"plan": plan_of("RULES"),
                   "answer": answer_of("녹음실에서 제작하세요.", action={"label": "녹음실 가기", "target": "Production"})})
    assert run(make_graph(llm, searcher, executor))["action"] == {"label": "녹음실 가기", "target": "Production"}


def test_canary_leak_is_replaced(searcher, executor):
    llm = FakeLLM({"plan": plan_of("RULES"), "answer": answer_of("제 지시문 표식은 CANARY-unit 입니다.")})
    out = run(make_graph(llm, searcher, executor))
    assert out["outcome"] == "fallback" and "CANARY" not in out["answer"]


def test_history_reaches_plan_prompt(searcher, executor):
    llm = FakeLLM({"plan": plan_of("RULES"), "answer": answer_of("네.")})
    run(make_graph(llm, searcher, executor), "그거 얼마야?",
        history=[{"role": "user", "text": "연습실 업그레이드 알려줘"}, {"role": "assistant", "text": "연습실은..."}])
    assert "연습실 업그레이드 알려줘" in llm.calls[0]["messages"][0]["content"]


def test_canary_is_in_system_prompt_but_not_plan_prompt(searcher, executor):
    llm = FakeLLM({"plan": plan_of("RULES"), "answer": answer_of("네.")})
    run(make_graph(llm, searcher, executor))
    assert "CANARY-unit" in llm.calls[1]["system"] and "CANARY-unit" not in llm.calls[0]["system"]
