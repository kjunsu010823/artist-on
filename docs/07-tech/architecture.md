# 기술 스택·아키텍처·배포

> 기술 스택 · 전체 아키텍처는 작성 예정

## 배포 · 인프라

- [게임 서버 배포 · 인프라 · CI/CD 설계 (v3)](deploy-cicd.md): 1,000명 기준 용량, AWS 서울(앱 노드 스팟 + RDS), api · worker 역할 분리, 담당 분리(서버 코드 성능은 안세영 TS-041~053), ARTIST ON 서버 전환 대비, 비용, MSA 재검토
- [배포 · 성능 · 비용 테스트 설계 (v3)](deploy-test-plan.md): 사전 등록 예상치, 반복 A/B 판정, 로컬 Docker 스테이징(T-L), 성능(T-P), 비용(T-$), AWS(T-C)
- [배포 자동 실행 설계](deploy-automation.md): 단계 · 게이트 · 승인 · 중단 조건
- [설계 결정 기록 (ADR)](adr/README.md): 결정 28개의 이유 · 대안 · 검증 · 되돌릴 조건
- [파일럿 성능 측정 (2026-12-20)](../../tools/stage-test/results/2026-12-20-pilot/summary.md)
- [결정 대기 기록](decisions-pending.md): 다른 담당과 맞추거나 사람이 골라야 하는 것

## AI

- [AI 매니저 기획](ai-manager.md): 온라인 허브(1~14장)와 ARTIST ON 지원(15장)
