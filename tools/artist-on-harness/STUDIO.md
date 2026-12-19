# ARTIST ON Studio 검증

## 연습실과 사옥

`Review.ps1 -Studio -Motion`은 기존 검토 도구의 장면 목록을 연습실용 10개로 바꾼다. Unity 에디터의 Android 대상에서 세 비율로 PNG 30장, 가로 화면으로 6초씩 MP4 10개를 쓴다. 화면 캡처 시각을 재현할 수 있도록 오디오는 게임의 해당 음원 구간을 뒤에서 합친다. 영상의 음향 동기와 실제 스피커 지연은 구분한다.

```powershell
./tools/artist-on-harness/Review.ps1 -Studio -Motion -OutputRoot $captureRoot
python -B ./tools/artist-on-harness/verify_studio.py $previousRun $currentRun
./tools/artist-on-harness/Review.ps1 -Motion -OutputRoot $fullRoot
python -B ./tools/artist-on-harness/verify_motion.py $previousFullRun $currentFullRun
```

| 장면 | 확인할 내용 |
| --- | --- |
| Loft | 원목 바닥과 조명, 석양 창, 비어 있을 때의 악기 |
| Piano · Unison | 피아노 1인 및 건반 4대 동시 연습, 손끝과 건반 접촉 |
| Arrival | 10·30·44·58프레임의 입장, 착석, 퇴장, 예약 반납 |
| Ensemble · Sessions | 기본 편성과 대체 편성의 여섯 파트 |
| Finish | 1·2·3레벨을 차례로 적용하고 악기 메시와 거울·흡음재 변화를 검사 |
| Interiors | 기획실·작업실·녹음실·휴게실의 세 단계 가구와 각 방의 최종 연출 |
| Founders | 새 게임 15장면을 4프레임 간격으로 진행한다. 별도 시뮬레이션 검사에서 저장 복원과 건너뛰기를 확인한다. |
| Rise | 시작 정지는 B등급, 재생 시 첫 전환부터 C→B→A→S. 옥상과 빈방, 엘리베이터 위치를 확인한다. |

손 오차는 월드 좌표에서 측정한다. 연주는 음원 진행 시점과 파트별 박자 규칙에 맞춘다. 입퇴장은 연습실 내 지정 경로를 따른다. 스크린샷 차이는 의도한 외형 변경도 포함하므로 시각적 차이와 상태 검사 결과를 구분한다.

## Android

Unity `MusicTycoon.ArtistOn.Editor.ArtistOnBuild.Run`을 단독 옵션 `-artistStudio`와 함께 실행하면 `Builds/ArtistOn-Studio.apk`가 생성된다. 별도 패키지 `com.musictycoon.game.artistonstudio`로 실행하며 일반 실행에서는 이 앱 자체의 저장소를 쓴다. 기기가 사용 가능한 상태일 때 설치하고 검증한다.

```powershell
python -B ./tools/artist-on-harness/studio_phone.py --adb $adb --serial $serial --out $newRun --images
ffmpeg -f mjpeg -framerate 8 -i "$newRun/levels.mjpg" -pix_fmt yuv420p -c:v libx264 -crf 16 "$newRun/levels.mp4"
```

이 경로는 앱의 테스트 세션에서 버튼 콜백을 실행한다. 일반 게임 저장을 건너뛰며, 기기 설정과 시스템 음량을 변경하지 않는다. 기기 입력, 포커스 이탈, 화면 크기 변경 시 검사를 중단한다. 테스트 중에도 사용자의 기기 조작이 우선이다. `--collect`는 새 실행 없이 기존 결과만 다시 수집한다.

성능 기록은 4인 합주를 약 7초간 재생한 구간이다. 앱을 음소거한 상태에서 재생 샘플의 진행과 렌더 횟수를 확인한다. `--images`는 게임 프레임 버퍼에서 PNG 5장과 측정 후 레벨별 영상용 JPEG 48장을 수집한다. 등급·레벨 전환은 검증용 상태 변경이며 경제 조건을 통한 실제 구매는 별도 검사 대상이다. 장시간 발열·배터리 측정은 [별도 절차](android/soak/README.md)를 따른다.

## 녹음실, 작업실, 휴게실의 오브젝트 상호작용

```powershell
./tools/artist-on-harness/Review.ps1 -Rooms -Motion -OutputRoot $captureRoot
python -B ./tools/artist-on-harness/verify_studio.py $previousRun $currentRun
```

