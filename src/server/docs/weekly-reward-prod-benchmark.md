# 주간 팬 랭킹 보상 Batch 운영 프로필 비교 시험

측정일 2026-12-21. 테스트 대상 서버 구현은 18b2b4e다. 팬 랭킹 보상이 참가자 전체로 확대되면서 정산 부하와 장애 복구를 함께 검사했다.

## 환경과 재현

- 로컬 Docker의 독립 브리지 네트워크와 새 MySQL 8.4 데이터베이스를 사용했다. 실제 운영 데이터베이스는 사용하지 않았다.
- prod API (2 vCPU 제한, 메모리 640MiB, Hikari 10개, HTTP 스레드 24개)와 prod,worker (2 vCPU 제한, 메모리 400MiB, Hikari 4개, restart unless-stopped)를 컨테이너로 분리했다. DB는 2 vCPU, 1GiB, InnoDB buffer pool 128MiB, max connections 80이었다.
- 월요일 주간 집계가 닫힌 시점으로 게임 시계를 고정하고 시장·정산 스케줄러 확인 간격만 1초로 줄였다. 복구 간격은 운영 기본 5초를 유지했다. 각 외부 서비스는 사용하지 않았다.
- 10,000개 기획사, 100,000건 발매, 100,000건 팬 증감 기록을 동일하게 생성했다. 48개 로그인 계정으로 6개 API를 조회했다. 10·30·50% 경계의 동점을 검증했다.
- 비교 전 JAR는 18b2b4e 서버 복제본에서 WeeklyRewards의 FAN_PAGE_SIZE를 10으로 설정하고 mail.sendItemRewards를 단일 첨부별로 호출하며 발송 마커를 건별 UPDATE하도록 재구성했다. 개선 후에는 18b2b4e의 100건 일괄 INSERT/UPDATE를 사용했다. 기존 운영 배포본의 비교값으로 해석하지 않는다.

```powershell
./gradlew.bat bootJar
python -u tools/weekly_reward_crash_load.py --jar build/libs/musictycoon-server-0.1.0-SNAPSHOT.jar --label after --out build/weekly-prod-benchmark
# 별도 복제본에서 비교 전 JAR를 빌드한 다음 같은 테스트 실행
python -u tools/weekly_reward_crash_load.py --jar <before-jar-path> --label before --out build/weekly-prod-benchmark
```

## 결과

| 항목 | 개선 전 | 개선 후 |
| --- | ---: | ---: |
| 페이지 크기 | 10 | 100 |
| 재시작 Batch 실행 시간 | 69.146초 | 5.542초 |
| 강제 종료부터 정산 완료까지 | 85.390초 | 21.375초 |
| 강제 종료부터 작업자 readiness까지 | 15.093초 | 15.547초 |
| 24 동시, 1,200건 p95 | 177.62ms | 184.77ms |
| 24 동시 처리량 | 237.12 RPS | 223.03 RPS |
| 48 동시, 6,000건 p95 | 193.24ms | 197.36ms |
| 48 동시 처리량 | 374.08 RPS | 364.36 RPS |
| HTTP 오류 | 0/7,200 | 0/7,200 |
| 최종 우편 | 10,000 | 10,000 |
| 총 바이닐 | 195,095 | 195,095 |
| 중복·누락 | 0 | 0 |

배치 재시작 실행 시간은 92.0% 감소했고 전체 복구 시간은 75.0% 감소했다. API p95는 각각 4.0%, 2.1% 증가했다. 두 시험 모두 API 오류는 없었다. 부하 시간과 정산 종료 시점이 달라 API 처리량을 동일한 평상시 성능으로 해석할 수 없다.

## 장애 복구 증거

첫 100건이 커밋된 후 105번째 우편 INSERT에서 단 한 번 대기하는 시험 전용 트리거를 설치했다. Java 작업자에게 SIGKILL을 보내고 Docker 자동 재시작을 확인했다. 재시작 시 같은 JobInstance의 기존 실행은 FAILED, 복구 실행은 COMPLETED였으며 완료된 보상 계획 단계를 재실행하지 않았다. 9,900건만 추가로 확정됐다. 재시작 횟수는 두 시험 모두 1회다.

전체 기획사의 순위, 각 칭호 구간과 지급량, 우편 첨부, 총액이 정확했다. 두 비교 결과의 SHA256은 ae529005e3ae7b70133c88de20dfe32b9f7319c484e5e60ed4bdee311d6c9e4a로 동일하다. 1위 보상 수령과 중복 수령 거절도 확인했다. 첫 시도에서 DB 스레드의 대기 상태 문자열 조건으로 종료 시점을 놓쳐 실제 종료 시험 결과에서 제외하고, 커밋 건수로 포착하도록 도구를 수정했다.

원시 측정 결과는 [전](benchmarks/weekly-reward-before.json), [후](benchmarks/weekly-reward-after.json)를 참고한다. 직전 서버 전체 회귀 테스트는 238건 중 237건 통과, 0 실패, 선택 실행 기존 MarketLoadTest 1건 제외였다.

이 시험은 운영 설정을 재현한 격리 컨테이너 기반 검증이다. 실제 RDS 네트워크 지연, Kubernetes나 EC2 자원 공유, 공용 Caddy 접속 및 장기 트래픽은 범위 밖이다.
