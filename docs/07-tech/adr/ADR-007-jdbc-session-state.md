# ADR-007 MySQL 드라이버 세션 상태를 클라이언트가 기억

| 상태 | 날짜 | 관련 |
| --- | --- | --- |
| **채택 (측정됨)** | 2026-12-20 | ADR-022, 파일럿 결과 |

> **2026-12-20 이관 (ADR-023):** 이 결정의 서버 코드 구현은 안세영 담당이다 (TS-053). 아래 내용은 인프라가 기대하는 결과와 확인 방법으로 남긴다. 구현 세부는 TS 이슈의 측정을 따른다.

## 맥락

파일럿 부하 시험의 DB 쿼리 통계(`performance_schema`)에서, 상위 22개 쿼리 시간 151.5초 중 **45.9초(30%)**가 데이터를 읽지 않는 세션 설정 왕복이었다.

| 문장 | 호출 수 | 합계 |
| --- | --- | --- |
| `SET autocommit = ?` | 118,328 | 19.64초 |
| `COMMIT` | 59,168 | 11.28초 |
| `SET SESSION TRANSACTION READ WRITE` | 32,911 | 5.94초 |
| `SET SESSION TRANSACTION READ ONLY` | 32,910 | 5.36초 |
| `SELECT @@SESSION.transaction_isolation` | 18,245 | 3.69초 |

Spring의 트랜잭션 처리가 요청마다 연결 상태(자동 커밋, 읽기 전용, 격리 수준)를 바꾸고 되돌린다. MySQL Connector/J는 기본 설정에서 이 상태를 서버에 매번 묻거나 보낸다.

## 결정

DB 주소에 다음 드라이버 옵션을 붙인다.

```
useLocalSessionState=true        # 자동 커밋 · 격리 수준을 드라이버가 기억하고, 같으면 보내지 않는다
useLocalTransactionState=true    # 트랜잭션이 없으면 commit · rollback을 보내지 않는다
cacheServerConfiguration=true    # 연결할 때 서버 변수 조회를 캐시한다
readOnlyPropagatesToServer=false # 읽기 전용 표시를 서버로 보내지 않는다 (애플리케이션 쪽 표시만 유지)
cachePrepStmts=true&prepStmtCacheSize=250&prepStmtCacheSqlLimit=2048
```

## 대안

| 대안 | 버린 이유 |
| --- | --- |
| Hikari `autoCommit=false` | `@Transactional` 밖의 쓰기가 커밋되지 않고 연결 반환 때 롤백될 수 있다. 위험하다 |
| `@Transactional(readOnly=true)`를 코드에서 제거 | 코드 변경 범위가 넓다. 같은 효과를 드라이버 설정으로 얻는다 |
| 아무것도 안 하고 큰 DB를 쓴다 | 비용이 는다 |

## 근거 (실측, 2026-12-20, 로컬 · API와 DB 각 2 CPU)

| 지표 | 기존 | 드라이버 옵션 적용 | 변화 |
| --- | --- | --- | --- |
| 통과한 최대 단계 (p95 < 200 ms) | 250 rps (350 단계에서 붕괴) | **450 rps** (p95 10.1 ms, 오류 0, 시험한 최대 단계) | +80% (단계 기준) |
| 포화 처리량 (밀려도 처리한 양) | 335~358 rps | 약 680 rps (1,000 rps 요청 시, 예열 없음) | 약 2배 |
| 350 rps에서 p95 | 2,420 ms | 9.1 ms | — |
| HTTP 요청당 DB 시간 | 3.80 ms | 1.91 ms | **−50%** |
| HTTP 요청당 DB 문장 수 | 13.2 | 11.5 | −13% |
| 450 rps에서 CPU (API / DB) | 포화 (200% / 190%) | 106% / 103% | — |

원자료: `tools/stage-test/results/2026-12-20-pilot/` (`k6-base.log`, `k6-flags.log`, `digest-*.txt`, `stats-*.csv`)

## 결과

- 얻는 것: 코드를 바꾸지 않고 처리 한계가 약 1.8배 늘었다. 같은 부하에 필요한 DB CPU가 절반이다. 이것만으로 1,000 CCU의 필요 자원이 크게 준다 (설계 3장).
- 치르는 것:
  - `readOnlyPropagatesToServer=false`이면 MySQL 서버가 읽기 전용 트랜잭션에서의 쓰기를 막아 주지 않는다. 코드 검토와 테스트로 보완한다.
  - 드라이버가 기억한 상태와 서버 상태가 어긋나면 위험하다. 앱이 `SET` 문을 직접 보내면 어긋날 수 있으므로 금지한다.

## 검증

- T-P1 (3회 반복 A/B, 14일 치 시드 데이터): 처리 한계 +50% 이상이고 요청당 DB 시간 −35% 이상.
- T-L1-1: 기존 통합 테스트 실패 0.
- 코드 검사: `jdbc.sql("SET ` 같은 직접 세션 변경이 0개.

## 되돌릴 조건

통합 테스트 실패, 트랜잭션 격리 관련 데이터 불일치가 하나라도 나오면 옵션을 하나씩 빼며 원인을 찾는다. `readOnlyPropagatesToServer`를 가장 먼저 뺀다.
