# GitLab 작업 기록

## 2026-11-30 사용자 워크플로우 및 개발 환경

- [이슈 #1](https://lab.ssafy.com/kjunsu010823/final_project/-/work_items/1)에 사용자 흐름, WBS와 개발 환경 구성 범위를 기록했다.
- `feat/1-workflow-and-environment` 브랜치에서 변경 사항을 커밋하고 원격 저장소에 푸시한다.
- 머지 요청에서 이슈를 연결하고 변경 내용과 검증 결과를 기록한다. 머지 요청과 이슈의 활동 기록에서 최종 머지 상태를 확인한다.
- 검증은 서버 `gradlew.bat test`와 `docker compose config --quiet`를 실행했다. Unity 에디터 설치 및 프로젝트 실행은 추가 확인이 필요하다.
- Unity 기본 템플릿의 직렬화 파일에 후행 공백이 있어 전체 `git diff --check`에서 경고가 발생한다.

## 2026-12-14 통합 브랜치 검증 (MR !8)

확인한 커밋은 `feat/seyoung-6-hub-integration`의 `152f20f`다. MR !8의 대상은 `feat/junsu-server-foundation`(`6c243ce`)이고 충돌이 없다. `master`까지도 충돌 없이 합쳐진다. 이 기록을 남길 때 MR !8은 아직 병합하지 않았다.

| 확인한 것 | 방법 | 결과 |
| --- | --- | --- |
| 서버 테스트 | `src/server`에서 `gradlew.bat test` | 133건 통과, 실패 0, 건너뜀 0 |
| 새 DB | 빈 MySQL 8.4에서 서버 시작 | 마이그레이션 13개 적용 |
| 쓰던 DB | `20261213.1400`까지 적용된 개발 DB 복사본에서 서버 시작 | 새 마이그레이션 7개 적용, 테이블 33개, 기존 기획사 4개 유지 |
| 임시 구현 해제 | `ServerContractsTest` | 인터페이스 9개 모두 빈이 하나이고 담당 패키지의 구현이다. `InterimContracts`는 쓰이지 않는다 |
| 운영자 웹 | `src/admin`에서 `npm ci`, `npm run build` | 성공 |
| Unity 컴파일 | `tools/unity-check/compile.sh`와 에디터 | 개발 · 일반 빌드 모두 오류 0 |
| 서버 연동 | `ApiSmoke` | 19개 통과 |
| 첫 영입부터 첫 발매, 재접속 | `TutorialSmoke` (Hub 씬 플레이 모드) | 35개 통과 |
| 준수 화면 3개 | Hub 씬에서 `UIRouter`로 Production · Settings · Showcase를 열고 닫기 | 세 화면 모두 열리고 허브로 돌아온다 |
| 로컬 HTTP 제한 | 개발 APK와 일반 APK의 문자열 비교 | `http://127.0.0.1` 주소가 개발 APK에만 있다. 일반 APK에는 없다 |

준수 담당 코드의 변경(운영자 지급 · 회수, 제작, 복귀 요약, 로그인, 설정, 화면 공용 코드)을 읽었고 병합을 막을 문제는 찾지 못했다.

남은 확인은 실기기가 필요하다: Google 로그인과 자동 재접속, 담당 화면의 회전 · 소리, 같은 APK로 두 사람의 첫 발매.

## 이후 작업 흐름

1. 작업 목적과 완료 조건을 GitLab 이슈에 남긴다.
2. 최신 `master`에서 이슈 번호가 포함된 브랜치를 만든다.
3. 변경과 검증을 마치고 커밋과 푸시를 진행한다.
4. 머지 요청에 이슈, 변경 내용, 확인 결과와 남은 사항을 작성한다.
5. 검토 후 머지하고 머지 요청과 이슈 상태를 확인한다.
