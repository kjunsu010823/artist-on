"""Run the planned tools in parallel. Two backends with the same contract:

- McpExecutor: production path, calls the MCP server over Streamable HTTP
- DirectExecutor: calls the game API in-process (tests, and a fallback when the MCP server is not deployed)
"""

from __future__ import annotations

import asyncio
import json
import time
from dataclasses import dataclass
from typing import Any, Protocol

from aimanager.tools.game_api import GameApi, ToolError


@dataclass
class ToolCall:
    name: str
    args: dict[str, Any]


@dataclass
class ToolResult:
    name: str
    args: dict[str, Any]
    ok: bool
    data: Any = None
    error: str = ""
    ms: float = 0.0


class Executor(Protocol):
    async def run(self, calls: list[ToolCall], token: str) -> list[ToolResult]: ...


class DirectExecutor:
    def __init__(self, api: GameApi, timeout: float = 3.0):
        self.api = api
        self.timeout = timeout

    async def _one(self, call: ToolCall, token: str) -> ToolResult:
        start = time.perf_counter()
        try:
            data = await asyncio.wait_for(self.api.call(call.name, call.args, token), self.timeout)
            return ToolResult(call.name, call.args, True, data, ms=(time.perf_counter() - start) * 1000)
        except ToolError as e:
            return ToolResult(call.name, call.args, False, error=e.reason, ms=(time.perf_counter() - start) * 1000)
        except asyncio.TimeoutError:
            return ToolResult(call.name, call.args, False, error="timeout", ms=(time.perf_counter() - start) * 1000)

    async def run(self, calls: list[ToolCall], token: str) -> list[ToolResult]:
        return list(await asyncio.gather(*(self._one(c, token) for c in calls)))


class McpExecutor:
    """Calls the MCP server. `target` is its URL in production, or an MCPServer object for in-process tests."""

    def __init__(self, target: Any, timeout: float = 5.0):
        self.target = target
        self.timeout = timeout

    async def run(self, calls: list[ToolCall], token: str) -> list[ToolResult]:
        import httpx2
        from mcp.client.client import Client

        class Bearer(httpx2.Auth):
            def auth_flow(self, request):
                request.headers["Authorization"] = f"Bearer {token}"
                yield request

        if not calls:
            return []
        try:
            kwargs = {"auth": Bearer()} if isinstance(self.target, str) else {}
            async with Client(self.target, read_timeout_seconds=self.timeout, **kwargs) as client:

                async def one(call: ToolCall) -> ToolResult:
                    start = time.perf_counter()
                    try:
                        res = await asyncio.wait_for(client.call_tool(call.name, call.args), self.timeout)
                    except asyncio.TimeoutError:
                        return ToolResult(call.name, call.args, False, error="timeout")
                    payload = _payload(res)
                    ms = (time.perf_counter() - start) * 1000
                    if res.is_error or not payload.get("ok"):
                        return ToolResult(call.name, call.args, False, error=str(payload.get("error", "tool error")), ms=ms)
                    return ToolResult(call.name, call.args, True, payload.get("data"), ms=ms)

                return list(await asyncio.gather(*(one(c) for c in calls)))
        except Exception as e:  # MCP server down: every planned tool fails and the graph answers without them
            return [ToolResult(c.name, c.args, False, error=f"mcp: {type(e).__name__}") for c in calls]


def _payload(res: Any) -> dict[str, Any]:
    structured = getattr(res, "structured_content", None)
    if isinstance(structured, dict) and "ok" in structured:
        return structured
    for block in getattr(res, "content", []) or []:
        text = getattr(block, "text", None)
        if text:
            try:
                return json.loads(text)
            except ValueError:
                return {"ok": False, "error": "bad tool output"}
    return {"ok": False, "error": "empty tool output"}
