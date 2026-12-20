"""Retrieval pieces, conversation memory, and the HTTP app with fakes."""

from __future__ import annotations

from fastapi.testclient import TestClient

from aimanager import app as app_module
from aimanager.llm import FakeLLM
from aimanager.memory import ConversationStore
from aimanager.retrieval.embedder import FakeEmbedder, FakeReranker
from aimanager.retrieval.search import SearchConfig, rrf
from aimanager.retrieval.store import ChunkStore, Hit, make_client
from aimanager.service import build
from aimanager.settings import Settings

from conftest import CORPUS, TOKEN, answer_of, plan_of


def _hit(cid: str) -> Hit:
    return Hit(cid, 0.0, cid, "d", "s", "rule")


def test_rrf_rewards_agreement():
    fused = rrf([[_hit("a"), _hit("b"), _hit("c")], [_hit("c"), _hit("a"), _hit("d")]])
    assert [h.chunk_id for h in fused][:2] == ["a", "c"]
    assert abs(fused[0].score - (1 / 61 + 1 / 62)) < 1e-12


def test_store_sync_only_touches_changed_chunks(chunks):
    store = ChunkStore(make_client(None, None), "sync", FakeEmbedder())
    first = store.sync(chunks)
    assert first["upserted"] == len(chunks)
    assert store.sync(chunks) == {"upserted": 0, "deleted": 0, "total": len(chunks)}
    assert store.sync(chunks[:-2])["deleted"] == 2


def test_search_modes(searcher):
    for mode in ("dense", "sparse", "hybrid"):
        res = searcher.search("연속 발매 매출 감소", SearchConfig(mode=mode, rerank=False, top_k=4))
        assert len(res.hits) == 4
    res = searcher.search("얼죽아 해금 조건", SearchConfig(mode="hybrid", rerank=True, top_k=4))
    assert "얼어 죽어도 아이스" in res.query
    assert any("얼어 죽어도 아이스" in h.text for h in res.hits)


def test_memory_keeps_last_turns_and_expires():
    now = [0.0]
    mem = ConversationStore(turns=2, ttl_seconds=10, clock=lambda: now[0])
    for i in range(3):
        mem.append("u:c", f"q{i}", f"a{i}")
    assert [h["text"] for h in mem.get("u:c")] == ["q1", "a1", "q2", "a2"]
    now[0] = 11
    assert mem.get("u:c") == []


def _client(tmp_path, llm):
    settings = Settings(corpus_dir=CORPUS, qdrant_path=tmp_path / "q", internal_token="secret", rerank=True,
                        evidence_threshold=0.0)
    from aimanager.tools.executor import DirectExecutor
    from aimanager.tools.game_api import GameApi
    import httpx
    from conftest import GameServerSpy

    svc = build(settings, llm=llm, embedder=FakeEmbedder(), reranker=FakeReranker(),
                executor=DirectExecutor(GameApi("http://game", transport=httpx.MockTransport(GameServerSpy()))))
    svc.reindex()
    app_module.set_service(svc)
    return TestClient(app_module.app), svc


def test_app_requires_internal_token(tmp_path):
    client, _ = _client(tmp_path, FakeLLM({}))
    res = client.post("/v1/chat", json={"conversationId": "c", "message": "안녕", "token": TOKEN, "userKey": "u"})
    assert res.status_code == 401


def test_app_chat_round_trip_and_memory(tmp_path):
    llm = FakeLLM({"plan": plan_of("MY_STATE", ["get_agency_status"]),
                   "answer": answer_of("지금 잔액은 420이에요.", action={"label": "녹음실 가기", "target": "Production"})})
    client, svc = _client(tmp_path, llm)
    headers = {"X-Internal-Token": "secret"}
    body = {"conversationId": "c1", "message": "돈 얼마 있어?", "token": TOKEN, "userKey": "42", "entry": "Hub"}
    res = client.post("/v1/chat", json=body, headers=headers)
    assert res.status_code == 200, res.text
    data = res.json()
    assert data["answer"] == "지금 잔액은 420이에요." and data["outcome"] == "answered"
    assert data["action"] == {"label": "녹음실 가기", "target": "Production"}
    assert data["tools"] == ["get_agency_status"] and data["usage"]["calls"] == 2
    assert data["usage"]["costUsd"] > 0
    client.post("/v1/chat", json={**body, "message": "그럼 뭐부터 해?"}, headers=headers)
    assert "돈 얼마 있어?" in llm.calls[2]["messages"][0]["content"]  # second plan call sees the first turn
    assert client.post("/v1/feedback", json={"traceId": data["traceId"], "score": 1}, headers=headers).json() == {"ok": True}


def test_health(tmp_path):
    client, svc = _client(tmp_path, FakeLLM({}))
    assert client.get("/health").json()["corpusVersion"] == svc.corpus_version
