# ARTIST ON · 서버 · 인프라 · AI · QA 포트폴리오

두 명이 서버부터 화면까지 만든 모바일 방치형 기획사 경영 게임 **ARTIST ON**에서, 제가 맡은 **AWS 인프라와 배포, AI 매니저, 운영 콘솔, 통합 QA**를 정리한 저장소입니다.

이 저장소는 팀 프로젝트의 **전체 코드와 커밋 이력**이고, 이 README와 `docs/portfolio`에 제가 맡은 부분을 따로 정리했습니다. 게임 클라이언트(Unity), 서버 게임 로직, 서버 성능 개선, 캐릭터 원화는 팀원 안세영이 맡았습니다.

![AWS 아키텍처](docs/portfolio/assets/aws-architecture.png)

## 한눈에 보기

| 기간 | 2026-11-26 ~ 2026-12-23 (약 4주) |
| --- | --- |
| 팀 | 2명 (김준수, 안세영) |
| 제 역할 | 서버 · 인프라 · AI · QA |
| 기술 | AWS (EC2 · RDS · ASG · SSM · S3) · Terraform · Docker Compose · Caddy · GitLab CI/CD · Spring Boot · FastAPI · LangGraph · Qdrant · MCP · React · Prometheus · Grafana · k6 · Toxiproxy |

## 제가 맡은 네 가지

### 1. AWS 운영 환경과 배포 — 예산 3만 원 안에서
- Terraform으로 VPC, 앱 노드, AI 노드, RDS, 비밀값, 경보를 코드로 관리하고, GitLab CI로 이미지를 빌드해 **블루/그린으로 무중단 배포**합니다.
- 비용을 줄이려고 NAT 게이트웨이 대신 SSM 접속, ALB 대신 Caddy, RDS 단일 AZ, Graviton 스팟, 무료 DNS · 인증서를 택했습니다.
- 설계 문서 기준 추정으로 **1,000명이 2주 쓸 때 약 2.89만 원**입니다. 이 구성을 쓰지 않으면 약 13.14만 원으로 보았습니다.
- 12월 22일 실제 AWS에 첫 배포를 했습니다.

![비용 절감](docs/portfolio/assets/cost-savings.png)

→ [배포 · CI/CD 설계](docs/07-tech/deploy-cicd.md) · [ADR 모음](docs/07-tech/adr) · [정리 글](docs/portfolio/01-aws-and-cost.md)

### 2. AI 매니저 — 규칙은 검색하고, 내 상태는 도구로 읽고, 숫자는 검증
- 플레이어 질문 하나를 **LangGraph**가 `입력 검사 → 계획 → (규칙 검색 ∥ 게임 도구) → 답 → 숫자 검증` 순서로 처리합니다.
- 규칙 검색은 **bge-m3 하이브리드 검색(의미 + 단어) → 재정렬 → 근거 4개**이고 벡터 DB는 Qdrant입니다.
- 내 기획사 상태는 기존 조회 API 9개를 **MCP 서버**로 감싸 읽기 전용 토큰으로만 읽게 했습니다.
- 답에 근거에 없는 숫자가 있으면 코드가 잡아 한 번만 다시 쓰게 하고, 그래도 틀리면 안전한 문구로 답합니다.

![AI 노드](docs/portfolio/assets/ai-node.png)

→ [AI 매니저 설계](docs/07-tech/ai-manager.md) · [정리 글](docs/portfolio/02-ai-manager.md) · [소스](src/ai/aimanager)

### 3. 운영 콘솔 — 보고, 막고, 고치는 운영자 웹
- 실시간 관제(SSE), 트래픽, 서버 성능, 유저 흐름, 세션 다시 보기, 제재 센터, 밸런스 패치(시뮬레이션 → 승인 → 적용 → 롤백), 해시 체인 감사 로그를 갖춘 React 웹입니다.
- 이 콘솔로 요청당 SQL 수를 보다가 N+1 문제를 찾아 **제작 화면 조회 p95를 124ms에서 약 60ms로** 줄였습니다.

![컨트롤 룸](docs/07-tech/ops-console/control-room.png)

→ [운영 콘솔 설계](docs/07-tech/ops-console.md) · [정리 글](docs/portfolio/03-ops-console.md) · [소스](src/admin)

### 4. 통합 QA — 68개 케이스를 실제 환경에 가깝게
- 네트워크 · 배포 · 통합 영역의 케이스를 실행했고, **첫 실행 통과율은 68개 중 64개(약 94%)**입니다. 실패한 4개는 원인을 찾아 고쳤습니다.
- 찾은 결함은 14건이고 치명적인 것(S1)은 없었습니다. 12건을 고쳤고, 1건은 부분 개선, 1건은 다음 범위로 남겼습니다.
- 가장 큰 결함 두 개는 **API가 망가져도 경보가 울리지 않던 것**과 **게임 서버의 AI 호출이 항상 실패하던 것**이었고, 둘 다 실제 환경에 가깝게 시험해서 찾았습니다.

![통합 결과](docs/portfolio/assets/verify-integration-result.png)

→ [QA 결과 보고서](docs/07-tech/qa/qa-test-report-2026-12-21.md) · [정리 글](docs/portfolio/04-qa-and-troubleshooting.md)

## 저장소 구성

이 저장소는 팀 프로젝트 **전체 코드와 커밋 이력**입니다. 위 내용 중 제가 맡은 부분은 아래에 있습니다.

```
├─ docs/portfolio/   제가 정리한 글 4개와 이미지 (여기부터 읽기)
├─ docs/07-tech/     설계 · 결과 문서 원문 (배포, AI 매니저, 운영 콘솔, QA 보고서, ADR)
├─ src/ai/           AI 매니저 (FastAPI · LangGraph · MCP)
├─ src/admin/        운영 콘솔 (React)
├─ src/server/       게임 서버 (Spring Boot, 운영 콘솔 `ops` 패키지 포함)
├─ src/game/         게임 클라이언트 (Unity, 안세영)
├─ infra/            Terraform
├─ deploy/ ci/       Caddy · Docker Compose · 배포 스크립트 · GitLab CI
└─ tools/            시험 도구 (QA · 부하 · 시뮬레이터)
```

문서(`docs/`)와 소스(`src/` · `infra/` · `deploy/` · `ci/` · `tools/`)는 폴더로 나뉘어 있고, 글을 먼저 읽은 뒤 필요할 때 해당 소스로 들어가도록 위 순서로 정리했습니다.

## 밝혀 둘 것
- **팀 프로젝트입니다.** 게임 클라이언트(Unity), 서버 게임 로직, 서버 성능 개선, 캐릭터 원화는 팀원 안세영이 맡았습니다. 커밋 이력에서 작성자별로 구분됩니다.
- 비용 숫자는 **설계 문서의 추정치**(14일 · 1,000명 · 부가세 포함)입니다. 실제 운영은 12월 t4g.small 무료 체험을 써서 앱 노드 비용이 0원이었습니다.
- 운영 콘솔 화면의 유저와 숫자는 가상 플레이어 도구가 만든 시험 자료이고, 앱이 실제 휴대폰에서 보낸 사용 기록은 확인하지 않았습니다.
- 공개하면서 **커밋 작성자 이메일은 GitHub 비공개 주소로 바꿨고**(이름 · 날짜 · 내용은 그대로), 만료된 시험용 토큰이 들어 있던 부하 시험 결과 파일 3개는 이력에서 지웠습니다. 그래서 커밋 해시가 원본 저장소와 다릅니다.
- 게임 에셋(이미지 · 음악 · 영상)은 Git LFS로 저장되어 있습니다.
