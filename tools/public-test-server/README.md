# iPhone용 임시 HTTPS 테스트 서버

USB 포트 연결(`adb reverse`)을 쓸 수 없는 iPhone이나, 떨어져 있는 폰 여러 대가 같은 서버에 붙을 때 쓴다. 이 PC의 서버를 Cloudflare 임시 주소로 연다.

Docker Desktop을 켜고 프로젝트 루트에서 실행한다. [cloudflared](https://developers.cloudflare.com/cloudflare-one/networks/connectors/cloudflare-tunnel/downloads/)가 필요하다.

```powershell
powershell -ExecutionPolicy Bypass -File tools\public-test-server\start.ps1
```

- 화면에 나오는 `https://....trycloudflare.com`이 앱에 넣을 주소다. Ctrl+C를 누르면 닫힌다
- **다시 실행하면 주소가 바뀐다.** PC가 절전에 들어가도 끊긴다
- 주소를 아는 사람은 누구나 접속할 수 있다. 시험이 끝나면 닫는다

## 개발 DB와 다른 점

- compose 프로젝트 `musictycoon-public`, API 18081, DB 13307을 쓴다. 평소 개발 DB는 건드리지 않는다
- 처음 실행할 때 DB · 토큰 · 운영자 비밀번호를 새로 만들어 `.env`에 저장한다. Git에는 올라가지 않는다. 저장소에 적힌 로컬 기본 비밀번호는 쓰지 않는다
- Swagger UI는 끈다. 개발용 테스트 밴드는 해금을 빨리 확인하려고 켜 둔다
- `.env`를 지우면 비밀번호가 새로 만들어져 기존 DB에 접속하지 못한다. 아래 명령으로 DB까지 지우고 다시 시작한다

```powershell
docker compose -p musictycoon-public --env-file tools\public-test-server\.env -f src\server\compose.yaml --profile api down      # 서버 끄기 (데이터는 남는다)
docker compose -p musictycoon-public --env-file tools\public-test-server\.env -f src\server\compose.yaml --profile api down -v   # 데이터까지 지우기
```