`-Rooms`는 화면 30장과 가로 영상 10개를 만든다. 1460×720, 720×1490, 720×900에서 입력 UI 상태를 대조한다. 영상은 10fps로 6초간 렌더링하며 동일한 음원 구간을 합성한다. 실제 마이크, MIDI 장치 입력, 믹서 게인이나 재생 목록은 변경하지 않는다.

| 장면 | 확인할 내용 |
| --- | --- |
| Booth · Mix | 가수가 스탠드를 잡고, 두 번째 멤버가 왼손으로 페이더를 조절하고 오른손으로 게인을 돌린다. |
| Midi | 6개 키의 실제 회전, 손끝과 키 윗면의 접촉, 모니터 표시 변화를 확인한다. |
| Sofa · Vinyl | 소파 두 자리의 쿠션과 머그잔을 분리하고, 세 번째 멤버가 버튼과 톤암을 조작한다. |
| Takes · Arrange · Break | 네 멤버의 동시 사용, 재배정, 레벨 전환을 확인한다. |
| Transfer | 녹음실 인원과 레벨을 전환한다. 촬영이 끝나면 네 멤버의 역할을 바꿔 가며 검사한다. |
| Rotation | 한 명이 쉬는 상황에서 소파에서 일어나 LP를 재생한다. 영상에서는 휴식 동작을 5.5초 앞당기고 별도 177개 자세 검사에서 소파 복귀까지 확인한다. |

오브젝트와 사용 위치는 방이 소유한다. 바닥 기준점을 옮길 때는 `RoomStation`과 가구 양쪽을 확인한다. `FIXTURE PASS`는 실제 손끝 정점 또는 주먹 중심과 월드 좌표로 변환한 접촉점의 오차가 0.0002 이내라는 뜻이다. 수치 검사와 별도로 눈, 소매, 손목이 가려지는 구간과 기기 비율별 프레임 잘림을 관찰한다.

## 비 오는 밤 연습실

연습실 관리 화면과 집중 모드에서 기본 파트를 연습하는 멤버를 독립적인 셀로 표시한다. 배정 인원은 0~4명이다. 지정된 악기와 다른 세션이나 중복 연습, 사옥 전체, 공연은 기존 무대를 사용한다. 대체 악기에서 퇴장 중인 멤버가 있다면 퇴장이 끝난 뒤 전환한다. 연습실 집중 화면은 비 오는 밤과 고정 구도를 사용한다. 창문과 머그잔은 실시간으로 움직인다.

- 게임의 연습 배정을 사용하면 정해진 동선으로 걸어와 준비한 뒤 연주한다. 연습 중지 시 배정을 해제하고 걸어 나간다. 빠르게 재배정하면 진행 중인 이동을 거꾸로 잇는다.
- 건반과 드럼은 2레벨에 장식이 생긴다. 3레벨에 금색 음반과 전구, 앰프와 페달이 더해진다.
- 화면의 눈, 입, 손은 재생 위치·강도·멤버 신호를 읽어 원화를 교체한다. 기존 GEAR PASS는 사옥에서 사용하는 3D 장비를 검사한다. 새 원화의 손 접촉을 수치로 검증하는 검사는 아니다.

`Review.ps1 -Studio -Motion`은 10개 비교 영상과 별개로 조작부를 숨긴 `BandArrival.mp4`를 20fps, 6초로 만든다. 실제 배정을 시차를 두고 바꾸는 에디터 시험이다. `unity.log`에서 `RAIN PASS`, `WALK PASS`, `RAIN DEPARTURE PASS`, `RAIN MUSIC PASS`를 확인한다. 시각 차이 검사는 아래 명령으로 실행한다. Python과 NumPy, ffmpeg, ffprobe가 필요하다.

```powershell
python -B tools/artist-on-harness/verify_rain.py <이동까지만-구현한-촬영-폴더> <연주까지-구현한-촬영-폴더>
```

위 스크립트는 Ensemble.mp4 60프레임에서 인접한 두 화면의 명도 차이가 28 이상인 픽셀이 18개 이상이면 해당 영역의 변화로 센다. 10개 동작 영역과 4개 고정 영역을 비교한다. 카메라나 배치를 바꾸면 검사 좌표도 갱신해야 한다. 영상의 게임 음악은 같은 곡 구간을 사후 결합한다. 실제 기기 음향 지연과 프레임 속도는 이 검사로 판단할 수 없다.
