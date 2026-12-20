# ARTIST ON · Game Studio UI 검토

이 저장소 또는 `src/game`에서 Codex를 열면 다음 세 스킬이 프로젝트 단위로 로드된다. 설치 전에 연 대화에서는 다음 턴부터 사용할 수 있다. 다른 저장소와 전역 설정은 그대로 유지한다.

| Codex에서 호출 | 검토할 내용 |
| --- | --- |
| [$unity-game-ui](skills/unity-game-ui/SKILL.md) | HUD가 가리는 영역, 주 행동, 타이포그래피, 명도 대비, 한글 표시 |
| [$unity-ui-ugui](skills/unity-ui-ugui/SKILL.md) | Canvas 배율, 앵커, C#으로 만든 버튼의 터치 영역, 스크롤과 겹침 |
| [$unity-debug](skills/unity-debug/SKILL.md) | 실행 시점, 로그, 화면 캡처와 테스트 결과가 같은 빌드에서 나왔는지 확인 |

적용 예시

> $unity-game-ui 와 $unity-ui-ugui 로 ARTIST ON의 첫 화면에서 첫 훈련까지 검토해 줘. 실제 진입점과 화면을 확인하고, 사용자가 다음 행동을 놓칠 수 있는 곳을 화면 경로와 소스 줄로 설명해 줘. $unity-debug 로 AIBridge의 실행 화면과 로그를 확인해 검증한 항목과 추정을 구분해 줘.

Unity 조작은 프로젝트의 AIBridge 연결을 이용한다. 이 폴더에는 Game Studio의 UI 검토 지침과 선택적 검사 도구가 있다. Unity 빌드에 스크립트를 추가하거나 에디터를 자동 실행하지 않는다. 문서에 등장하는 다른 선택 스킬(`unity-cli`, `unity-device-testing`, `unity-ui-toolkit` 등)은 포함하지 않았다.

## 선택 검사

PowerShell에서 저장소 루트를 기준으로 실행한다. 한국어 Windows에서 결과 병합 스크립트의 자식 프로세스까지 UTF-8을 사용하도록 현재 세션에만 `PYTHONUTF8`을 지정한다.

```powershell
$env:PYTHONUTF8 = '1'
python .agents/skills/unity-debug/scripts/merge_results.py --selftest
python .agents/skills/unity-debug/scripts/golden_diff.py --help
```

화면 비교에는 Python 3과 Pillow가 필요하다. 승인된 기준 PNG 폴더와 이번 실행의 PNG 폴더에서 같은 상대 경로와 같은 해상도의 이미지를 비교한다. 종료 코드는 0이면 허용 범위 안, 2이면 차이 감지, 3이면 비교 불가다. 숫자와 애니메이션은 같은 상태에서 비교하거나 변동 영역을 명시적으로 제외한다. `--record`는 기준 이미지를 교체하고, `--heatmap-dir`은 지정 폴더의 이전 차이 이미지를 지우므로 결과 검토 전에는 사용하지 않는다. `lanes.sh`는 별도 테스트 폴더 생성·정리 및 프로세스 종료를 수행하는 Linux/macOS용 선택 도구이며 Windows 검토에는 사용하지 않는다.

## 원본과 이용 조건

[Game Studio의 unity-dev 0.62.0](https://github.com/tipoLi5890/game-studio/tree/d1870c78f190ddfac91c2920a8ae663574d6ecf6/plugins/unity-dev/skills)에서 위 세 디렉터리를 원본 그대로 가져왔다. 고정한 커밋은 `d1870c78f190ddfac91c2920a8ae663574d6ecf6`이다. 원본의 `plugins/unity-dev/skills/<이름>`이 이 저장소의 `.agents/skills/<이름>`에 대응한다. 아래 MIT 조건은 이 세 디렉터리에 적용된다.

```text
MIT License

Copyright (c) 2026 Li, ching yu

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```
