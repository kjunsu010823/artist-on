"""Optional Langfuse tracing. With no keys configured every call is a no-op, so the service never depends on it.

One trace per question: input, plan, retrieved chunk ids, tool calls, per-call token usage and cost, outcome.
The player is identified only by a salted hash; no account id, email or agency name is sent.
"""

from __future__ import annotations

import hashlib
import logging
import uuid
from typing import Any

log = logging.getLogger(__name__)


class Tracer:
    def __init__(self, public_key: str | None, secret_key: str | None, host: str | None, salt: str):
        self._salt = salt
        self._lf = None
        if public_key and secret_key and host:
            try:
                from langfuse import Langfuse

                self._lf = Langfuse(public_key=public_key, secret_key=secret_key, host=host)
            except Exception as e:  # tracing must never break answering
                log.warning("langfuse disabled: %s", type(e).__name__)

    @property
    def enabled(self) -> bool:
        return self._lf is not None

    def user_hash(self, user_key: str) -> str:
        return hashlib.sha256((self._salt + user_key).encode()).hexdigest()[:16]

    def new_trace_id(self) -> str:
        if self._lf is not None:
            return self._lf.create_trace_id()
        return uuid.uuid4().hex

    def record(self, trace_id: str, user_hash: str, conversation_id: str, state: dict[str, Any]) -> None:
        if self._lf is None:
            return
        try:
            root = self._lf.start_observation(
                trace_context={"trace_id": trace_id}, name="ai-manager-chat", as_type="agent",
                input={"message": state.get("message"), "entry": state.get("entry")},
                output={"answer": state.get("answer"), "outcome": state.get("outcome")},
                metadata={"user": user_hash, "conversation": conversation_id, "game": state.get("game"),
                          "plan": state.get("plan"),
                          "unsupported": state.get("unsupported"), "total_ms": state.get("total_ms")},
            )
            chunks = state.get("chunks") or []
            if chunks:
                root.start_observation(name="retrieve", as_type="retriever",
                                       output=[{"id": c["id"], "section": c["section"], "score": c["score"]}
                                               for c in chunks]).end()
            for r in state.get("tool_results") or []:
                root.start_observation(name=r["name"], as_type="tool", input=r["args"],
                                       output=r["data"] if r["ok"] else {"error": r["error"]},
                                       metadata={"ms": r["ms"]}).end()
            for u in state.get("usage") or []:
                root.start_observation(
                    name=u["purpose"], as_type="generation", model=u["model"],
                    usage_details={"input": u["input"], "output": u["output"], "cache_read_input_tokens": u["cache_read"]},
                    cost_details={"total": u["cost_usd"]},
                ).end()
            root.end()
        except Exception as e:
            log.warning("langfuse record failed: %s", type(e).__name__)

    def feedback(self, trace_id: str, score: int, reason: str | None) -> None:
        if self._lf is None:
            return
        try:
            self._lf.create_score(name="player_feedback", value=float(score), trace_id=trace_id,
                                  data_type="NUMERIC", comment=reason)
        except Exception as e:
            log.warning("langfuse score failed: %s", type(e).__name__)

    def flush(self) -> None:
        if self._lf is not None:
            self._lf.flush()
