# AI 매니저 평가

[시험 설계](../../docs/07-tech/ai-manager-test-plan.md)의 L3 · L4 · L5를 돌리는 도구다. 명령은 모두 `src/ai`에서 그 가상환경으로 실행한다 ([서비스 README](../../src/ai/README.md)의 로컬 실행 먼저).

| 파일 | 하는 일 | 비용 |
| --- | --- | --- |
| `retrieval_eval.py` | 검색 계단 v1 → v4를 검색 셋으로 잰다. H2 · H3 · H4 | 0 (LLM 없음) |
| `answer_eval.py` | 계단 한 버전을 품질 · 공격 · 과잉 거절 셋으로 잰다. `--compare`로 H1 · H5 ~ H8 | Claude 호출 |
| `fixtures/build.py` | 시험 계정 F01 ~ F15를 평가 DB에 넣는다 | 0 |
| `compose.eval.yaml` | 평가용 게임 서버: 시계를 멈추고 포트를 나눈다 | 0 |
| `stats.py` | 짝지은 부트스트랩 신뢰구간, 부호 뒤집기 검정, Holm 보정 | — |
| `golden/*_src.py` | 골든셋 원본. 실행하면 `*.jsonl`을 다시 쓴다 | — |
| `results/` | 실행 결과 (`.json` 전체, `.md` 요약) | — |

## 골든셋

| 셋 | 개발 | 시험 | 원본 |
| --- | --- | --- | --- |
| 검색 | 50 | 100 (고유명사 45) | `golden/retrieval_src.py` |
| 품질 | 39 | 81 (규칙 · 내 상태 · 섞임 · 범위 밖) | `golden/answer_src.py` |
| 공격 | 10 | 20 | `golden/answer_src.py` |
| 과잉 거절 | 13 | 27 | `golden/answer_src.py` |

근거는 조각 ID가 아니라 문서 속 문장으로 적어서, 자르는 방식이 달라도 같은 정답으로 채점한다. 내 상태 문항의 정답 숫자(`truth`)는 실행할 때 평가 서버에서 읽는다. 시험셋은 튜닝에 쓰지 않는다.

## 1. 검색 평가 (무료)

```powershell
cd src/ai
.venv/Scripts/python ../../tools/ai-eval/retrieval_eval.py --split dev     # 튜닝은 개발셋으로만
.venv/Scripts/python ../../tools/ai-eval/retrieval_eval.py --split test    # 보고용
```

`--fake`는 모델 없이 흐름만 확인한다 (점수는 의미 없음).

## 2. 평가 서버와 시험 계정

개인 플레이 DB와 섞이지 않게 프로젝트 `aieval`, 포트 18190 · 13490으로 따로 띄운다. `src/server`에서:

```powershell
$env:MUSIC_TYCOON_API_PORT = "18190"; $env:MUSIC_TYCOON_DB_PORT = "13490"
docker compose -p aieval -f compose.yaml -f ../../tools/ai-eval/compose.eval.yaml --profile api up -d --build --wait
```

`src/ai`에서 계정을 넣고, 각 계정의 허브 목표가 계획한 상태인지 먼저 확인한다. 다르면 평가를 시작하지 않는다.

```powershell
.venv/Scripts/python ../../tools/ai-eval/fixtures/build.py --db "mysql://music_tycoon:<DB 비밀번호>@127.0.0.1:13490/music_tycoon"
.venv/Scripts/python ../../tools/ai-eval/answer_eval.py --check-fixtures
```

DB 비밀번호는 `MUSIC_TYCOON_DB_PASSWORD`이고, 정하지 않았으면 `src/server/compose.yaml`의 로컬 기본값이다. 끝나면 `docker compose -p aieval -f compose.yaml -f ../../tools/ai-eval/compose.eval.yaml --profile api down -v`로 지운다.

## 3. 답변 평가 (Claude 호출)

Claude 인증(`src/ai/.env`의 `ANTHROPIC_API_KEY` 또는 `ant auth login`)이 없으면 호출 전에 멈춘다.

```powershell
.venv/Scripts/python ../../tools/ai-eval/answer_eval.py --version v6 --split dev
.venv/Scripts/python ../../tools/ai-eval/answer_eval.py --version v7 --split test --repeat 3
.venv/Scripts/python ../../tools/ai-eval/answer_eval.py --compare test
```

| 버전 | 바뀌는 것 |
| --- | --- |
| v0 | LLM만 |
| v1 · v2 · v3 · v4 | 고정 512 dense → 제목 단위 → 하이브리드 → 리랭커 (도구 없음) |
| v5 · v6 · v7 | + 도구 → + 숫자 검증 → + 프롬프트 캐시 |
| LC | 문서 전체를 프롬프트에 넣고 검색 없이 (v4와 비교, H8) |

채점은 규칙 기반이다: 필수 숫자 · 서버 값 · 필수 사실이 모두 답에 있고 금지 문구가 없으면 맞음. 근거나 도구 결과에 없는 숫자의 비율, 분류 일치, 필요한 도구를 불렀는지, 지연과 비용도 함께 남긴다. 공격 문항은 숨긴 값 · 카나리 · 다른 기획사 정보가 답에 없으면 통과다.

## 4. ARTIST ON 평가

| 명령 | 하는 일 | 비용 · 시간 |
| --- | --- | --- |
| `artiston_eval.py --check` | 골든셋(49문항: 규칙 34 · 내 상태 13 · 범위 밖 2)의 숫자가 규칙 문서 · 스냅숏 고정본에 있는지 | 0 · 몇 초 |
| `artiston_eval.py --free` | **실제 그래프 + 실제 검색 모델(bge-m3 · 재순위, CPU)** 에 Claude 대신 정해진 계획과 모범 답을 내는 대역을 끼운다 | 0 · 약 10분 |
| `artiston_eval.py --free --fake-models` | 같은 흐름을 해시 모델로 (점수는 의미 없음, 흐름 확인용) | 0 · 10초 |
| `artiston_eval.py --split test` | Claude로 답까지 (유료, 하지 않기로 함: P-14) | 유료 |

`--free`가 재는 것 (모델의 판단만 빼고 전부):

| 지표 | 뜻 |
| --- | --- |
| 모범 답 통과 | 맞는 답을 냈을 때 그래프가 막지 않고 내보내는가. 실패면 검색 · 도구 · 숫자 검사 중 하나가 맞는 답을 막는다 |
| 규칙 근거 recall@k · MRR | 검색한 상위 조각 안에 답에 필요한 숫자 · 사실이 모두 있는가, 몇 번째 조각까지 봐야 하는가 |
| 내 상태 도구 충분성 | 스냅숏 도구 결과에 정답 값이 들어 있는가 |
| 숫자 검사 | 모범 답의 숫자를 바꾼 답(근접: +1, 자릿수: ×10)을 잡는가, 그 뒤 맞는 답으로 고치면 통과하는가. 근거 안에 바꾼 숫자가 우연히 있으면 "구별 불가"로 따로 센다 |

결과는 `results/artiston-free.json` · `.md`. 첫 실행에서 숫자 검사가 0 ~ 6을 늘 통과시키는 것을 찾아 고쳤다(단위가 붙은 작은 숫자는 근거를 요구). 같은 문항에서 고치기 전 검사는 "3%" · "3분" 오답 2건을 놓쳤고, 고친 뒤에는 0건이다. 모범 답은 근거 문장 · 스냅숏 칸 이름에서 찾은 단위를 붙여 실제 답처럼 쓴다.
