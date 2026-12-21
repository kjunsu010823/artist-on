# 주간 추천곡과 팬 랭킹 서버

기준 시간은 한국 시간이다. 월요일 0시부터 다음 월요일 0시 직전까지를 한 주로 본다. API는 기획사가 있는 로그인 계정의 Bearer 토큰을 사용한다. 기존 Unity 로컬 세이브와 동기화하거나 유료 스토어 결제를 검증하는 기능은 포함하지 않는다.

## 선정과 카탈로그 운영

기존 작업자 프로세스에서 SpotlightScheduler가 기본 5분마다 이번 주 공개 여부를 확인한다. 후보가 없으면 공개를 보류하고 다음 주기에도 확인한다. 운영 중단으로 지나간 무료 기간을 소급 개방하지 않는다. Spring Batch의 spotlightJob은 월요일 날짜를 인스턴스 키로 사용한다. 주차별 추첨값과 가중치가 저장되며 같은 주차 재실행은 다시 추첨하지 않는다.

- 직전 주 서버에서 발매를 마친 제작비 양수의 기록만 집계한다. 무료 튜토리얼을 제외한다. 활성 기획사마다 해당 장르 발매 수를 자신의 전체 발매 수로 나누고 그 결과를 기획사별로 동일 가중 평균한다.
- 공개된 장르와 활성 음원이 있어야 후보가 된다. 직전 주 선정 장르 가중치를 절반으로 줄인다. 두 주 연속 선정됐고 다른 후보가 있으면 이번 주 추첨에서 제외한다. 유효 투표가 없으면 후보별 같은 초기 가중치에 동일한 연속 선정 규칙을 적용한다.
- 장르별로 미공개 음원부터, 이후 가장 오래 전에 공개했던 음원부터 순환한다. 게임 내 매출, 팬 수, 기본 곡 해금과 엔딩 조건은 변하지 않는다.
- 원본과 이용 권한이 확보된 MP3를 API 인스턴스에 동일한 읽기 전용 디렉터리로 제공한다. 기본 경로는 서버 실행 위치의 `private/spotlight`다. 환경 변수 `MUSICTYCOON_SPOTLIGHT_DIRECTORY`로 경로를 지정한다. 외부 정적 파일 경로에 마운트하지 않는다.
- 운영자는 파일을 배치하고 모든 인스턴스에서 재생 가능 여부를 확인한 뒤 카탈로그를 활성화한다. asset_key는 영문자, 숫자, 하이픈, 밑줄로 구성된 1~150자다. 파일명은 키 뒤에 `.mp3`를 붙인다. 아래는 등록 예시이며 실제 카탈로그나 음원은 마이그레이션에 넣지 않는다.

```sql
INSERT INTO spotlight_track(genre_id,title,asset_key,price,active)
SELECT id, '테스트 음원', 'ballad_demo_01', 100, FALSE FROM genre WHERE code='BALLAD';
UPDATE spotlight_track SET active=TRUE WHERE asset_key='ballad_demo_01';
```

판매를 종료하면 active를 false로 바꾼다. 기소장자의 재생 권한과 이미 공개된 주의 무료 이용권이 유지되므로 파일과 기존 ID는 보존한다. 가격은 게임 지갑 화폐 기준이다.

## 클라이언트 연동

