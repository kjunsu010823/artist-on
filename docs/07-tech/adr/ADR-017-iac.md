# ADR-017 인프라 코드: Terraform + 계획 정책 검사 + 만료 태그

| 상태 | 날짜 | 관련 |
| --- | --- | --- |
| 채택 | 2026-12-20 | ADR-019, ADR-021, 설계 5.6 |

## 맥락

- 인프라는 2주만 산다. 끝나고 남는 자원(탄력적 IP, 스냅숏, ECR 이미지)이 비용으로 새기 쉽다.
- 자동 실행기가 인프라를 만들고 바꾼다. 무엇이 바뀌는지 기계가 판정할 수 있어야 한다.

## 결정

- Terraform으로 만든다. 모듈은 network · compute · database · registry · ci · observability · guardrails · ai_node다.
- 상태는 S3 백엔드에 두고 `use_lockfile=true`로 잠근다(DynamoDB 불필요).
- **계획 정책 검사** (`infra/terraform/policy/check.py`가 `terraform show -json` 결과를 읽는다):
  - 금지 자원: `aws_nat_gateway`, `aws_lb`, `aws_eks_cluster`, `aws_ec2_client_vpn_endpoint`, 인터페이스형 `aws_vpc_endpoint`
  - 허용 목록: EC2 인스턴스 유형(t4g.small · t4g.medium · m6g.medium · m7g.medium · c7g.large, AI 노드는 m7g.large · t4g.large), RDS 클래스(db.t4g.micro · db.t4g.small)
  - 금지 설정: `publicly_accessible = true`, `0.0.0.0/0`에서 22번 포트
  - **시간당 비용 변화 계산**: 계획의 생성 · 변경 자원을 가격표(ADR-019)에 대 보고, 시간당 비용이 10% 넘게 늘면 "사람 승인 필요"로 끝낸다(종료 코드 3)
- 모든 자원에 공통 태그를 붙인다: `Project=musictycoon`, `Env=test`, `Owner=junsu`, `Expires=<종료일>`, `ManagedBy=terraform`.

## 대안

| 대안 | 버린 이유 |
| --- | --- |
| CloudFormation / CDK | 계획 결과를 JSON으로 꺼내 정책을 검사하는 흐름이 Terraform에서 가장 단순하다. CDK는 Node 도구 체인이 하나 더 는다 |
| 콘솔 클릭 | 재현이 안 되고, 정리할 때 빠뜨린다 |
| OPA · Conftest | 규칙 몇 개라서 Python 스크립트로 충분하다. 도구가 하나 덜 는다 |

## 결과

- 얻는 것: `destroy` 한 번으로 정리된다. 자동 실행기가 금지 자원과 비용 증가를 스스로 멈춘다.
- 치르는 것: 상태 파일에 생성된 비밀번호가 들어간다(ADR-016의 버킷 보호로 대응).

## 검증

T-C1-1(정책 검사가 NAT를 넣은 시험 계획을 거부), T-C5-1(종료 후 태그로 검색해 남은 자원 0).

## 되돌릴 조건

없음.
