# ARTIST ON · Android 기기 합주 검토

`ARTIST_ON_STAGE`는 전용 테스트 빌드에만 들어간다. 이 빌드는 `com.musictycoon.game.artistonmoments` 패키지를 쓴다. 일반 앱, 이전 미리보기, 기존 무음 QA와 저장소가 분리된다. 일반 실행으로 열면 테스트를 시작하지 않는다.

## 빌드와 실행

1. Unity Android 대상의 기존 `MusicTycoon.ArtistOn.Editor.ArtistOnBuild.Run` 실행에 `-artistStage` 하나만 추가한다. `-artistQA`, `-artistDev`, `-artistReview`와 함께 지정하지 않는다. 출력은 `src/game/Builds/ArtistOn-Moments.apk`이다.
2. 테스트용 기기에 이 패키지를 설치하고 잠금이 해제된 상태에서 앱만 전면에 보이는지 확인한다. 앱의 음량, Android 음량이나 기기 자동 회전 설정을 변경하지 않는다. 개인 알림이나 다른 앱이 노출된 녹화는 공유하지 않는다.
3. 아래 PowerShell에서 `$adb`는 Android SDK platform-tools의 adb.exe, `$device`는 지정한 테스트 기기, `$folder`는 실행마다 새로 마련한 로컬 결과 폴더다. 테스트 빌드를 제외한 다른 앱 프로세스와 저장소를 조작하지 않는다.

```powershell
$package = 'com.musictycoon.game.artistonmoments'
$variant = 'before'
$component = (& $adb -s $device shell cmd package resolve-activity --brief $package | Select-Object -Last 1).Trim()
if (-not $component.StartsWith($package + '/')) { throw 'Unexpected QA component' }
& $adb -s $device shell am start -S -W -n $component --es stage $variant --ei at 60 --ei wait 6 --es orient wide --ez mix true --ez budget true
$appPid = (& $adb -s $device shell pidof -s $package).Trim()
if ($appPid -notmatch '^\d+$') { throw 'Missing test PID' }
$deadline = (Get-Date).AddSeconds(25)
do {
    Start-Sleep -Milliseconds 160
    $ready = & $adb -s $device logcat -d --pid=$appPid -s 'Unity:I' | Select-String "ON_STAGE READY variant=$variant"
} until ($ready -or (Get-Date) -gt $deadline)
if (-not $ready) { throw 'Review launch did not reach READY' }
$movie = '/sdcard/Movies/artist-stage-' + $variant + '-' + [DateTimeOffset]::UtcNow.ToUnixTimeMilliseconds() + '.mp4'
& $adb -s $device shell screenrecord --time-limit 16 --bit-rate 12000000 $movie
$lines = & $adb -s $device logcat -d --pid=$appPid -v time -s 'Unity:I'
$lines | Set-Content -LiteralPath "$folder/session.log" -Encoding utf8
$mix = $lines | Select-String "ON_STAGE MIX variant=$variant name=(stage-$variant-\d+\.wav)" | Select-Object -Last 1
if (-not $mix) { throw 'No completed game audio capture' }
$wav = $mix.Matches[0].Groups[1].Value
& $adb -s $device pull $movie "$folder/raw.mp4"
& $adb -s $device pull "/sdcard/Android/data/$package/files/$wav" "$folder/game.wav"
```

4. `$variant = 'after'`로 바꾸고 두 번째 결과 폴더로 위 작업을 반복한다. `--es orient tall`로 세로 화면을 확인할 수도 있다. `--ei at`은 0~105초, `--ei wait`는 1~20초다. 촬영 시간은 대기 시간에 10초 이상을 더해 설정한다. `--ez mix true`를 제외하면 WAV 기록은 하지 않는다.
5. `stage` 인자가 지정된 전후 비교는 에디터의 `SeedReview("FocusBand")`로 동일한 4인 밴드를 구성하고 저장하지 않는다. 대기 중에는 검은 화면을 보여 준다. 첫 사옥 프레임에 맞춰 기본 곡의 지정 샘플부터 재생한다. `--ez budget true`는 동일한 카메라와 곡 연출에서 `before`는 30fps 고정, `after`는 입력 없이 185초가 지난 상태를 재현한다. 이 인자를 생략하면 앞 버전처럼 카메라·동작·강도를 한꺼번에 비교한다. 실제 20분 또는 30분 구동은 [장시간 방치 실험](soak/README.md)을 따른다.

## 자동 촬영

USB에 지정한 테스트 기기 한 대만 연결한 경우 아래처럼 실행한다. `$folder`는 실행 전에 존재하지 않는 새 폴더다. 실행 중 다른 앱으로 전환하면 촬영을 중단한다. 내부 게임 소리만 저장하며 시스템 음량은 건드리지 않는다. 전면 앱을 확인한 뒤 시작해도 알림이 나타날 수 있으므로 비교용 영상은 공유 전에 확인한다.

```powershell
& $py .\take.py $adb $folder before --orient wide --at 60
```

새 폴더로 `after`를 반복한다. `--orient tall --at 57`은 세로 강세 구간 비교에 사용한다. 기기 로그는 해당 앱의 프로세스 ID로 필터링한다. 전용 패키지가 자동으로 종료되고 원본 영상과 WAV는 로컬에 남는다.

## 영상 제작과 검증

Python 3과 NumPy, FFmpeg가 필요하다. `$track`은 `src/game/Assets/_Project/Audio/Resources/Audio/bgm_default_theme.ogg`다.

```powershell
& $py .\analyse.py "$folder/session.log" "$folder/raw.mp4" "$folder/game.wav" $track "$folder/paired"
```

- `summary.json`과 `run.csv`에는 게임 전체의 표시 루프와 사옥 카메라 렌더 횟수, 카메라 높이 범위, 포즈가 참조한 박자와 렌더 직후 재생 위치의 최대 차이, 파형 상관계수 등이 기록된다. FPS는 최초 6.25초 안에 끝난 1초 단위 로그들의 합으로 구한다. 디스플레이 주사율은 별도로 측정하지 않는다.
- `aligned.mp4`는 검정 대기 화면을 제외한 6초 분량이며 `first.png`는 첫 장면이다. 30fps 파일에는 중복 프레임이 포함될 수 있다. 원곡 파일은 상관 분석에만 쓴다. 결합하는 오디오는 해당 실행에서 Unity 게임 내부의 AudioListener가 출력한 8초 PCM이다. 마이크, 주변 음향, 다른 앱 및 시스템 전체 음향은 수집하지 않는다.
- `MIX.offsetMs`는 최초 믹서 버퍼의 DSP 시각에서 음악 시작 직후의 DSP 시각을 뺀 값이다. 음수는 앞을 자르고 양수는 무음을 넣어 시점을 맞춘다. 별도 파형 보정을 적용하지 않아 측정된 내부 시간차가 보존된다. `listenerLagAgainstStartSampleMs`가 양수면 믹서 파형이 시작 시 샘플보다 뒤에 들린다. 이 값은 스피커와 실제 화면 사이의 물리적 지연을 측정한 것이 아니다.
- 녹화 첫 장면 검출이 실패했을 때는 직접 확인한 최초 사옥 프레임의 PTS를 `--first 초`로 명시한다. `--only-summary`는 영상 인코딩을 생략한다. 원곡과 믹스의 상관계수가 낮거나 재생이 끊긴 경우 분석이 실패하며 수치와 경고는 summary.json에 남긴다.
