# AI 매니저 서비스

게임 규칙과 내 기획사 상태를 묻는 질문에 답하는 서비스다 (FR-021, 화면 SCR-030). 앱은 게임 서버의 `/api/v1/ai/*`만 부르고, 게임 서버가 이 서비스를 내부 토큰으로 부른다. 설계와 이유는 [AI 매니저 기획](../../docs/07-tech/ai-manager.md), 시험 방법은 [시험 설계](../../docs/07-tech/ai-manager-test-plan.md)에 있다.

```
Unity SCR-030 ─ Spring /api/v1/ai ─(X-Internal-Token)─ FastAPI /v1/chat ─ LangGraph ─ Claude
                     │ ai-read 토큰 (2분, GET 9개)              ├ 검색: Qdrant (bge-m3 dense + sparse → RRF → bge-reranker)
                     └──────────────────────────── MCP 도구 ───┘ 도구: MCP 서버 → Spring GET API
```

## 폴더

| 경로 | 내용 |
| --- | --- |
| `aimanager/app.py` | FastAPI: `POST /v1/chat` · `POST /v1/feedback` · `POST /internal/reindex` · `GET /health` |
| `aimanager/graph.py` | 흐름: 입력 검사 → 계획 → 검색 · 도구 병렬 → 답 → (도구 한 번 보충) → 숫자 · 카나리 · 화면 이름 검증 → (한 번 다시 쓰기) |
| `aimanager/corpus/` | 문서 자르기 (제목 단위 · 고정 512), 같은 뜻 사전, 공개 설정값 `config.md` 만들기 |
| `aimanager/retrieval/` | 임베딩 · 리랭커, Qdrant 저장 (dense · sparse 이름 붙은 벡터), 하이브리드 검색 |
| `aimanager/tools/` | 도구 9개 정의, 응답에서 숨길 값 지우기, MCP 서버, 실행기 (직접 · MCP) |
| `aimanager/prompts/` | 계획 · 답 프롬프트 |
| `aimanager/numbers.py` | 답 속 숫자가 근거나 도구 결과에 있는지 검사 |
| `tests/` | pytest (가짜 LLM · 가짜 임베딩, MCP는 실제 HTTP 왕복) |

검색할 문서는 [docs/ai-corpus](../../docs/ai-corpus)에 있다. `config.md`는 만든 파일이므로 고치지 말고 아래 명령으로 다시 만든다.

```powershell
cd src/ai; .venv/Scripts/python -m aimanager.corpus.export_config   # 마이그레이션에서 공개 설정값을 읽어 config.md를 다시 쓴다
```

## 로컬 실행

Python 3.12. 처음 한 번:

```powershell
cd src/ai
py -3.12 -m venv .venv
.venv/Scripts/pip install --index-url https://download.pytorch.org/whl/cpu torch
.venv/Scripts/pip install -e ".[dev]"
copy .env.example .env      # ANTHROPIC_API_KEY는 이 파일에만 적는다. 커밋하지 않는다 (.gitignore)
```

Claude 인증은 `src/ai/.env`의 `ANTHROPIC_API_KEY` 또는 `ant auth login` 둘 중 하나다. 처음 실행할 때 bge-m3와 리랭커 모델(약 4.5GB)을 내려받는다.

```powershell
.venv/Scripts/python -m pytest -q                                   # 키 · 모델 없이 도는 시험
.venv/Scripts/uvicorn aimanager.app:app --port 8765                 # 서비스
.venv/Scripts/python -m aimanager.tools.mcp_server                  # MCP 서버 (8766). MCP_URL을 비우면 서비스가 직접 부른다
```

## compose

게임 서버와 함께 띄울 때는 `src/server`에서 `ai` 프로필을 더한다. `ai`(8765) · `ai-mcp`(8766) · `qdrant`가 뜨고 게임 서버의 `MUSIC_TYCOON_AI_URL`이 `http://ai:8765`를 가리킨다.

```powershell
docker compose --profile api --profile ai up -d --build --wait
```

| 환경 변수 | 뜻 |
| --- | --- |
| `INTERNAL_TOKEN` | 게임 서버와 같은 값 (`MUSIC_TYCOON_AI_INTERNAL_TOKEN`). 이 값이 없으면 `/v1/chat`을 거절한다 |
| `GAME_API_BASE` · `MCP_URL` | 도구가 부를 게임 서버 · MCP 서버 |
| `QDRANT_URL` | 비우면 `src/ai/.qdrant`의 내장 저장소 |
| `AI_MODEL` · `AI_EFFORT` · `AI_FALLBACKS` | 기본 `claude-opus-5-5` · `low` · `default` (거절 시 서버 쪽 대체 모델) |
| `RETRIEVAL_MODE` · `CHUNKING` · `RERANK` · `TOP_K` · `EVIDENCE_THRESHOLD` | 검색 설정. 기본값은 검색 평가 결과로 정했다 |
| `LANGFUSE_PUBLIC_KEY` · `LANGFUSE_SECRET_KEY` · `LANGFUSE_HOST` | 비우면 추적을 건너뛴다 |

## 평가

비용이 들지 않는 검색 평가와, Claude를 부르는 답변 평가가 [tools/ai-eval](../../tools/ai-eval/README.md)에 있다.
