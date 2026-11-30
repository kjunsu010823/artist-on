# 화면 시안 원본 (백업)

[화면 시안 캔버스](https://claude.ai/artifact/A8aYnmT9jKwxk2LtQydu6s)에 올라간 파일을 그대로 보관한 폴더입니다. 2026-11-30 기준이며, 캔버스와 파일 내용이 같은 것을 확인했습니다.

- 시안을 **보고 눌러 보려면 캔버스 링크**를 여세요. 이 폴더의 `.dc.html` 파일은 캔버스 실행 환경(`support.js`)이 있어야 화면이 그려지므로, 브라우저에서 바로 열면 제대로 보이지 않습니다.
- 캔버스가 사라지거나 되돌려야 할 때 이 폴더의 파일로 복원합니다.
- 캔버스에서 시안을 고치면 이 폴더도 함께 갱신합니다.

## 파일 구성

| 파일 | 내용 |
| --- | --- |
| `canvas.json` | 캔버스 배치 (아트보드 위치, 줄 제목, 페이지) |
| `Main.dc.html` | SCR-002 메인 허브 |
| `SCR-0xx-*.dc.html` | 게임 화면 (번호는 [화면 목록](../screen-list.md)의 SCR ID) |
| `SCR-1xx-Admin*.dc.html` | 어드민 화면 |
| `HUD.dc.html` | 공통 HUD 컴포넌트 |
| `Icon.dc.html` | 아이콘 에셋 컴포넌트 (아이콘 48종). 3D 에셋이 나오면 이 파일만 교체 |
| `IconSheet.dc.html` | 아이콘 목록 시트 |
| `DS-01-StyleGuide.dc.html` | 디자인 컨셉 한 장 요약 (팔레트, 방 색, 글꼴, 버튼 위계). 설명은 [디자인 컨셉](../design-concept.md) |
| `SCR-027-WelcomeBack.dc.html` | 돌아온 사이 요약 모달 (UX-02 제안) |
| `FL-00-Overview.dc.html` | 화면 이동 흐름 전체 지도 (캔버스 "화면 이동 흐름" 페이지) |
| `FL-10-CoreFlows.dc.html` | 핵심 플로우 9개 (주요 버튼만 따라가는 화면 순서) |
| `FL-01~06-Flow.dc.html` | 화면별 버튼 → 이동 화면 화살표 (시작·허브, 방, 제작, 아티스트, 경매·시스템, 세로·어드민) |
| `Artboard-u4o3.dc.html` | 다른 팀원이 캔버스 Page 2에 추가한 빈 아트보드 |
