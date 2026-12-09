# 음악타이쿤 프로젝트

작은 음원 제작사를 운영하며 아티스트를 영입·육성하고 음악을 완성하는 싱글플레이 기반 경영 시뮬레이션.

**핵심 차별점** · ✅ 인공지능(AI, Artificial Intelligence) 음원의 세션별 성장 체감 · ⏸ 유저 발매 로그 기반 역방향 트렌드(보류) · ✅ 경매·차트를 통한 공유 음악 시장

## 핵심 게임 루프

```mermaid
flowchart LR
    A["아티스트 영입"] --> B["육성·시설 투자"] --> C["장르·세션 구성"] --> D["음원 발매"] --> E["수익 획득"] --> A
    D --> F["완성 음원 해금·진엔딩"]
    D -.-> G["일일 트렌드 (보류)"] -.-> C
    D --> H["빌보드 차트"]
    I["스토브리그 경매"] --> A
```

## 범위

| 이번 범위 | 이번 범위 제외 |
| --- | --- |
| 기획사 경영, AI 음원, 완성 음원 해금·진엔딩, 서버 공급 경매, 빌보드 차트, 운영툴 | 트렌드·페스티벌(보류), 유저 아티스트 판매, 공동 음반, 임대, 외부 제작 의뢰 등 미채택 제안 |

## 기능 요구사항

상태: ✅ 확정 / 🟡 제안 / ⬜ TBD / ⏸ 보류 · 우선순위(MoSCoW: Must/Should/Could/Won't)는 **제안**이며 최종 승인 전이다.

| FR ID | 기능 | 우선순위 | 상태 | 상세 링크 |
| --- | --- | --- | --- | --- |
| FR-001 | 계정 및 진행 데이터 관리 | Must | ✅ 확정 | [상세](docs/01-requirements/functional.md#fr-001) |
| FR-002 | 기획사 경영 및 인프라 성장 | Must | ✅ 확정 | [상세](docs/01-requirements/functional.md#fr-002) |
| FR-003 | 아티스트 영입 및 보유 관리 | Must | ✅ 확정 | [상세](docs/01-requirements/functional.md#fr-003) |
| FR-004 | 아티스트 육성 및 숙련도 성장 | Must | ✅ 확정 | [상세](docs/01-requirements/functional.md#fr-004) |
| FR-005 | 장르 선택 및 세션 구성 | Must | ✅ 확정 | [상세](docs/01-requirements/functional.md#fr-005) |
| FR-006 | 음원·앨범 제작 및 발매 | Must | ✅ 확정 | [상세](docs/01-requirements/functional.md#fr-006) |
| FR-007 | 재화·아이템 관리 | Must | ✅ 확정 | [상세](docs/01-requirements/functional.md#fr-007) |
| FR-008 | AI 음원 세션별 트랙 재생 | Must | ✅ 확정 | [상세](docs/01-requirements/functional.md#fr-008) |
| FR-009 | 완성형 AI 음원 해금 및 BGM 설정 | Must | ✅ 확정 | [상세](docs/01-requirements/functional.md#fr-009) |
| FR-010 | 진엔딩 달성 | Must | ✅ 확정 | [상세](docs/01-requirements/functional.md#fr-010) |
| FR-011 | 일일 역방향 트렌드 | Must | ⏸ 보류 | [상세](docs/01-requirements/functional.md#fr-011) |
| FR-012 | 아티스트 스토브리그 경매 | Must | ✅ 확정 | [상세](docs/01-requirements/functional.md#fr-012) |
| FR-013 | 음원 빌보드 차트 | Should | ✅ 확정 | [상세](docs/01-requirements/functional.md#fr-013) |
| FR-014 | 음악 페스티벌 | Should | ⏸ 보류 | [상세](docs/01-requirements/functional.md#fr-014) |
| FR-015 | 게임 어드민 및 통계 대시보드 | Must | ✅ 확정 | [상세](docs/01-requirements/functional.md#fr-015) |

## 비기능 요구사항

[NFR-001 성능 및 동시 사용자 처리](docs/01-requirements/non-functional.md#nfr-001) · [NFR-002 데이터 정합성 및 동시성 제어](docs/01-requirements/non-functional.md#nfr-002) · [NFR-003 보안 및 접근 권한 관리](docs/01-requirements/non-functional.md#nfr-003) · [NFR-004 서비스 가용성 및 장애 복구](docs/01-requirements/non-functional.md#nfr-004) · [NFR-005 확장성 및 유지보수성](docs/01-requirements/non-functional.md#nfr-005) · [NFR-006 로깅·모니터링 및 운영 추적성](docs/01-requirements/non-functional.md#nfr-006)

모든 비기능 기준은 🟡 제안이며 정량 목표는 TBD.

## 대상 및 제약

플랫폼: Unity로 개발, Android 우선 출시 · iOS·Steam(PC) 배포 검토 중. 대상 유저·출시 국가: ⬜ TBD. 사전 생성 AI 음원 사용, 기본 싱글플레이와 공유 서버 콘텐츠 병행. [범위·제약·가정 상세](docs/01-requirements/scope-constraints.md)

## 관련 요약 문서

| 문서명 | 한 줄 설명 |
| --- | --- |
| [화면정의서](01-screen-summary.md) | 화면 구성 ([상세](docs/03-screens/screen-list.md)) |
| [디자인 컨셉](docs/03-screens/design-concept.md) | 아트 방향, 색 체계, UI 스타일, 에셋 프롬프트 |
| [ERD](02-erd-full.png) | 데이터 관계도(Entity Relationship Diagram). [전체 ERD](02-erd-full.png) · [도메인 지도](02-erd-도메인맵.png) · [DB 스키마 schema.sql](docs/05-data/schema.sql) · [상세](docs/05-data/erd.md) · [사용처](docs/05-data/erd-usage.md) |
| [사용자 워크플로우](03-user-flow-summary.md) | 사용자 흐름 |
| [WBS](04-wbs-summary.md) | 작업 분류 체계(Work Breakdown Structure) |
| [API 명세서](05-api-summary.md) | 인터페이스(Application Programming Interface) |
| [에셋 목록](docs/09-assets/asset-list.md) | 그림·음원·영상·UI 에셋 체크리스트 |
