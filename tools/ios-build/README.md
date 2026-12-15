# iOS 앱 파일 만들기 (Mac 없이)

Windows에서 Xcode 프로젝트를 내보내고, 클라우드 Mac(GitHub Actions)에서 서명 없는 IPA로 빌드한 뒤, Windows의 Impactor로 iPhone에 설치한다. Mac을 빌릴 수 있으면 2번부터는 Xcode에서 프로젝트를 열어 바로 설치하는 편이 빠르다.

| 단계 | 하는 곳 | 준비물 |
| --- | --- | --- |
| 1. Xcode 프로젝트 내보내기 | Windows | Unity 6000.6.11f1의 iOS Build Support |
| 2. IPA 빌드 | 클라우드 Mac | 빌드 전용 **비공개** GitHub 저장소 |
| 3. iPhone 설치 | Windows | Impactor, 테스트용 Apple 계정, USB 케이블 |

## 1. Xcode 프로젝트 내보내기

먼저 [테스트 서버](../public-test-server/README.md)를 켜고 나온 HTTPS 주소를 `-apiServer`에 넣는다. 유니티 에디터는 닫아 둔다.

```powershell
Unity -batchmode -quit -projectPath src/game -buildTarget iOS -executeMethod MusicTycoon.Editor.IosBuild.ExportDevelopment -apiServer https://<주소>.trycloudflare.com/ -logFile ios-export.log
python tools/ios-build/pack.py
```

`src/game/Builds/ios`에 프로젝트가, `src/game/Builds/xcode-project.zip`에 압축 파일이 생긴다. 둘 다 Git에 올리지 않는다.

같은 프로젝트 폴더에서 실행하면 유니티의 빌드 대상이 iOS로 바뀐다. Android APK를 만들기 전에 **File → Build Profiles**에서 Android로 되돌린다.

## 2. 클라우드 Mac에서 빌드

소스 저장소는 올리지 않는다. 압축 파일에는 변환된 게임 코드와 에셋이 들어 있으므로 저장소는 꼭 비공개로 만든다.

1. 비공개 저장소를 만들고 [ios.yml](ios.yml)을 `.github/workflows/ios.yml`로 넣는다
2. 이름이 `xcode-project`인 릴리스를 만들고 `xcode-project.zip`을 올린다
3. **Actions → iOS unsigned IPA → Run workflow**를 누른다
4. 끝나면 실행 화면 아래 **Artifacts**에서 `MusicTycoon-unsigned`를 받는다

프로젝트를 다시 내보냈으면 릴리스의 zip을 바꾸고 3번부터 한다.

## 3. iPhone에 설치

무료 Apple 계정으로 서명해 USB로 설치한다. 2026-12-14에 Impactor 2.7.3으로 설치와 실행을 확인했다. Impactor는 Apple 공식 도구가 아니고 개발도 종료됐으므로 **테스트용 Apple 계정**을 쓴다.

1. `winget install Apple.iTunes`와 `winget install CLARATION.Impactor.GUI`로 설치한다. **Apple Mobile Device Service**가 없으면 iTunes 설치 파일을 `/extract`로 풀어 `AppleMobileDeviceSupport64.msi`를 설치한다
2. iPhone을 USB로 연결하고 **신뢰**를 누른다
3. Impactor를 실행한다. AMD 그래픽 드라이버에서 바로 꺼지면 PowerShell에서 `$env:WGPU_BACKEND = "dx12"`를 넣고 `plumeimpactor.exe`를 실행한다
4. 톱니바퀴 → **Add Account**로 로그인하고, **Import .ipa**로 앱 파일을 고른 뒤 **Install**을 누른다
5. iPhone **설정 → 일반 → VPN 및 기기 관리**에서 설치한 계정을 신뢰한다. 안 하면 '신뢰하지 않는 개발자'가 뜬다
6. **설정 → 개인정보 보호 및 보안 → 개발자 모드**를 켜고 다시 시작한다

무료 계정으로 설치한 앱은 7일 뒤 열리지 않는다. 지우지 말고 같은 계정으로 다시 설치하면 게스트 계정이 남는다.

## 서버 주소가 바뀌었을 때

다시 빌드하지 않는다. 로그인 화면의 버전 글자를 5번 눌러 **개발 도구**를 열고 새 주소를 넣는다. 예전 주소가 닫혔으면 앱을 다시 열었을 때 접속에 실패하고 로그인 화면이 남는다. 같은 PC의 서버를 다시 연 것이면 게스트도 그대로 이어진다.

## iOS에서 되는 것

게스트 로그인과 재접속만 지원한다. Google 로그인은 Android 전용이라 버튼이 나오지 않는다.
