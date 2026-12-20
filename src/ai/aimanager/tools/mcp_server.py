"""MCP server exposing the game tools over Streamable HTTP (internal network only).

The per-question read-only token arrives in the Authorization header of the MCP request, never as a tool
argument, so the model never sees or chooses it.
Run:  python -m aimanager.tools.mcp_server   (listens on :8766, path /mcp)
"""

from __future__ import annotations

import os
from typing import Any

from mcp.server.mcpserver import Context, MCPServer
from mcp.types import ToolAnnotations

from aimanager.settings import get_settings
from aimanager.tools.game_api import GameApi, ToolError
from aimanager.tools.registry import TOOLS

_api: GameApi | None = None


def set_game_api(api: GameApi) -> None:
    """Tests inject a GameApi backed by a mock transport."""
    global _api
    _api = api


def _game_api() -> GameApi:
    global _api
    if _api is None:
        _api = GameApi(get_settings().game_api_base)
    return _api


def _token(ctx: Context) -> str:
    headers = ctx.headers or {}
    header = headers.get("authorization") or headers.get("Authorization") or ""
    if not header.lower().startswith("bearer "):
        raise ToolError("auth", "missing bearer token")
    return header[7:]


async def _run(name: str, args: dict[str, Any], ctx: Context) -> dict[str, Any]:
    try:
        return {"ok": True, "data": await _game_api().call(name, args, _token(ctx))}
    except ToolError as e:
        return {"ok": False, "error": e.reason}


def _handler(name: str, needs_genre: bool):
    if needs_genre:
        async def with_genre(genre_id: int, ctx: Context) -> dict[str, Any]:
            return await _run(name, {"genre_id": genre_id}, ctx)
        return with_genre

    async def plain(ctx: Context) -> dict[str, Any]:
        return await _run(name, {}, ctx)
    return plain


def build_server() -> MCPServer:
    server = MCPServer(
        "music-tycoon-game",
        instructions="음악 타이쿤 플레이어 한 명의 게임 상태를 읽는 도구. 모두 읽기 전용이다.",
    )
    read_only = ToolAnnotations(readOnlyHint=True, destructiveHint=False, idempotentHint=True, openWorldHint=False)
    for tool in TOOLS.values():
        server.add_tool(_handler(tool.name, tool.needs_genre), name=tool.name, description=tool.description,
                        annotations=read_only, structured_output=False)
    return server


def app():
    from mcp.server.transport_security import TransportSecuritySettings

    # Reachable only on the compose network; the host header there is the service name.
    return build_server().streamable_http_app(
        stateless_http=True, json_response=True, host="0.0.0.0",
        transport_security=TransportSecuritySettings(enable_dns_rebinding_protection=False),
    )


if __name__ == "__main__":
    import uvicorn

    uvicorn.run(app(), host=os.environ.get("MCP_HOST", "0.0.0.0"), port=int(os.environ.get("MCP_PORT", "8766")))
