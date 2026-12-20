"""Short conversation memory: last N turns per conversation id, expiring after a quiet period.

In-process on purpose (one AI container in this scope). Moving to Redis later only replaces this class.
"""

from __future__ import annotations

import threading
import time
from collections import OrderedDict


class ConversationStore:
    def __init__(self, turns: int = 6, ttl_seconds: int = 1800, max_conversations: int = 5000, clock=time.monotonic):
        self._turns = turns
        self._ttl = ttl_seconds
        self._max = max_conversations
        self._clock = clock
        self._data: OrderedDict[str, tuple[float, list[dict[str, str]]]] = OrderedDict()
        self._lock = threading.Lock()

    def get(self, key: str) -> list[dict[str, str]]:
        with self._lock:
            item = self._data.get(key)
            if item is None:
                return []
            ts, history = item
            if self._clock() - ts > self._ttl:
                del self._data[key]
                return []
            return list(history)

    def append(self, key: str, question: str, answer: str) -> None:
        with self._lock:
            _, history = self._data.pop(key, (0.0, []))
            history = (history + [{"role": "user", "text": question}, {"role": "assistant", "text": answer}])
            self._data[key] = (self._clock(), history[-self._turns * 2:])
            while len(self._data) > self._max:
                self._data.popitem(last=False)
