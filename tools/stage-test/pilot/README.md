# 파일럿 부하 측정 도구

설계용으로 처리 한계와 병목을 빠르게 재는 도구다. 결과는 [../results/2026-12-20-pilot/summary.md](../results/2026-12-20-pilot/summary.md)에 있다. 본 측정 도구(14일 치 시드 · 예열 · 반복 · 판정)는 [테스트 설계](../../../docs/07-tech/deploy-test-plan.md) 7장에 따라 `tools/stage-test/`에 만든다.

| 파일 | 내용 |
| --- | --- |
| `compose.yaml` | Compose 프로젝트 `mtbench`: mysql 8.4(2 CPU · 1 GB, 127.0.0.1:13491) + api(2 CPU · 768 MB, 127.0.0.1:18490). `DB_FLAGS` 환경 변수로 DB 주소 뒤에 드라이버 옵션을 붙인다 |
| `pilot.js` | k6. 시험 계정을 만들고(개발용 기획사 엔드포인트) 요청 비율 3 : 1 : 1 : 1.5로 단계별 일정 도착률 부하를 건다. `RATES`, `STEP`, `USERS`, `BASE` 환경 변수 |
| `stats.sh` | `docker stats`를 1초마다 CSV로 남긴다 |
| `ab.sh <이름>` | 스택을 새로 띄우고 → 부하 → DB 쿼리 시간 합계를 저장한다 |

```bash
cd tools/stage-test/pilot
./ab.sh base                                   # 기존 설정
DB_FLAGS='&useLocalSessionState=true&...' ./ab.sh flags
docker compose down -v                         # mtbench만 정리
```

다른 Compose 프로젝트(`musictycoon`, `musictycoon-public`, `aieval`)와 포트가 겹치지 않는다. Git Bash에서 실행한다.
