"""Claude calls with JSON-schema structured output, plus a scriptable fake for tests.

- Thinking cannot be turned off on Claude Opus 5.5; effort "low" keeps it short (quick Q&A, not deep reasoning).
- Refusal fallback (server-side, beta) is on by default and can be switched off with AI_FALLBACKS=off.
- The system prompt is one stable block marked for prompt caching; per-request content goes in messages.
"""

from __future__ import annotations

import json
import logging
import time
from dataclasses import dataclass, field
from typing import Any, Callable, Protocol

log = logging.getLogger("aimanager.llm")

# $ per million tokens: input, output, cache read, cache write (5 minute)
PRICES = {
    "claude-opus-5-5": (4.00, 20.00, 0.20, 5.00),
    "claude-sonnet-5-5": (2.00, 10.00, 0.10, 2.50),
    "claude-haiku-5-5": (0.10, 0.50, 0.01, 0.125),
}


@dataclass
class Usage:
    model: str
    input_tokens: int = 0
    output_tokens: int = 0
    cache_read: int = 0
    cache_write: int = 0

    @property
    def cost_usd(self) -> float:
        p_in, p_out, p_read, p_write = PRICES.get(self.model, PRICES["claude-opus-5-5"])
        return (self.input_tokens * p_in + self.output_tokens * p_out + self.cache_read * p_read
                + self.cache_write * p_write) / 1_000_000


@dataclass
class LLMResult:
    data: dict[str, Any]
    usage: Usage
    ms: float
    stop_reason: str = "end_turn"
    served_by: str = ""


class LLMError(Exception):
    def __init__(self, kind: str, detail: str = ""):
        super().__init__(f"{kind}: {detail}")
        self.kind = kind  # refusal | rate_limit | unavailable | bad_output | timeout


class LLM(Protocol):
    async def json(self, *, purpose: str, system: str, messages: list[dict[str, Any]], schema: dict[str, Any],
                   model: str, max_tokens: int) -> LLMResult: ...


class ClaudeLLM:
    def __init__(self, effort: str = "low", fallbacks: str = "default", timeout: float = 15.0, cache: bool = True,
                 api_key: str | None = None, base_url: str | None = None):
        from anthropic import AsyncAnthropic

        # Credentials: the key from settings (src/ai/.env or the container env), else the SDK's own lookup
        # (ANTHROPIC_API_KEY in the process env, or an `ant auth login` profile).
        extra: dict[str, Any] = {"api_key": api_key} if api_key else {}
        if base_url:
            extra["base_url"] = base_url  # a Claude API gateway (ANTHROPIC_BASE_URL)
            if api_key:
                # The SDK sends the key as "Authorization: Bearer"; the SSAFY GMS gateway reads only x-api-key.
                extra["default_headers"] = {"x-api-key": api_key}
        self._client = AsyncAnthropic(timeout=timeout, max_retries=1, **extra)
        self._effort = effort
        self._fallbacks = fallbacks
        self._cache = cache  # ladder v7 switch: off sends the same system prompt without a cache breakpoint

    async def json(self, *, purpose: str, system: str, messages: list[dict[str, Any]], schema: dict[str, Any],
                   model: str, max_tokens: int) -> LLMResult:
        import anthropic

        params: dict[str, Any] = dict(
            model=model,
            max_tokens=max_tokens,
            system=[{"type": "text", "text": system, **({"cache_control": {"type": "ephemeral"}} if self._cache else {})}],
            messages=messages,
            output_config={"effort": self._effort, "format": {"type": "json_schema", "schema": schema}},
        )
        start = time.perf_counter()
        try:
            if self._fallbacks == "off":
                res = await self._client.messages.create(**params)
            else:
                res = await self._client.beta.messages.create(
                    **params, betas=["server-side-fallback-2026-07-01"], fallbacks=self._fallbacks
                )
        except anthropic.RateLimitError as e:
            log.warning("claude %s: rate limited", purpose)
            raise LLMError("rate_limit", str(e)) from e
        except anthropic.APITimeoutError as e:
            log.warning("claude %s: timeout", purpose)
            raise LLMError("timeout", str(e)) from e
        except anthropic.APIConnectionError as e:
            log.warning("claude %s: connection failed (%s)", purpose, type(e).__name__)
            raise LLMError("unavailable", type(e).__name__) from e
        except anthropic.APIStatusError as e:
            # Status and the error's own message only (it never carries the key), so a bad key or gateway shows up.
            log.warning("claude %s: status %s %s", purpose, e.status_code, str(e)[:200])
            raise LLMError("unavailable", f"{e.status_code}") from e
        ms = (time.perf_counter() - start) * 1000
        u = res.usage
        usage = Usage(
            getattr(res, "model", model), u.input_tokens, u.output_tokens,
            getattr(u, "cache_read_input_tokens", 0) or 0, getattr(u, "cache_creation_input_tokens", 0) or 0,
        )
        if res.stop_reason == "refusal":
            raise LLMError("refusal", purpose)
        if res.stop_reason == "max_tokens":
            raise LLMError("bad_output", "max_tokens")
        text = next((b.text for b in res.content if getattr(b, "type", "") == "text"), "")
        try:
            data = json.loads(text)
        except ValueError as e:
            raise LLMError("bad_output", "json") from e
        return LLMResult(data, usage, ms, res.stop_reason or "", getattr(res, "model", model))


@dataclass
class FakeLLM:
    """Test double. `handlers[purpose]` receives (system, messages, call_index) and returns the JSON dict,
    or raises LLMError. Every call is recorded for assertions."""

    handlers: dict[str, Callable[[str, list[dict[str, Any]], int], dict[str, Any]]]
    calls: list[dict[str, Any]] = field(default_factory=list)
    delay: float = 0.0

    async def json(self, *, purpose: str, system: str, messages: list[dict[str, Any]], schema: dict[str, Any],
                   model: str, max_tokens: int) -> LLMResult:
        import asyncio

        index = sum(1 for c in self.calls if c["purpose"] == purpose)
        self.calls.append({"purpose": purpose, "system": system, "messages": messages, "schema": schema})
        if self.delay:
            await asyncio.sleep(self.delay)
        data = self.handlers[purpose](system, messages, index)
        return LLMResult(data, Usage(model, 1000, 100, 800, 0), self.delay * 1000)
