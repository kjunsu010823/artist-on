# admin

운영자 웹 (FR-015) 🟦 김준수

- 게임과 따로 띄우는 웹. 서버의 `/admin/api/**`만 부른다
- 기본 구성: React + Vite (TypeScript)
- 화면: 유저 검색 (SCR-101) · 지급 · 회수 (SCR-102) · 통계 (SCR-103) · 제재
- 권한: VIEWER 조회 전용 · OPERATOR 지급 · 회수 · 제재 · ADMIN 운영자 계정 관리

## 실행

```powershell
npm install
$env:MUSIC_TYCOON_API = "http://127.0.0.1:8080"   # 서버 주소 (기본값과 같으면 생략)
npm run dev                                      # http://localhost:5173
npm run build                                    # dist/ (배포 때 서버와 같은 주소에서 /admin/api를 부르게 둔다)
```

- 개발 중에는 Vite가 `/admin/api`를 서버로 넘긴다
- 첫 운영자는 서버를 `MUSIC_TYCOON_ADMIN_BOOTSTRAP_PASSWORD`와 함께 한 번 시작해서 만든다 (`src/server/README.md`)
- 운영자 토큰은 브라우저 탭을 닫으면 사라진다 (sessionStorage)

| 화면 | 역할 |
| --- | --- |
| 유저 검색 · 상세 (SCR-101 · 102) | 조회는 VIEWER부터. 지급(우편) · 회수(즉시) · 제재는 OPERATOR부터, 사유 필수 |
| 통계 (SCR-103) | DAU 막대, 날짜별 신규 · 발매 · 재화 발행 · 소모 · 낙찰 |
| 아이템 | 목록은 VIEWER부터, 등록은 OPERATOR부터. 유저 상세에서 아이템 지급(우편) · 회수(즉시) |
| 운영자 계정 | ADMIN만. 추가, 역할 변경 (자기 권한은 못 내림) |

