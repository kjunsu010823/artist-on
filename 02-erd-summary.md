# ERD 요약

> 상세: [docs/05-data/erd.md](docs/05-data/erd.md)

| 영역 | 테이블 | 핵심 |
| --- | --- | --- |
| 계정·기획사 | user_account, agency, facility | 계정당 기획사 1개. 재화는 사용 가능 금액만 저장하고, 묶인 재화는 최고 입찰 합계로 계산 |
| 아티스트 | artist, artist_skill, recruit_candidate, training | 아티스트마다 6개 세션 숙련도 + 비공개 성장 한계 |
| 음악 마스터 | session, genre, genre_session, song, song_stem | 장르별 4세션, 해금 곡과 기준값, 세션별 OGG 스템 |
| 제작·발매 | production, production_slot, release, unlocked_song | 동시 제작 1건, 1발매 1세션, 해금 보상 1회를 DB 제약으로 보장 |
| 경매 | auction_round, auction_lot, bid | 하루 4회·10분. 최고 입찰은 한 번에 1명(A안), 회차당 1인 1명 낙찰 |
| 우편·재화 | mail, currency_ledger, item, item_inventory | 반환 우편 중복 방지, 모든 재화 변동 기록 |
| 공통·운영 | notification, chart_entry, admin_user, admin_audit_log, game_config | 주간 차트 집계, 운영자 지급·회수 이력, 밸런스 수치 |
| 보류 | trend_daily | 트렌드 보류 중. 원천 데이터는 release에 있음 |

```mermaid
erDiagram
    AGENCY ||--o{ ARTIST : "보유"
    ARTIST ||--o{ ARTIST_SKILL : "세션별 숙련도"
    AGENCY ||--o{ PRODUCTION : "제작"
    PRODUCTION ||--o{ PRODUCTION_SLOT : "슬롯"
    PRODUCTION ||--o| RELEASE : "발매"
    RELEASE ||--o| UNLOCKED_SONG : "해금"
    AUCTION_ROUND ||--o{ AUCTION_LOT : "출품"
    AUCTION_LOT ||--o{ BID : "입찰"
    AGENCY ||--o{ BID : "입찰자"
    AGENCY ||--o{ MAIL : "우편"
    AGENCY ||--o{ CURRENCY_LEDGER : "재화 이력"
```
