# ADR-028 연결 수락 설정: 커널 대기열 · Tomcat 값은 인프라가 주입

| 상태 | 날짜 | 관련 |
| --- | --- | --- |
| 채택 (검증 대기) | 2026-12-20 | ADR-012, ADR-023, ADR-025, Notion TS-050 · 051 |

## 맥락

- TS-050: 동시 접속이 몰릴 때 연결 거부는 HTTP보다 앞, 운영체제의 수신 대기열에서 일어났다. 서버 쪽 개선으로 Tomcat 대기열 요청값 100 → 1,024, 요청 스레드 200 → 24(HikariCP 10과 맞춤)를 적용했고 환경 변수 `MUSIC_TYCOON_ACCEPT_COUNT` · `MUSIC_TYCOON_HTTP_THREADS`로 바꿀 수 있게 했다.
- Linux에서는 `net.core.somaxconn`(Amazon Linux 2023 기본 4,096)이 대기열 요청값의 상한이다. 컨테이너는 네임스페이스마다 이 값을 따로 가진다.
- TS-051: 1,500명부터 Tomcat 24개와 HikariCP 10개가 함께 포화됐다. DB CPU를 4 → 2개로 줄이면 처리량이 865 → 555건/초로 떨어졌다. **운영 RDS db.t4g.micro는 vCPU 2개**다.
- 운영 진입점은 Caddy다. Caddy → api는 연결을 재사용하므로 몰림은 주로 "인터넷 → Caddy" 구간에서 생긴다.

## 결정

1. **값의 주인:** 코드 기본값은 안세영(ADR-023). 운영 · 스테이징의 실제 값은 인프라가 compose 환경 변수와 SSM 파라미터로 주입한다.

| 설정 | 운영 시작값 | 근거 |
| --- | --- | --- |
| `MUSIC_TYCOON_ACCEPT_COUNT` | 1,024 | TS-050 채택값 |
| `MUSIC_TYCOON_HTTP_THREADS` | 24 | TS-050 채택값. 노드 vCPU가 2개라도 DB 대기가 대부분이라 줄이지 않는다 |
| HikariCP 최대 | 10 | RDS micro 최대 연결(약 60~80) 안에서 블루/그린 두 벌 + worker + 관리 = 10 × 2 + 4 + 4 |
| api 컨테이너 `sysctls: net.core.somaxconn` | 4,096 | 대기열 요청값이 잘리지 않게 |
| Caddy 컨테이너 `sysctls: net.core.somaxconn` | 4,096 | 인터넷 쪽 몰림을 받는 곳 |
| 노드 `net.ipv4.tcp_max_syn_backlog` | 4,096 | SYN 대기 |

2. **확인:** T-L10(로컬 Linux, 1,000명 같은 초 로그인)에서 `ListenOverflows` · `ListenDrops` 증가 0, TCP 거부 0. 클라우드 T-C3에서 같은 지표를 노드 exporter로 본다.
3. **DB CPU가 처리량을 정한다(TS-051).** 운영 DB는 vCPU 2개라서 TS-051의 "DB 2 CPU" 조건(555건/초)을 클라우드 상한의 출발점으로 삼는다. 1,000명 평상 폴링은 약 267건/초(TS-043 실측)라서 이 상한의 약 48%다.

## 대안

| 대안 | 버린 이유 |
| --- | --- |
| 스레드 200(기본값) 유지 | TS-050에서 DB 대기 스레드 189개, 연결 획득 21.7 ms. 24로 줄인 뒤 2.2 ms |
| 커널 값 손대지 않음 | 기본 4,096이면 충분할 수 있다. 다만 컨테이너 기본값은 배포판마다 달라 명시한다 |

## 되돌릴 조건

T-C3에서 Caddy 앞 연결 거부가 0인데 api p95만 높으면 스레드 수를 안세영과 다시 맞춘다(인프라가 혼자 바꾸지 않는다).
