# ADR-018 관측: 노드 안 Prometheus + CloudWatch 경보 + 로컬 Grafana

| 상태 | 날짜 | 관련 |
| --- | --- | --- |
| 채택 | 2026-12-20 | ADR-019, ADR-021, 설계 6장 |

## 맥락

- 자동으로 운영하려면 사람이 화면을 보지 않아도 이상을 알아채고 조치해야 한다.
- 이미 있는 것:
  - 서버의 Micrometer · Prometheus 지표 (http 지연 히스토그램, Hikari, JVM, 게임 지표)
  - Grafana 대시보드 (`src/server/monitoring/grafana`)
  - `ServerInspector` 점검과 웹훅 경보
- 앱 노드 메모리는 4 GB이고, CloudWatch 사용자 지표 · 로그는 유료다.

## 결정

| 계층 | 수단 | 비용 |
| --- | --- | --- |
| 앱 · 호스트 지표 | 노드 안 Prometheus(보관 7일, 메모리 256 MB 제한) + node_exporter + Caddy 지표 | 0 |
| 대시보드 | 사람이 볼 때만 로컬 Grafana가 SSM 포트 포워딩으로 원격 Prometheus를 읽는다 | 0 |
| 인프라 경보 | CloudWatch 기본 지표 경보 9개(무료 10개 안) → SNS 메일 | 0 |
| 앱 경보 | Prometheus 규칙 → 기존 웹훅. 기준: 5분 p95 > 300 ms, 5xx > 1%, 503/429 > 0.5%, Hikari 대기 > 50 ms, 힙 > 85%, 스왑 사용 > 200 MB | 0 |
| 자동 실행기용 상태 | `ci/status.sh`가 health · 버전 · 경보 · 오늘 비용 · 크레딧 잔고를 JSON 하나로 출력한다 | 0 |
| 로그 | Docker json-file 10 MB × 3 순환. 오류 로그 요약은 `status.sh`가 최근 15분을 센다 | 0 |

## 대안

| 대안 | 버린 이유 |
| --- | --- |
| 노드 안 Grafana | 메모리 약 150 MB. 사람이 볼 때만 필요하다 |
| CloudWatch Logs · 사용자 지표 | 수집 GB당 · 지표당 요금이 든다 |
| Grafana Cloud 무료 | 외부 계정과 원격 쓰기 설정이 하나 더 는다. 다음 범위 |
| Amazon Managed Prometheus | 수집 · 저장 요금이 든다 |

## 결과

- 얻는 것: 관측 비용 0원. 자동 실행기와 사람이 같은 상태 정보를 본다.
- 치르는 것: 노드가 바뀌면 Prometheus 기록(최대 7일)이 사라진다. 성능 시험 결과는 k6 결과 파일로 따로 남기므로 영향은 작다.

## 검증

T-L2-6(경보 규칙 발동 시험: 일부러 5xx를 내서 웹훅 도착), T-C2-5(CloudWatch 경보 시험 발송).

## 되돌릴 조건

운영 중 노드 교체로 장애 분석 기록을 잃는 일이 생기면 Grafana Cloud 무료 원격 쓰기를 추가한다.
