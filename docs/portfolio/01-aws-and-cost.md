# 01. AWS 운영 환경과 비용

예산 3만 원 안에서 1,000명이 2주 쓸 수 있는 운영 환경을 만드는 것이 목표였습니다. 숫자는 모두 [배포 · CI/CD 설계](../07-tech/deploy-cicd.md) 4.2 · 4.3의 **추정치**(14일 · 1,000명 · 부가세 포함)입니다.

## 구성

| 영역 | 구성 | 이유 |
| --- | --- | --- |
| 네트워크 | VPC `10.20.0.0/16`, 퍼블릭 서브넷에 앱 · AI 노드, RDS는 프라이빗 서브넷 | NAT 게이트웨이를 쓰지 않으려고 노드를 퍼블릭에 두고 접속은 SSM으로 |
| 앱 노드 | EC2 t4g.small 한 대 (2 vCPU · 2GB) 안에 컨테이너 6개 | Caddy, api blue, api green, worker, admin(nginx), Prometheus |
| AI 노드 | 스팟 Auto Scaling 0~1대 (m7g · t4g.large, 8GB), 고정 사설 IP | 평소 0대, 필요한 시간만 켬 (`ai:on hours=N`, N ≤ 8) |
| DB | RDS MySQL 8.4 `db.t4g.micro` 단일 AZ | 다중 AZ 대비 비용 절감 |
| 진입점 | Caddy + DuckDNS + Let's Encrypt | ALB 대신, 인증서 자동 |
| 비밀값 | SSM Parameter Store | Secrets Manager 대신 |
| 비용 안전장치 | 무료 경보, Budgets, 넘으면 Lambda가 정지 | Cost Explorer 매시간 조회 대신 |

앱 노드 컨테이너는 읽기 전용 파일시스템 · 권한 상승 금지 · 루트 아닌 사용자로 실행하고, 메모리 상한을 컨테이너마다 둡니다.

![앱 노드 속](assets/aws-architecture.png)

## 비용을 줄인 방법

| # | 설정 | 14일 절감 (추정) |
| --- | --- | --- |
| 1 | NAT 게이트웨이 없음 (퍼블릭 서브넷 + SSM) | 약 3.2만 원 |
| 2 | AI 노드는 켤 때만 (상시 스팟 대비 30시간 사용) | 약 1.5만 원 |
| 3 | ALB 대신 Caddy | 약 1.6만 원 |
| 4 | RDS 단일 AZ · micro | 약 1.5만 원 |
| 5 | EC2 Graviton · 스팟 | 약 1.7만 원 |
| 6 | DuckDNS · Let's Encrypt | 0원 |
| 7 | Secrets Manager 대신 SSM | 약 0.25만 원 |
| 8 | 무료 경보로 예산 감시 | 약 0.5만 원 |
| | **합계** | **약 10.25만 원** |

이 설정이 없으면 약 13.14만 원, 지금 구성은 **약 2.89만 원**(AI 노드 30시간 포함)으로 예산 3만 원 안입니다.

- AI 절감(2번)은 **상시 켜 둔 스팟 대비** 값입니다. 상시 온디맨드와 비교하면 약 4.3만 원입니다.
- 실제 운영은 12월 t4g.small 무료 체험이라 앱 노드가 0원이고, 12-31까지 약 1.4만 원으로 예상했습니다.
- 서버 성능 개선(필요한 vCPU −63%)으로 서버를 작게 쓴 효과는 위 표와 별개입니다. 최적화 전 크기였다면 약 25만 원으로 보았습니다.

![비용 절감](assets/cost-savings.png)

## 배포

- **블루/그린**: 새 버전(green)을 띄워 상태 확인을 통과하면 Caddy가 넘깁니다. 플레이 중 배포 2회에서 5xx와 연결 실패 0건이었고, 이전 버전으로 되돌리는 데 73초가 걸렸습니다(기준 120초).
- **Terraform**: 네트워크, 노드, DB, 비밀값, 경보를 코드로 관리합니다.
- **자동 실행과 비용 가드레일**: 배포 직전에 AWS 가격 API로 실제 단가를 읽어 비용을 다시 계산하고, 예산을 넘기면 정지합니다 ([ADR-019](../07-tech/adr/ADR-019-cost-guardrails.md)).

## 12월 22일 첫 배포에서 막힌 네 곳

| 증상 | 원인 | 수정 |
| --- | --- | --- |
| 배포 스크립트가 서버에서 실패 | Windows 줄바꿈(CRLF) | LF로 고정 |
| 고정 IP를 붙이지 못함 | NAT 없이는 EIP API에 닿지 못함 | 부팅 때 임시 IP를 쓰도록 변경 |
| DB 백업 설정이 거절됨 | 새 계정 Free 플랜의 백업 보관 1일 제한 | 보관 일수를 변수로 분리 |
| Terraform 적용 오류 | 아직 없는 ID에 `for_each` | `count`로 변경 |

## 판단 근거 (ADR)
[컴퓨트](../07-tech/adr/ADR-003-compute.md) · [데이터](../07-tech/adr/ADR-004-data-tier.md) · [진입점](../07-tech/adr/ADR-005-edge.md) · [네트워크](../07-tech/adr/ADR-006-network.md) · [비밀값](../07-tech/adr/ADR-016-secrets.md) · [IaC](../07-tech/adr/ADR-017-iac.md) · [관측](../07-tech/adr/ADR-018-observability.md) · [비용 가드레일](../07-tech/adr/ADR-019-cost-guardrails.md) · [AI 노드 배포](../07-tech/adr/ADR-020-ai-deploy.md)
