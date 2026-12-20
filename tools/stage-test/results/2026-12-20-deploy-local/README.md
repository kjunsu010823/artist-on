# 로컬 배포 시험 (2026-12-20)

인프라 코드 I1~I8을 [배포 설계](../../../../docs/07-tech/deploy-cicd.md) 7.4 구조대로 만든 뒤, 로컬 스테이징에서 무중단 전환 · 역할 분리 · 진입점 · 이관 리허설을 확인했다.

## 조건

| 항목 | 값 |
| --- | --- |
| 장비 | 개발 PC (Windows 11, Docker Desktop) |
| Compose 프로젝트 | `musictycoon-stage` (포트 18081~18083, 28080/28443). 다른 프로젝트는 건드리지 않았다 |
| 이미지 | `musictycoon-api:stage-a` · `stage-b` (같은 코드, 빌드 인자 `GIT_SHA`만 다름), `musictycoon-caddy:local` (Caddy 2.10 + caddy-ratelimit v0.1.0) |
| 배포 | `STAGE=1 deploy/bin/deploy.sh <sha>` |
| 전환 중 부하 | Caddy를 거쳐 `https://localhost:28443/actuator/health/readiness`에 0.2초마다 5개씩 동시 요청 |

## 무중단 전환

| 경우 | 결과 | 요청 수 | 200이 아닌 응답 | p50 / p99 / 최대 |
| --- | --- | --- | --- | --- |
| 첫 배포 (없음 → blue, stage-a) | 성공 | — | — | — |
| blue → green (stage-b) | 성공 | 376 | **0** | 19 / 45 / 57 ms |
| green → blue (stage-a) | 성공 | 358 | **0** | 19 / 42 / 45 ms |
| 잘못된 이미지 (태그 stage-bad, 안의 SHA는 stage-a) | **전환 전에 멈춤**, 이전 색이 계속 응답 | 120 | **0** | — |
| 전환 뒤 공개 확인 실패 (일부러 틀린 포트) | **Caddy를 이전 색으로 되돌림**, 새 색 제거 | 462 | **0** | — |
| 이미 운영 중인 SHA를 다시 배포 | "이미 운영 중, 할 일 없음" (T-A2) | — | — | — |

## 역할 분리 · 진입점 · 요청 제한

| 확인 | 기대 | 결과 |
| --- | --- | --- |
| api · worker의 `/actuator/info` | role api / worker, SHA 일치 | 일치 |
| 스케줄러 스레드 (`/proc/1/task/*/comm`) | worker 1, api 0 | worker 1, api 0 |
| 공개 `/actuator/health`, `/actuator/health/readiness` | 200 | 200 |
| 공개 `/actuator/info` · `/actuator/env` · `/admin/*` · `/swagger-ui/*` · `/v3/api-docs` | 404 | 404 |
| `POST /api/v1/ai/artiston/session` 1분에 7번 (ADR-027, 분당 5회) | 400 다섯 번 뒤 429 | 400 400 400 400 400 429 429 |
| 내부 `:8088` (운영 콘솔 → 현재 색) | UP | UP |
| HSTS 헤더, `Server` 헤더 제거 | 있음 / 제거 | 있음 / 제거 |

## 이관 리허설 (T-L9-1 · T-L9-2)

원본: `V20261220.1000`까지만 적용한 스테이징 DB에 실제 API로 기획사 9개를 만든 상태(게스트 → 기획사, 원장에 START_FUNDS). `deploy/bin/rehearse-migration.sh stage-b --from-stage`:

| 항목 | 결과 |
| --- | --- |
| 적용된 마이그레이션 | 1개 (`V20261220.2000` ARTIST ON AI) |
| Flyway 시간 | 약 1초 (needs_window false, 한도 300초) |
| 리허설 전체 | 24초 (덤프 + 복원 13초) |
| 원장 불변식 9개 | 위반 0, 종료 코드 0 |
| 같은 원본을 일부러 두 군데 망가뜨림 (잔액 +1, 원장 행 하나 복제) | 위반 4 (지갑 ≠ 원장 2, 마지막 잔액 1, 한 번만 일어나야 할 지급 2번 1), 종료 코드 1 |

## 이 시험으로 찾아 고친 문제

| 문제 | 영향 | 고친 방법 |
| --- | --- | --- |
| `/actuator/health/readiness`가 401 (`/actuator/health`만 열려 있었다) | 컨테이너 상태 검사가 통과하지 못해 첫 배포가 180초 뒤 실패 | `SecurityConfig`에서 `/actuator/health/**` · `/actuator/info`를 연다. 시험 `FoundationTest.probesAndVersionAreOpenWithoutAToken` |
| Caddy `handle`에 경로 두 개 | Caddy가 뜨지 않음 | 이름 붙인 매처 `@hidden` 하나로 |
| compose가 태그로 `GIT_SHA`를 넣었다 | 스모크의 SHA 확인이 늘 통과해, 잘못된 이미지가 운영에 들어갈 수 있었다 | 제거. 이미지에 빌드 때 넣은 SHA만 보인다 |
| `load_env`가 변수를 내보낸 뒤 `setvar`는 파일만 바꿨다 | worker가 이전 SHA로 떴다 | `setvar`도 내보낸다 |
| 공개 확인 실패가 경고뿐이었다 | Caddy가 계속 재시작하는데 스크립트는 "완료" | 시작 전에 `caddy validate`, 전환 뒤 공개 확인이 실패하면 되돌린다 |
| 스테이징에서 `public_check`가 443 포트 | 잘못된 경고 | 스테이징은 28443 |
| Git Bash에서 컨테이너 경로 변환 | `caddy validate`가 Windows 경로를 읽음 | `docker compose` 호출에만 `MSYS_NO_PATHCONV=1` (curl의 `/dev/null`은 변환이 필요하다) |
| `OpsConsoleTest`가 채널 9개를 기대 | MR !65에서 AI 채널이 생긴 뒤로 낡은 값 | 10 |

고친 뒤 서버 전체 시험(`./gradlew test`) 통과.
