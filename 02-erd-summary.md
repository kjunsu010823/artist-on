# ERD 요약

> 상세 (컬럼 설명, 처리 흐름, 제약): [docs/05-data/erd.md](docs/05-data/erd.md) · DB 스키마: [docs/05-data/schema.sql](docs/05-data/schema.sql) (MySQL 8.4) · 2026-12-04
>
> **그림을 누르면 원본 SVG가 열립니다.** 브라우저에서 Ctrl + 마우스 휠로 키워도 글자가 깨지지 않습니다.

| 파일 | 내용 |
| --- | --- |
| [schema.sql](docs/05-data/schema.sql) | 테이블 29개의 `CREATE TABLE`. 그림은 모두 이 파일에서 만든다 |
| [erd/](docs/05-data/erd/) | 그림 파일. `00-full` 전체 ERD, `00-domain-map` 도메인 지도, `01`~`07` 도메인별 (SVG, 전체·지도는 PNG도 있음) |
| [tools/erd/](tools/erd/) | 그림 생성 스크립트. `schema.sql`을 고친 뒤 `npm install` → `npm run build`로 다시 그린다 |

그림 읽는 법: 선 끝이 ┼ 이면 하나, ┼○ 이면 0 또는 1, 까마귀발이면 여럿. 굵은 컬럼명은 PK, 색 글자는 키(PK · FK · UK). 도메인별 그림의 점선 상자는 다른 도메인의 테이블이다.

## 0-1. 도메인 지도

7개 영역과, 영역 사이에 걸린 외래키 수를 본 그림입니다.

[![도메인 지도: 7개 영역과 영역 사이 외래키 수](docs/05-data/erd/00-domain-map.svg)](docs/05-data/erd/00-domain-map.svg)

## 0-2. 전체 ERD (한 장에 모두)

테이블 29개와 컬럼, 관계를 한 장에 그린 원본입니다. 같은 영역 안의 관계는 영역 색으로, 영역을 넘는 관계는 연한 회색으로 그렸습니다. 컬럼을 자세히 읽을 때는 아래 도메인별 그림을 보세요. ([PNG로 받기](docs/05-data/erd/00-full.png))

[![전체 ERD: 테이블 29개](docs/05-data/erd/00-full.svg)](docs/05-data/erd/00-full.svg)

## ① 계정 · 기획사

[![① 계정 · 기획사](docs/05-data/erd/01-account.svg)](docs/05-data/erd/01-account.svg)

- 경매에 묶인 재화는 저장하지 않고, 최고 입찰(`bid.status = TOP`) 금액의 합으로 계산합니다.
- 앱을 열 때 갱신 전 `user_account.last_login_at`을 "마지막 접속"으로 읽어 돌아온 사이 요약(SCR-027)을 만듭니다.

## ② 아티스트

[![② 아티스트](docs/05-data/erd/02-artist.svg)](docs/05-data/erd/02-artist.svg)

- 성장 한계 `artist_skill.cap`은 응답에 넣지 않습니다. 공개하는 값은 `artist.potential_grade`(S · A · B · C)뿐입니다.

## ③ 음악 마스터

[![③ 음악 마스터](docs/05-data/erd/03-music.svg)](docs/05-data/erd/03-music.svg)

| 장르 | 세션 (slot_order 순) |
| --- | --- |
| 발라드 | 보컬 / 피아노 / 스트링 / 드럼 |
| R&B | 보컬 / 신스패드 / 베이스 / 드럼 |

## ④ 제작 · 발매 · 해금

[![④ 제작 · 발매 · 해금](docs/05-data/erd/04-production.svg)](docs/05-data/erd/04-production.svg)

- 해금 판정: 4세션 충족 + 평점 ≥ `song.required_score` + 매출 ≥ `song.required_revenue`

## ⑤ 경매

[![⑤ 경매](docs/05-data/erd/05-auction.svg)](docs/05-data/erd/05-auction.svg)

- 최고 입찰은 한 번에 아티스트 1명에게만: `bid(round_id, agency_id, top_slot)` UNIQUE (`top_slot`은 `status = TOP`일 때만 1인 계산 컬럼)

## ⑥ 우편 · 재화 · 아이템

[![⑥ 우편 · 재화 · 아이템](docs/05-data/erd/06-mail.svg)](docs/05-data/erd/06-mail.svg)

## ⑦ 공통 · 운영

[![⑦ 공통 · 운영](docs/05-data/erd/07-ops.svg)](docs/05-data/erd/07-ops.svg)

## 핵심 규칙 요약

MySQL에는 조건부(부분) 유니크가 없어서, 상태가 맞을 때만 값이 생기는 계산 컬럼에 UNIQUE를 걸어 같은 효과를 냅니다.

| 게임 규칙 | DB에서 막는 방법 (schema.sql) |
| --- | --- |
| 계정당 기획사 1개 | `agency.user_id` UNIQUE |
| 기획사 이름 중복 불가 · 2~12자 | `agency.name` UNIQUE + CHECK 길이 |
| 하루 로그인 기록 1행 | `login_history(user_id, login_date)` UNIQUE |
| 동시 제작 1건 | `production(agency_id, active_slot)` UNIQUE, `active_slot`은 진행 중 · 완료 상태일 때만 1 |
| 진행 중 훈련은 아티스트당 1건 | `training.active_artist_id` UNIQUE, 진행 중일 때만 값이 있음 |
| 한 발매에 아티스트 1세션 | `production_slot(production_id, artist_id)` UNIQUE |
| 해금 보상 최초 1회 | `unlocked_song` PK (agency_id, song_id) |
| 해금은 4세션을 모두 채운 발매만 | `release` CHECK (`unlock_passed = 0 OR filled_sessions = 4`) |
| 최고 입찰은 한 번에 1명 | `bid(round_id, agency_id, top_slot)` UNIQUE |
| 회차당 1인 1명 낙찰 | `auction_lot(round_id, winner_agency_id)` UNIQUE |
| 경매는 10분 | `auction_round` CHECK (`closes_at - opens_at = 600초`) |
| 반환 우편 중복 방지 · 기한 없음 | `mail(source_type, source_id)` UNIQUE + 경매 반환은 `expires_at` NULL CHECK |
| 재화 음수 방지 | `agency.currency` CHECK ≥ 0 + 조건부 UPDATE |

- ⏸ `trend_daily`(트렌드)는 보류 중이라 스키마와 그림에서 뺐습니다. 원천 데이터는 `release`에 있습니다.
- `release`, `rank`, `key`는 MySQL 예약어라 SQL에서 역따옴표로 감쌌습니다. 서버 코드에서도 따옴표 처리가 필요합니다.
