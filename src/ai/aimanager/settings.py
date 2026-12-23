"""Settings read from the environment (or src/ai/.env). Nothing secret is ever logged."""

from __future__ import annotations

import secrets
from functools import lru_cache
from pathlib import Path

from pydantic import Field, SecretStr
from pydantic_settings import BaseSettings, SettingsConfigDict

_HERE = Path(__file__).resolve()
# In a checkout this file is src/ai/aimanager/settings.py. The image copies the package to /app/aimanager, which has
# no repo above it; there the paths that hang off REPO_ROOT come from the environment (CORPUS_DIR) instead.
REPO_ROOT = _HERE.parents[3] if len(_HERE.parents) > 3 else _HERE.parents[-1]


class Settings(BaseSettings):
    model_config = SettingsConfigDict(env_file=(Path(__file__).resolve().parents[1] / ".env"), extra="ignore")

    # Claude
    ai_model: str = "claude-opus-5-5"
    ai_plan_model: str = "claude-opus-5-5"
    ai_effort: str = "low"
    ai_fallbacks: str = "default"  # "default" = server-side refusal fallback, "off" = none
    ai_answer_max_tokens: int = 2048
    ai_plan_max_tokens: int = 1024
    # Read from src/ai/.env (never committed) or the container env. Unset = the SDK's own lookup (ant auth profile).
    anthropic_api_key: SecretStr | None = None
    # A gateway in front of the Claude API, for example SSAFY GMS (https://gms.ssafy.io/gmsapi/api.anthropic.com).
    # Unset = api.anthropic.com. The gateway's key goes in ANTHROPIC_API_KEY.
    anthropic_base_url: str | None = None
    # Prompt cache breakpoint on the system prompt. Turn off behind a gateway that never returns cache reads (GMS
    # writes the cache on every call and never reads it, so the cache only adds the 1.25x write price).
    ai_prompt_cache: bool = True

    # Game server (Spring). Every tool call goes through it with the per-question read-only token.
    game_api_base: str = "http://127.0.0.1:8080"
    mcp_url: str | None = None  # e.g. http://ai-mcp:8766/mcp ; unset = call the game API in-process
    # Shared secret: only Spring may call this service.
    internal_token: str = Field(default_factory=lambda: secrets.token_hex(16))

    # Retrieval
    corpus_dir: Path = REPO_ROOT / "docs" / "ai-corpus"
    # Games served besides the online one. Each has its own folder under corpus_dir and its own collection.
    ai_games: str = "artiston"
    qdrant_url: str | None = None  # None = embedded local store at qdrant_path
    qdrant_path: Path = Path(__file__).resolve().parents[1] / ".qdrant"
    embed_model: str = "BAAI/bge-m3"
    rerank_model: str = "BAAI/bge-reranker-v2-m3"
    retrieval_mode: str = "hybrid"  # dense | sparse | hybrid
    chunking: str = "heading"  # heading | fixed512
    rerank: bool = True
    # CPU reranking costs about 1.3 s per pair. 5 is the smallest pool that met the rule fixed before the dev run
    # (test plan 16.1): dev recall@4 0.96, nDCG@4 0.872, p95 7.7 s. The ladder's v4 keeps 20 for comparison.
    rerank_candidates: int = 5
    top_k: int = 4
    # Reranker top-1 score (0-1) below which we say "I don't know". Tuned on the dev split: 0.05 refused 2 of 50
    # answerable questions whose evidence was already ranked first; 0.001 refuses none (tools/ai-eval/results).
    evidence_threshold: float = 0.001

    # Flow limits
    graph_timeout_seconds: float = 20.0
    max_planned_tools: int = 4
    max_message_chars: int = 200
    banned_words: str = ""  # comma separated; Spring also checks agency.name.banned before calling us
    history_turns: int = 6
    history_ttl_seconds: int = 1800

    # Safety: a random marker inside the system prompt. If it ever shows up in an answer, the prompt leaked.
    canary: str = Field(default_factory=lambda: "CANARY-" + secrets.token_hex(6))

    # Langfuse (optional; tracing is skipped when unset)
    langfuse_public_key: str | None = None
    langfuse_secret_key: str | None = None
    langfuse_host: str | None = None
    user_hash_salt: str = "local-salt"


@lru_cache
def get_settings() -> Settings:
    return Settings()
