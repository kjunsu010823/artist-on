# 축소 시험 (Scale-down)

[시험 설계 v4](../../../docs/07-tech/deploy-test-plan.md) 3.6 · 5.7의 도구다. 이 PC에서 서버(api · db)와 k6를 동시에 돌리되, 서로 다른 코어에 고정하고 CPU를 0.5 · 1 · 2코어로 줄여 같은 부하를 건다. 처리량이 CPU에 비례하면 요청당 CPU로 운영 노드(t4g.small + db.t4g.micro)의 순간 · 지속 용량과 크레딧 추가 요금을 예측한다.

| 파일 | 내용 |
| --- | --- |
| `compose.yaml` | 프로젝트 `mtscale` (127.0.0.1:18590 · 13591). CPU · 코어 · 메모리는 환경 변수로 |
| `sweep.sh [결과 폴더]` | 수준마다 새 스택 → 예열 60초 → 고정 구간 → 단계(처음 실패하면 멈춤, MST). 그동안 컨테이너 CPU를 0.5초마다 기록 → `predict.py` |
| `predict.py <결과 폴더> [--k 실측]` | 단계별 CPU를 바탕 CPU + 요청당 CPU로 나누고, 축소 유효성 검사 → 운영 예측(순간 · 지속) → 시나리오별 추가 요금. `prediction.md` · `.json`을 쓴다 |
| `cloud.json` | 운영 노드 · k · 여유율 · 플레이어당 rps · 시나리오 (가정값, 바꿔 쓴다) |
| `test_predict.py` | 합성 결과로 `predict.py` 단위 시험 (Docker 없음) |
| `../k6/rps.js` · `../k6/players.js` | 일정 도착률 단계 · 플레이어 모델 |

```bash
ci/build.sh <sha>    # musictycoon-api:<sha>
PYTHON=src/ai/.venv/Scripts/python API_IMAGE=musictycoon-api:<sha> tools/stage-test/scale/sweep.sh tools/stage-test/results/<날짜>-scale
```

다른 Compose 프로젝트(`musictycoon`, `musictycoon-public-*`, `mtstage`, `mtbench`, `aieval`, `fastro-*`)와 포트가 겹치지 않고, 끝나면 `mtscale`만 내린다. 측정 중에는 빌드 · Unity · 다른 부하를 돌리지 않는다.
