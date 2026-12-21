# 결정 대기 기록

자동으로 진행하다가 **사람이 골라야 하거나 다른 담당과 맞춰야 해서** 멈춘 것을 여기에 남긴다. 답이 오기 전에는 "기본안"으로 진행하되, 되돌리기 쉬운 쪽을 고른다.

| 표기 | 뜻 |
| --- | --- |
| 준수 | 김준수가 정한다 |
| 세영 | 안세영이 정하거나 검토한다 |
| 함께 | 두 사람이 맞춘다 |

최종 수정: 2026-12-21

## AI 매니저 (ARTIST ON)

| ID | 정할 것 | 누가 | 기본안 (답이 없을 때) | 왜 멈췄나 |
| --- | --- | --- | --- | --- |
| P-3 | TS-048로 서버 정산이 생기면 AI 도구를 스냅숏에서 서버 조회 API로 바꿀 시점 | 함께 | TS-048의 조회 API가 master에 들어온 다음 MR에서 바꾼다. 도구 이름 · 응답 모양은 지금 고정했다 (ai-manager 15.2 AI-3) | 서버 API 이름과 응답이 아직 없다 |

## 배포 · 인프라

| ID | 정할 것 | 누가 | 기본안 | 왜 멈췄나 |
| --- | --- | --- | --- | --- |
| P-6 | 세영의 성능 변경(TS-050 Tomcat 설정 · TS-052 Caffeine · TS-053) 브랜치가 master에 언제 들어오는지 | 세영 | 들어오기 전에는 운영 compose가 `MUSIC_TYCOON_ACCEPT_COUNT` · `MUSIC_TYCOON_HTTP_THREADS`를 미리 넣어 둔다(지금 코드는 무시한다) | 운영 용량 측정(T-C3)은 들어온 뒤의 코드로 해야 의미가 있다 |
| P-9 | `tools/load-test`(세영)와 `tools/stage-test`(준수)를 하나로 합칠지 | 함께 | 준수 쪽에 축소 시험용 k6(`k6/rps.js` · `players.js`)와 `scale/`을 먼저 만들었다(시험 설계 v4). 세영 도구가 master에 들어오면 요청 비율 · 계정 만들기를 세영 쪽에 맞추고, 준수 쪽은 축소 예측 · 클라우드 보정 · 비용만 둔다 | 세영 도구가 아직 master에 없다 |

## 처리된 결정

