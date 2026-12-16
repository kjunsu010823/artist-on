# 가상 플레이어

운영 콘솔을 시험할 자료와 트래픽을 만든다. 실제 행을 쓰므로 **시험용 서버에서만** 실행한다. Node 22 이상이 필요하고 설치할 패키지는 없다.

개인 플레이 자료가 있는 DB와 섞이지 않게 프로젝트 이름과 포트를 나눠 띄운다. `src/server`에서:

```powershell
$env:MUSIC_TYCOON_API_PORT = "18090"; $env:MUSIC_TYCOON_DB_PORT = "13390"; $env:MUSIC_TYCOON_ADMIN_PORT = "18091"
docker compose -p opstest --profile console up -d --build --wait    # 콘솔 http://127.0.0.1:18091
```

저장소 맨 위에서:

```powershell
node tools/player-sim/history.mjs --container opstest-db-1 --trouble
node tools/player-sim/play.mjs --api http://127.0.0.1:18090 --players 60 --minutes 30
```

끝나면 `src/server`에서 `docker compose -p opstest --profile console down -v`로 자료까지 지운다.

## history.mjs: 지난 한 달

가입, 발매, 일감, 경매와 재화 기록을 DB에 바로 넣는다. 재화는 모두 원장을 거치므로 잔액과 원장이 맞는다.

| 옵션 | 기본값 | 뜻 |
| --- | --- | --- |
| `--container` | 필수 | 이 컴퓨터의 MySQL 컨테이너 이름 |
| `--days` · `--users` | 30 · 420 | 기간과 유저 수 |
| `--seed` | 7 | 같은 값이면 같은 난수를 쓴다 |
| `--trouble` | 꺼짐 | 수상한 계정 몇 개와 잔액이 틀린 기획사 하나를 넣어 감지 규칙과 경보를 시험한다 |

기획사가 이미 50곳을 넘는 DB에서는 실행을 거절한다.

## play.mjs: 지금 들어오는 요청

가상 유저가 게임 API를 앱처럼 부른다. 가입, 영입, 제작, 발매, 훈련, 일감, 시설, 입찰을 한다.

| 옵션 | 기본값 | 뜻 |
| --- | --- | --- |
| `--api` | `http://127.0.0.1:18080` | 게임 서버 주소 |
| `--players` · `--minutes` | 40 · 10 | 유저 수와 시간 |
| `--pace` | 1 | 2면 두 배 빠르게 행동한다 |
| `--flood` | 꺼짐 | 요청을 쏟아 내는 유저 한 명을 더해 과도한 요청 감지를 시험한다 |
| `--allow-remote` | 꺼짐 | 다른 컴퓨터의 시험 서버를 부를 때만 쓴다. 없으면 이 컴퓨터가 아닌 주소는 거절한다 |
