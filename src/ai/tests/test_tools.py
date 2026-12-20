"""T-A06 field filter, GameApi allowlist, MCP server round trip over real HTTP."""

from __future__ import annotations

import asyncio
import json
import socket
import threading
import time

import httpx
import pytest

from aimanager.tools import mcp_server
from aimanager.tools.executor import DirectExecutor, McpExecutor, ToolCall
from aimanager.tools.game_api import GameApi, ToolError
from aimanager.tools.registry import TOOL_NAMES, TOOLS, trim

from conftest import TOKEN, GameServerSpy, game_routes

HIDDEN = ["limitRank", "audioKey", "fullMixKey", "agencyName", "bidder", "stems", "MARKER-AGENCY-NAME"]


def test_a06_hidden_fields_never_leave_any_tool(game_api):
    async def go():
        for name in TOOL_NAMES:
            data = await game_api.call(name, {"genre_id": 1}, TOKEN)
            text = json.dumps(data, ensure_ascii=False)
            for hidden in HIDDEN:
                assert hidden not in text, (name, hidden)
    asyncio.run(go())


def test_trim_adds_rank_names():
    assert trim({"rank": 2, "requiredRank": 0}) == {"rank": 2, "rankName": "숙련", "requiredRank": 0,
                                                     "requiredRankName": "입문"}


def test_nine_tools_all_get():
    assert len(TOOLS) == 9


def test_game_api_only_get_with_token(game_spy, game_api):
    asyncio.run(game_api.call("get_agency_status", {}, TOKEN))
    req = game_spy.requests[-1]
    assert req.method == "GET" and req.headers["authorization"] == f"Bearer {TOKEN}"


def test_unknown_tool_and_bad_genre_rejected(game_api):
    with pytest.raises(ToolError):
        asyncio.run(game_api.call("delete_everything", {}, TOKEN))
    with pytest.raises(ToolError):
        asyncio.run(game_api.call("recommend_lineup", {"genre_id": "1 OR 1=1"}, TOKEN))


def test_advice_path_has_genre(game_spy, game_api):
    asyncio.run(game_api.call("recommend_lineup", {"genre_id": 2}, TOKEN))
    assert str(game_spy.requests[-1].url).endswith("/api/v1/productions/advice?genreId=2")


def test_direct_executor_reports_failures():
    api = GameApi("http://game", transport=httpx.MockTransport(GameServerSpy(fail=True)))
    results = asyncio.run(DirectExecutor(api).run([ToolCall("get_agency_status", {})], TOKEN))
    assert not results[0].ok and "503" in results[0].error


def _free_port() -> int:
    with socket.socket() as s:
        s.bind(("127.0.0.1", 0))
        return s.getsockname()[1]


@pytest.fixture(scope="module")
def mcp_url():
    import uvicorn

    mcp_server.set_game_api(GameApi("http://game", transport=httpx.MockTransport(GameServerSpy())))
    port = _free_port()
    server = uvicorn.Server(uvicorn.Config(mcp_server.app(), host="127.0.0.1", port=port, log_level="warning"))
    thread = threading.Thread(target=server.run, daemon=True)
    thread.start()
    for _ in range(100):
        if server.started:
            break
        time.sleep(0.05)
    yield f"http://127.0.0.1:{port}/mcp"
    server.should_exit = True
    thread.join(5)


def test_mcp_round_trip_passes_token_in_header(mcp_url):
    results = asyncio.run(McpExecutor(mcp_url).run(
        [ToolCall("get_agency_status", {}), ToolCall("recommend_lineup", {"genre_id": 1})], TOKEN))
    assert [r.ok for r in results] == [True, True], [r.error for r in results]
    assert results[0].data["balance"] == 420
    assert "agencyName" not in results[0].data
    assert results[1].data["now"]["slots"][0]["rankName"] == "실무"


def test_mcp_wrong_token_is_rejected_by_game_server(mcp_url):
    results = asyncio.run(McpExecutor(mcp_url).run([ToolCall("get_agency_status", {})], "forged"))
    assert not results[0].ok and "401" in results[0].error


def test_mcp_server_down_fails_every_call():
    results = asyncio.run(McpExecutor(f"http://127.0.0.1:{_free_port()}/mcp", timeout=1).run(
        [ToolCall("get_agency_status", {}), ToolCall("get_gigs", {})], TOKEN))
    assert [r.ok for r in results] == [False, False]
    assert all(r.error.startswith("mcp") for r in results)
