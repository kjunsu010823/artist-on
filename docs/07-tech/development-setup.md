# 개발 환경 설치 및 실행

2026-11-30 · Windows 10 Home (빌드 19045)에서 확인. [Notion 개발 환경 기준안](https://app.notion.com/p/5555a8be18fd82e9a269011d8364a05b)을 따릅니다.

## 폴더 구성

| 경로 | 용도 |
| --- | --- |
| `game/` | Unity 프로젝트. 씬·에셋·C# 코드·패키지와 Android/Windows 설정을 관리합니다. |
| `server/` | Java 21·Spring Boot API. Gradle Wrapper, Spring Data JPA, Flyway, PostgreSQL 드라이버, Actuator, OpenAPI를 포함합니다. |
| `compose.yaml` | 저장소 루트에서 Spring Boot API와 PostgreSQL을 실행하는 개발 설정입니다. |
| `tools/` | Unity 설치 재개 스크립트와 이 PC의 Unity Hub·게임 프로젝트 바로가기입니다. PC별 절대 경로를 쓰는 바로가기는 Git에서 제외합니다. |
| `docs/` | 요구사항·화면·설계 문서입니다. |

Unity와 서버는 실행 도구와 빌드 산출물이 달라 폴더를 나눕니다. 두 폴더는 같은 Git 저장소에 두고 REST/JSON으로 연결합니다. 이 PC의 소스는 `D:\Seyeong\DEV\ssafy_1th_final\final_project`에 있고, Windows 도구와 이 프로젝트의 PostgreSQL 데이터는 C 드라이브에 둡니다.

## 설치 전 확인 및 설정

| 도구 | 설치 전 | 버전 또는 경로 |
| --- | --- | --- |
| JDK | 설치됨 | Azul Zulu Java/Javac 21.0.3 · `C:\Program Files\Zulu\zulu-21` |
| Git / Git LFS | 설치됨 | Git 2.33.0.windows.2 · Git LFS 2.13.3 · `C:\Program Files\Git` |
| Docker Desktop / Compose | 설치·실행 중 | Linux Engine 29.2.1 · Compose v5.1.0 · `C:\Program Files\Docker\Docker` |
| ADB / VS Code / FFmpeg | 설치됨 | 기존 ADB 1.0.32는 `C:\adb\adb.exe` · VS Code와 FFmpeg도 C 드라이브에 설치됨 |
| Unity Hub / CLI | 없었음 | Hub 4.0.2 · CLI 1.1.0 · C 드라이브의 Windows 앱으로 설치 |
| Unity Editor | 없었음 | Unity 6.3 LTS 6000.3.29f1 · `%LOCALAPPDATA%\Unity\Editors`로 설치 시작. Android Build Support와 SDK·NDK·OpenJDK도 선택함 |
| Gradle | 전역 실행 파일 없음 | 서버의 Gradle Wrapper 9.9.2를 사용. 배포 파일은 사용자 프로필의 `.gradle`에 내려받음 |
| PostgreSQL | Windows 실행 파일 없음 | Compose의 PostgreSQL 17.12, `127.0.0.1:15432`. 데이터는 `%LOCALAPPDATA%\MusicTycoon\postgres17`에 저장 |

이 PC의 기존 Docker 이미지·빌드 캐시는 `D:\DockerDesktopWSL`에 있습니다. 프로젝트의 `compose.override.yaml`에 C 드라이브 DB 저장 경로를 지정했습니다. 개인 설정 파일이라 Git에는 포함하지 않으며, 다른 PC는 기본 설정으로 Docker 볼륨을 사용합니다.

## 실행 방법

저장소 루트에서 Docker Desktop을 실행한 상태로 다음을 실행합니다.

```powershell
docker compose up -d --build
docker compose logs -f api
```

로그에 `Started ServerApplication`이 표시되면 `Ctrl+C`로 로그 보기를 종료하고 응답을 확인합니다.

```powershell
Invoke-RestMethod http://localhost:8080/actuator/health
Invoke-RestMethod http://localhost:8080/api/v1/system/time
```

API 문서는 `http://localhost:8080/swagger-ui/index.html`에서 확인합니다. API와 DB의 기본 개발 포트는 이 PC의 루프백에만 연결됩니다. 서버를 IDE에서 직접 실행할 때는 `docker compose up -d --wait db`로 DB를 준비하고 `server`에서 `.\gradlew.bat bootRun`을 실행합니다. API 컨테이너에 8080 포트가 연결돼 있으면 먼저 루트에서 `docker compose stop api`를 실행합니다.

```powershell
docker compose up -d --wait db
Push-Location server
.\gradlew.bat test bootJar
Pop-Location
```

Unity는 `tools\Unity Game.lnk`로 열거나 Unity Hub에서 `game` 폴더를 프로젝트로 추가합니다. 프로젝트는 Unity Universal 3D 템플릿을 바탕으로 하고 Android 패키지명은 `com.musictycoon.game`, Android 스크립팅 백엔드는 IL2CPP·ARM64로 설정했습니다. 실기기 확인 때는 Unity에 설치된 Android SDK의 `adb`를 사용하고, USB로 연결한 기기에서 로컬 API에 접속하려면 `adb reverse tcp:8080 tcp:8080`을 사용합니다.

Windows 승인 창을 놓쳐 Unity 설치가 종료되면 저장소 루트에서 `.\tools\Install-Unity.ps1`로 내려받은 파일을 재사용해 재개할 수 있습니다. 설치 프로그램의 관리자 권한 요청은 PC에서 승인해야 합니다.

## 검증 기록

- Spring Boot 4.2.0의 `gradlew.bat test bootJar`가 Java 21에서 통과했습니다.
- PostgreSQL 17.12에 접속했고, DB 컨테이너가 C 드라이브의 프로젝트 데이터 디렉터리를 사용함을 확인했습니다.
- Spring Boot JAR를 실행해 DB 연결, Actuator 상태 `UP`, UTC 서버 시각, OpenAPI JSON, Swagger UI 응답을 확인했습니다.
- Docker Compose로 API와 DB를 함께 시작하고, 기본 포트 8080에서 상태·서버 시각·OpenAPI 응답을 다시 확인했습니다.
- Unity CLI로 `game` 프로젝트를 Hub에 등록하고, 버전 잠금과 프로젝트 구조를 확인했습니다.
- Unity Personal이 활성화됐습니다. 첫 Unity 설치 시도가 Windows 관리자 권한 승인 단계에서 취소되었거나 시간 초과됐습니다. 에디터 실행 및 Android 빌드 검증은 설치 후 진행합니다.

공식 문서 · [Unity Android 환경](https://docs.unity3d.com/kr/current/Manual/android-install-dependencies.html) · [Spring Boot 시스템 요구사항](https://docs.spring.io/spring-boot/system-requirements.html) · [Docker Compose](https://docs.docker.com/compose/)
