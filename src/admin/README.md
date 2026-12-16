# admin

운영 콘솔 (FR-015) 🟦 김준수

게임과 따로 띄우는 운영자 웹이다. 서버의 `/admin/api/**`만 부른다. 만든 이유와 구조는 [운영 콘솔 설계](../../docs/07-tech/ops-console.md), 요청 형식은 [운영자 API](../../docs/06-api/admin-api.md)에 있다.

## 바로 띄우기

Docker만 있으면 된다. `src/server`에서 실행한다.

```powershell
docker compose --profile console up -d --build --wait   # http://127.0.0.1:8081
```

로컬 첫 운영자는 `admin` / `local-admin-1234`다. 자료가 없으면 화면이 비어 있다. [가상 플레이어 도구](../../tools/player-sim/README.md)로 시험 자료를 채울 수 있다.

## 개발

```powershell
npm install
$env:MUSIC_TYCOON_API = "http://127.0.0.1:8080"   # 서버 주소 (기본값과 같으면 생략)
npm run dev                                      # http://localhost:5173
npm test                                         # 시뮬레이터와 값 검사 테스트
npm run build                                    # 타입 검사 후 dist/
```

- 개발 중에는 Vite가, 배포하면 nginx가 `/admin/api`를 서버로 넘긴다
- 실시간 경로 `/admin/api/ops/live`는 프록시가 버퍼링하면 안 된다 (`nginx.conf.template`)
- 토큰은 브라우저 탭을 닫으면 사라진다 (sessionStorage)

## 화면

| 묶음 | 화면 | 바꿀 수 있는 권한 |
| --- | --- | --- |
| 관제 | 컨트롤 룸(`/`), 벽 화면(`/wall`), 트래픽, 서버 성능, 앱 상태, 서버 오류, 경보 · 인시던트 | 운영 |
| 유저 | 화면 흐름, 세션과 다시 보기(`/sessions/:id`), 성장 · 잔존 | 보기만 |
| 게임 | 경제, 경매, 곡 · 콘텐츠 | 보기만 |
| 운영 | 유저 검색(SCR-101) · 상세(SCR-102), 제재 센터, 우편 · 공지, 밸런스 패치, 점검 · 기능 스위치 | 운영 |
| 관리 | 아이템, 감사 로그 / 운영자 계정 | 운영 / 관리자 |

이전의 통계 화면(SCR-103)은 경제 · 성장 · 경매 화면으로 나뉘었다. 조회 권한은 모든 화면을 볼 수 있지만 바꾸는 버튼이 보이지 않는다. `Ctrl K`로 화면과 유저를 바로 찾는다.

## 폴더

| 폴더 | 내용 |
| --- | --- |
| `src/pages` | 화면 하나에 파일 하나 |
| `src/ui` | 공용 부품(`kit.tsx`), 차트(`charts.tsx`), 계기판 · 기준선 · 시간 막대(`gauges.tsx`), 유저가 있는 사옥 그림(`Building.tsx`) |
| `src/lib` | API 호출, 실시간 연결, 형식, 밸런스 값 검사, 세션 다시 보기 계산(`replay.ts`), 눈에 띄는 점 찾기(`insights.ts`) |
| `src/sim` | 밸런스 시뮬레이터. 게임 규칙(`engine.ts`), 가상 플레이어(`player.ts`), 비교(`forecast.ts`), Web Worker |

차트를 더할 때는 `charts.tsx`의 함수(`timeLines`, `bars`, `heat`, `scatter`, `flow`, `areas`)로 만들고 `Figure`에 `table`과 함께 넘긴다. 색은 거기서 정한 순서를 그대로 쓴다.

게임 규칙이 바뀌면 `src/sim/engine.ts`도 함께 고친다. `sim.test.ts`가 [경제 설계](../../docs/02-game-design/economy.md)의 두 플레이 장부와 같은지 확인한다.
