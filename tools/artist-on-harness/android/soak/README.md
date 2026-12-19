# ARTIST ON · Android 합주 장시간 대기 검증

테스트 앱 `com.musictycoon.game.artistonmoments`의 안드로이드 빌드에서만 시행한다. 실험용 옵션은 `--es stage after --ez soak true`다. 두 옵션이 함께 전달될 때에만 화면 녹화용 실험 경로에서 분기한다. 이때 하네스는 합주를 실제 시간으로 1,800초 실행하고 프레임과 열 상태만 수집한다. 다른 앱 내용, 전체 기기 로그, 화면과 오디오 파일은 수집하지 않는다.

## 실험 구성

고정 모드는 30fps다. 자동 모드는 1분 후 20fps, 3분 후 15fps를 목표로 삼는다. 3분 후에는 사옥 렌더 텍스처의 가로와 세로를 각각 원래의 5/6로 변경한다. 캔버스의 글자와 입력 좌표는 유지한다. 테스트 인자 없이 실행하면 입력 즉시 일반 상태로 복귀한다.

| 경과 시간 | 정책 | 재생 |
| --- | --- | --- |
| 0~450초 | A · 30fps 고정 | 기본 곡 60초 위치에서 시작 |
| 450~900초 | B · 자동 | 같은 위치로 되감기 |
| 900~1,350초 | B · 자동 | 같은 위치로 되감기 |
| 1,350~1,800초 | A · 30fps 고정 | 같은 위치로 되감기 |

두 자동 구간에서 방치 시간은 각각 0초부터 다시 센다. 실험 조건은 4인 합주와 연습실 고정이며, 인게임 경제와 체력 변화를 일시 정지한다. 합주·카메라·곡 구간 연출은 전체 실험에서 유지하며 발열과 기기 화면 갱신 조건은 강제로 바꾸지 않는다. 소리는 테스트 앱 내부에서만 끈다. 대기 시간 중에는 앱의 자동 잠금 방지 옵션을 사용한 뒤 종료와 함께 해제한다.

실험 중 포커스 상실, 앱 일시정지, 터치나 키 입력, 해상도·합주 상태 변경, 재생 중단 시 해당 실행을 종료한다. [Android의 심각한 열 제한 상태](https://developer.android.com/reference/android/os/PowerManager#THERMAL_STATUS_SEVERE) 이상이거나 배터리 온도가 42°C에 도달하면 중단한다. 42°C는 이번 검토에서 선택한 보수적 중단선이다. 고유 기기의 허용 범위로 해석하지 않는다.

## 실행

Python 3 표준 라이브러리와 기기에 연결된 Android SDK의 adb를 사용한다. `$serial`은 지정된 USB 연결 기기의 일련번호이고 `$out`은 각 실험마다 새 결과 폴더다. APK를 설치한 뒤 아래와 같이 실행한다.

```powershell
$opts = @('--adb', $adb, '--serial', $serial, '--out', $out)
& $py .\soak.py start @opts
& $py .\soak.py status @opts
& $py .\soak.py collect @opts
```

- `start`는 이 테스트 패키지만 새로 시작한다. 약 6초간 준비 후 `state=running`을 확인하면 호출이 끝난다. 이때부터 앱 자체에서 기록을 진행한다.
- `status`는 진행 상태만 조회한다. `collect`는 상태와 측정값을 수집한 뒤 바로 분석한다. 최종 결과는 `state=completed`를 확인하고 수집한다.
- `watch`를 선택하면 45초마다 상태를 확인한 뒤 종료 시 회수한다. ADB가 연결되지 않아도 앱의 시계는 계속 진행된다. 같은 폴더와 일련번호로 `status`, `collect`를 다시 실행할 수 있다. ADB 서버 포트를 변경했다면 `--port`에 해당 숫자를 지정한다.
- `analyse --out <결과폴더>`는 이미 받은 자료로 다시 분석하며 기기 연결이 필요 없다. `python -B test_analyse.py`는 실제 실행과 분리된 합성 입력으로 정상 종료, 포커스 중단, 절전 미적용 검사를 수행한다.

## 결과와 한계

앱 내부 파일 경로는 `/sdcard/Android/data/com.musictycoon.game.artistonmoments/files/soak-<run>.csv`와 같은 이름의 `.status`다. `run`은 `request.json`에 보존한 숫자 식별자다. 앱은 시작 시점과 이후 15초 간격으로 120회, 총 121행을 기록한다.

수집한 `raw.csv`에는 프레임 간 최대 시간, 앱 루프와 사옥 렌더 횟수, 재생 위치, 목표 프레임 속도, 배터리 온도, 잔량과 충전·전원 상태, Android 열 상태가 포함된다. 배터리 원시값은 [BatteryManager](https://developer.android.com/reference/android/os/BatteryManager)와 [Android HealthInfo의 0.1°C 단위](https://android.googlesource.com/platform/hardware/interfaces/%2B/master/health/aidl/android/hardware/health/HealthInfo.aidl)를 따른다. 열 상태는 OS의 정수 단계이며 배터리 온도와 구분한다. 알 수 없는 값은 -1 또는 null로 남긴다.

`phases.csv`에서 네 구간을 대조하고 `summary.json`에서 정책별 전체·시점별 평균과 재생 위치 차이를 확인한다. 일반 FPS는 앱 루프의 속도이며 `worldFps`는 3D 사옥을 카메라로 다시 그린 빈도다. 화면 주사율이나 전력 소모량을 직접 측정한 값으로 해석할 수 없다. 앞 구간에서 누적된 열과 충전 상태가 온도에 영향을 주므로 한 번의 ABBA 측정으로 배터리 수명이나 발열 감소 효과를 단정하지 않는다.