| 요청 | 응답 및 동작 |
| --- | --- |
| GET /api/v1/market/spotlight | weekStart, expiresAt, pick, weights. 미공개면 pick이 비어 있다. shareBps는 행동 비중, weightBps는 선정 확률이다. 100단위가 1%다. |
| GET /api/v1/market/spotlight/tracks | 현재 및 이전 공개곡. freeThisWeek, owned, onSale, price로 표시한다. |
| GET /api/v1/market/spotlight/tracks/{id}/audio | 무료 주간 또는 영구 소장 시 MP3를 반환한다. 새 요청마다 권한을 검사한다. 미공개 404, 만료 403, 파일 누락 503이다. |
| POST /api/v1/market/spotlight/tracks/{id}/purchase | JSON 예시 `{"expectedPrice":100}`. 서버 가격과 일치해야 한다. 이미 소장했으면 paid가 0이고 alreadyOwned가 true다. |
| GET /api/v1/market/fans | 서버에 기록된 totalFans, weekDelta, weekStart, firstRankedWeek, 미완료 초대권 최대 50건을 반환한다. |
| POST /api/v1/market/fans/encores/{releaseId}/complete | 요청 본문 없이 공연 완료를 확정한다. 다른 기획사 초대권은 사용할 수 없고 재시도 시 추가 획득량은 0이다. |
| GET /api/v1/market/fans/weekly | 기본은 직전 주다. weekStart에 종료된 주의 월요일을 지정할 수 있다. 공동 50위까지 items에 포함하고 순위권 밖 내 순위도 mine에 반환한다. 순증이 양수가 아니면 mine은 비어 있다. |
| POST /api/v1/mail/{id}/claim | 기존 우편 수령 API로 지급한다. |

무료 감상 만료는 새 HTTP 요청에 적용한다. 완전히 내려받은 음원 파일의 기기 내 사용을 서버가 회수할 수 없으므로 클라이언트는 무료 캐시와 영구 소장 캐시를 구분해야 한다.

## 팬 원장과 보상 전환

서버 제작비가 양수인 4인 발매마다 초대권 한 건을 생성한다. 녹음 시점의 네 파트 등급 합계에 2를 곱하고 60을 더해 획득 팬을 고정한다. 공연 완료 요청 시 초대권 소유권과 중복을 검사하고 서버 시각에 귀속한다. 실제 공연 애니메이션 시청 여부를 검증하지 않는다. 서버에 친밀도 데이터가 없는 듀오, 로컬 팬 누계와 과거 초대권은 포함하지 않는다. 기존 기기 팬 이전이 필요하면 비경쟁 시작 잔액으로 분리해야 한다.

Flyway 적용 다음 월요일부터 첫 온전한 경쟁 주차를 시작한다. 이전 주차의 기존 차트 우편은 종전 규칙으로 마무리한다. 이후에는 발매 차트 조회는 유지하면서 팬 순위만 지급에 사용한다. 전환 경계는 fan_policy.first_week에 한 번 기록한다. 배포 시 API와 배치 작업자를 같은 버전으로 맞춘다.

- 주간 스냅샷은 fan_event의 주간 증감 합계가 양수인 기획사를 내림차순으로 정렬한다. 같은 수치는 공동 순위이며 다음 순위를 건너뛴다. 현재 게임은 팬 이탈을 발생시키지 않지만 음수 이벤트를 집계할 수 있다.
- 기존 market.reward.first, top3, top10, top50 설정값을 보상 계획에 고정한다. 출시 초기 설정은 1000, 600, 300, 100이다. 공동 50위가 있으면 메일이 50통을 넘을 수 있다.
- 기존 주차와 기획사 유일 키를 재사용하고 신규 우편 출처는 WEEKLY_FANS다. 우편 생성과 발송 마커는 10건씩 커밋한다. 실패한 페이지부터 복구한다.

## 검증 재현

서버 루트에서 Docker와 JDK 21을 사용한다. 대량 테스트는 격리된 MySQL 8.4 Testcontainers 전용이다. 운영 DB에 테스트 데이터를 쓰지 않는다.

```powershell
./gradlew.bat test --tests "*Spotlight*Test" --tests "*WeeklyFanTest" --tests "*WeeklyRewardsTest"
$env:WEEKLY_LOAD = "1"
./gradlew.bat test --rerun-tasks --tests "*WeeklyLoadTest"
```

WeeklyLoadTest는 기획사 10,000곳, 발매 100,000건, 팬 원장 100,000건을 생성한다. 예정 순위와 순증 전수 비교, 14번째 수신자 실패 주입, 10건 커밋 확인, 재실행 후 공동 50위를 포함한 51건 확인을 수행한다. DB 제약 조건으로 발송 오류를 주입한다. 처리 시간은 테스트 XML의 WEEKLY_LOAD 행에 남는다.