| ID | 결정 | 날짜 |
| --- | --- | --- |
| P-16 | QA-D-002(경보가 API 트래픽을 못 봄)는 **A안**: 모든 API 프로세스가 분마다 자기 측정값을 `ops_minute`에 쓰고(열 `heap_max_mb` · `db_max` · `error_logs` 추가), 워커 경보는 마지막 완료 분 5개를 모든 프로세스에 걸쳐 합쳐 읽는다. 공유 데이터를 바꾸는 작업은 여전히 워커만 돈다(ADR-001 유지). INF-02 재시험 통과 | 2026-12-21 |
| P-17 | QA-D-003은 **A안**: Caddy 상태 확인을 `/actuator/health/liveness`로 바꾼다. 배포 전환 판단은 readiness 스모크 그대로. RES-02(단절 503 p95 3.02초) · DEP-01 재시험 통과 | 2026-12-21 |
| P-18 | QA-D-004는 베이스 이미지 갱신: Caddy 2.11, nginx 1.30-alpine, API `--pull`. 수정 가능한 CRITICAL 0. `mysql:8.4`(8.4.13, 최신)의 2건(gosu Go 표준 라이브러리 · certifi)은 태그로 못 없애므로 **위험 수용**(내부망 전용) | 2026-12-21 |
| — | 서버 코드 성능은 세영, 인프라 · 배포는 준수 (ADR-023) | 2026-12-20 |
| P-5 | 역할 분리는 `SchedulingConfig`를 고치지 않고 **이미 있는 스위치 `musictycoon.jobs.enabled`를 Spring 프로필로** 켠다: `prod` = api(작업 끔), `prod,worker` = worker(작업 켬). 세영 파일 변경 없음. 로컬 시험에서 스케줄러 스레드가 worker 1 · api 0임을 확인 | 2026-12-20 |
| — | caddy-ratelimit 고정 버전 `v0.1.0`: 빌드 성공으로 존재 확인 (ADR-027) | 2026-12-20 |
| — | `/actuator/health/**` · `/actuator/info`를 서버에서 토큰 없이 연다(컨테이너 상태 검사 · 배포 스모크용). 인터넷에서는 Caddy가 health만 통과시킨다 | 2026-12-20 |
| — | `FoundationTest`(표 53개) · `OpsConsoleTest`(채널 10개)의 낡은 기대값을 고침. 둘 다 MR !65(AI 매니저)에서 생긴 차이 | 2026-12-20 |
| — | MR !66(사옥 다섯 방 · 경영 기능) 병합 뒤 AI를 맞춤: `Page.Start`가 없어져 AI 빌드가 컴파일되지 않던 것을 고침(화면 이동은 허용 목록으로), 휴식 규칙(4 · 2 · 1분 연속 회복), 친밀도 · 듀오 · 풀 세션 · 첫 해금 보너스, 앵콜 공연 · 팬, 분당 순수익 · 자금 소진 예상, 창립 안내를 규칙 문서와 스냅숏에 반영. 세영 파일 변경 없음 | 2026-12-20 |
| P-4 | ARTIST ON 하루 질문 수는 설치당 **10개**. 배포할 때 `deploy.sh`의 운영 한도(`OPS_CONFIG`)가 넣는다 | 2026-12-20 |
| P-8 · Q1 · Q3 | AWS는 **크레딧 없는 개인 계정**. 운영은 **2026-12-22 ~ 12-24 (3일)**, 24일에 일주일(12-31까지) 연장 여부를 정한다. 연장하면 Terraform `expires`를 2026-12-31로 바꾼다 | 2026-12-20 |
| P-11 | 앱 서버는 **t4g.small 온디맨드**. 운영 기간이 무료 체험(2026-12-31까지) 안이라 서버 값이 0원이고 스팟 중단도 없다. 예상: 3일 약 4,600원, 10일 약 14,300원 (RDS · 고정 IP 등, 예상 단가 기준). Terraform `app_instance_types = ["t4g.small"]`, `app_spot = false` | 2026-12-20 |
| P-1 | ARTIST ON 빌드에 **인터넷 권한을 연다**. `ArtistOnBuild`의 모든 변형이 `ARTIST_ON_AI`를 넣고, 매니페스트는 백업 끔만 남긴다. 게임 계산은 그대로 기기 안. `-apiServer https://host/`로 AI 서버 주소를 넣고(본 게임 빌드와 같은 `BuildServerAddress`), 예전 완전 오프라인 빌드는 `-artistOffline`. 세영 파일 수정은 준수가 결정 | 2026-12-20 |
| P-2 | 최고 편성 찾기를 공용 함수 `Agency.BestLineup(style, allowed)`(`Simulation/BestLineup.cs`)로 꺼냈다. 녹음실 추천(`AlbumPlayer.Arrange`)과 AI 스냅숏이 같이 쓴다. 세영 체크 436개 통과, AI 스냅숏은 바꾸기 전과 바이트 단위로 같다 | 2026-12-20 |
| P-14 | ARTIST ON 평가는 **무료로만** 한다. 유료 실행(Claude 호출)은 하지 않는다. 대신 `artiston_eval.py --free`: 실제 검색 모델(bge-m3 · 재순위, CPU)과 실제 그래프에 정해진 답을 내는 대역 LLM을 끼워 근거 검색 · 도구 충분성 · 숫자 검사 · 재시도를 잰다. 골든셋은 49문항(규칙 34)으로 늘림 | 2026-12-20 |
| P-10 · v4 | 부하 시험은 **이 PC에서 서버와 k6를 동시에**, Docker Desktop Linux VM 안에서 컨테이너별 코어 고정(api 2부터, db 6부터 수준만큼, k6 12-15). WSL2 배포판은 따로 두지 않는다. 1,000명 대신 **축소 시험**(0.5 · 1 · 2코어)으로 운영 노드를 예측하고, AWS에서는 보정 10분 · 100명 10분 · 배포 중 30명만 돈다 (시험 설계 v4) | 2026-12-20 |
| P-15 | ARTIST ON 답변 피드백을 만든다: `POST /api/v1/ai/artiston/feedback`(설치 토큰), 표 `ai_install_feedback`(설치 · 답 하나에 한 번), AI 패널의 좋아요 · 아쉬워요 버튼. 짧은 운영 동안 답 품질을 볼 근거가 된다 | 2026-12-20 |
| Q2 · Q5 | Claude 비용은 3만 원과 **따로 하루 $1** (`ai.daily.cost.usd=1.00`을 배포 때 넣음). 배포 시간대는 **제한 없음** | 2026-12-20 |
| P-7 · P-12 · P-13 · Q4 · Q6 | TS-048(ARTIST ON 서버 전환)은 **운영 기간에 적용하지 않는다**. GitLab CI는 **운영 기간에 꺼 두고** 이 PC에서 `ci/build.sh` · `ci/deploy.sh`로 배포한다. 공용 러너는 **없다**(API 확인: 이 프로젝트에 쓸 수 있는 러너 0대), OIDC는 **쓸 수 있다**(GitLab 19.6, discovery 공개). 그래서 CI를 켤 때는 로컬 러너 + OIDC(`enable_oidc = true`). 운영 콘솔은 하위 도메인 `admin.<도메인>`. 비용이 모자라도 자체 운영 DB는 허용하지 않는다 | 2026-12-20 |

## 아직 검증하지 못한 것

AWS 계정(P-8)이 아직 없고 CI는 운영 기간에 꺼 두어서(P-12) 로컬에서 확인할 수 없었다. 처음 실행할 때 이 순서로 본다.

| 대상 | 로컬에서 한 것 | 남은 확인 | 시험 |
| --- | --- | --- | --- |
| Terraform `envs/test` · `bootstrap` | `fmt` · `validate` 통과 (aws provider 6.75) | `plan` → `ci/gate.sh policy` → H1 → `apply` | T-C1-1 |
| 앱 노드 부팅 (`user_data`) | 문법만 | compose 플러그인 `v2.29.7` 다운로드 주소, EIP 연결, DuckDNS 갱신 | T-C2-1 |
| `ci/deploy.sh` · `ci/verify.sh` (SSM Run Command) | 문법만 | 명령 전달 · 결과 읽기 · 되돌리기 | T-C2-1, T-C3-1 |
| 비상 정지 Lambda | 코드 검토 | `DRY_RUN=1` 연습 | T-$5 |
| `ci/prices.py` (AWS 가격 API) | 응답 해석 단위 시험 | 실제 조회 · 대체값 목록 | T-$1 |
| `ci/perf-smoke.sh` | 40 rps로 낮춤, k6 `rps.js` 있음 | 기준선 파일(`baseline-p0.json`)을 첫 통과 실행에서 사람이 기록 | T-P0 |

