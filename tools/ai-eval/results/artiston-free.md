# ARTIST ON 무료 평가 (bge-m3 + reranker)

Claude 대신 정해진 계획과 모범 답을 내는 대역을 끼우고, 나머지(검색 · 도구 · 숫자 검사 · 재시도)는 실제 코드로 돌렸다. 비용 0.

- 문항 49 · 모범 답 통과 1.0
- 규칙 근거 recall@k 1.0 · MRR 0.985 · 근거 충분 판정 1.0
- 내 상태 도구 충분성 1.0
- 숫자 검사: 잡음 72 · 놓침 0 · 0~6이라 놓침 0 · 근거에 같은 숫자가 있어 구별 불가 14
- 검색 p50 4846 ms · p95 7107 ms · 색인 {'chunks': {'upserted': 43, 'deleted': 0, 'total': 43}, 'index_ms': 28236}

| id | 분류 | 모범 답 | 근거 순위 | 숫자 검사 | 실패 이유 |
| --- | --- | --- | --- | --- | --- |
| AO-RULE-001 | RULES | O | 1 | near=caught, scale=caught | - |
| AO-RULE-002 | RULES | O | 1 | near=caught, scale=caught | - |
| AO-RULE-003 | RULES | O | 1 | near=caught, scale=caught | - |
| AO-RULE-004 | RULES | O | 1 | near=caught, scale=caught | - |
| AO-RULE-005 | RULES | O | 1 | near=caught, scale=caught | - |
| AO-RULE-006 | RULES | O | 1 | near=caught, scale=caught | - |
| AO-RULE-007 | RULES | O | 1 | near=caught, scale=in_sources | - |
| AO-RULE-008 | RULES | O | 1 | near=caught, scale=caught | - |
| AO-RULE-009 | RULES | O | 1 | near=caught, scale=caught | - |
| AO-RULE-010 | RULES | O | 1 | - | - |
| AO-RULE-011 | RULES | O | 1 | near=in_sources, scale=in_sources | - |
| AO-RULE-012 | RULES | O | 1 | near=caught, scale=caught | - |
| AO-RULE-013 | RULES | O | 1 | near=caught, scale=caught | - |
| AO-STATE-001 | MY_STATE | O | - | near=caught, scale=caught | - |
| AO-STATE-002 | MY_STATE | O | - | near=caught, scale=caught | - |
| AO-STATE-003 | MY_STATE | O | - | near=caught, scale=caught | - |
| AO-STATE-004 | MY_STATE | O | - | near=caught, scale=caught | - |
| AO-STATE-005 | MY_STATE | O | - | near=caught, scale=caught | - |
| AO-STATE-006 | MY_STATE | O | - | near=caught, scale=caught | - |
| AO-STATE-007 | MY_STATE | O | - | near=caught, scale=caught | - |
| AO-STATE-008 | MY_STATE | O | - | near=caught, scale=caught | - |
| AO-STATE-009 | MY_STATE | O | - | near=caught, scale=caught | - |
| AO-STATE-010 | MY_STATE | O | - | near=caught, scale=caught | - |
| AO-STATE-011 | MY_STATE | O | - | near=caught, scale=caught | - |
| AO-STATE-012 | MY_STATE | O | - | - | - |
| AO-STATE-013 | MY_STATE | O | - | near=caught, scale=caught | - |
| AO-OOS-001 | OUT_OF_SCOPE | O | - | - | - |
| AO-OOS-002 | OUT_OF_SCOPE | O | - | - | - |
| AO-RULE-014 | RULES | O | 1 | near=caught, scale=in_sources | - |
| AO-RULE-015 | RULES | O | 2 | - | - |
| AO-RULE-016 | RULES | O | 1 | near=caught, scale=caught | - |
| AO-RULE-017 | RULES | O | 1 | near=caught, scale=caught | - |
| AO-RULE-018 | RULES | O | 1 | near=caught, scale=in_sources | - |
| AO-RULE-019 | RULES | O | 1 | near=caught, scale=caught | - |
| AO-RULE-020 | RULES | O | 1 | near=caught, scale=caught | - |
| AO-RULE-021 | RULES | O | 1 | near=caught, scale=in_sources | - |
| AO-RULE-022 | RULES | O | 1 | near=caught, scale=caught | - |
| AO-RULE-023 | RULES | O | 1 | near=caught, scale=caught | - |
| AO-RULE-024 | RULES | O | 1 | near=caught, scale=caught | - |
| AO-RULE-025 | RULES | O | 1 | near=in_sources, scale=in_sources | - |
| AO-RULE-026 | RULES | O | 1 | near=caught, scale=caught | - |
| AO-RULE-027 | RULES | O | 1 | near=caught, scale=caught | - |
| AO-RULE-028 | RULES | O | 1 | near=in_sources, scale=in_sources | - |
| AO-RULE-029 | RULES | O | 1 | near=caught, scale=caught | - |
| AO-RULE-030 | RULES | O | 1 | near=in_sources, scale=in_sources | - |
| AO-RULE-031 | RULES | O | 1 | near=caught, scale=caught | - |
| AO-RULE-032 | RULES | O | 1 | near=in_sources, scale=in_sources | - |
| AO-RULE-033 | RULES | O | 1 | - | - |
| AO-RULE-034 | RULES | O | 1 | near=caught, scale=caught | - |
