"""HTTP client for the game server. Only GET, only the allowlisted tool paths, only with the per-question token."""

from __future__ import annotations

import json
from typing import Any

import httpx

from aimanager.tools.registry import TOOLS, build_path, trim


class ToolError(Exception):
    def __init__(self, tool: str, reason: str):
        super().__init__(f"{tool}: {reason}")
        self.tool = tool
        self.reason = reason


class GameApi:
    def __init__(self, base_url: str, timeout: float = 3.0, transport: httpx.AsyncBaseTransport | None = None):
        self._client = httpx.AsyncClient(base_url=base_url, timeout=timeout, transport=transport)

    async def close(self) -> None:
        await self._client.aclose()

    async def call(self, name: str, args: dict[str, Any], token: str) -> Any:
        tool = TOOLS.get(name)
        if tool is None:
            raise ToolError(name, "unknown tool")
        try:
            path = build_path(tool, args)
        except ValueError as e:
            raise ToolError(name, str(e)) from e
        try:
            res = await self._client.get(path, headers={"Authorization": f"Bearer {token}"})
        except httpx.HTTPError as e:
            raise ToolError(name, f"network: {type(e).__name__}") from e
        if res.status_code != 200:
            code = ""
            try:
                code = res.json().get("code", "")
            except (ValueError, AttributeError):
                pass
            raise ToolError(name, f"http {res.status_code} {code}".strip())
        return trim(res.json())


def to_text(data: Any, limit: int = 6000) -> str:
    text = json.dumps(data, ensure_ascii=False, separators=(",", ":"))
    return text if len(text) <= limit else text[:limit] + "…(생략)"
