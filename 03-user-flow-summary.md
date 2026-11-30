# 사용자 워크플로우 요약

플레이어는 작은 기획사에서 첫 아티스트 한 명으로 곡을 발매한다. 다음 발매에는 번 돈으로 영입하거나 훈련한 아티스트를 더 배치한다. 비어 있던 자리에 보컬이나 악기 소리가 더해지고, 한 번의 발매에서 세션·평점·매출 조건을 모두 채우면 그 장르의 완성 음원을 얻는다.

[상세 워크플로우](docs/04-user-flows/user-flows.md) · [Notion 기획 페이지](https://app.notion.com/p/4285a8be18fd81aa9522edc8581de920) · [화면정의서](01-screen-summary.md) · [화면 시안으로 이은 흐름 (캔버스)](https://claude.ai/artifact/A8aYnmT9jKwxk2LtQydu6s#page-03174c151310)

## 검토용 플로우 차트

[검토용 PDF · 전체 3장](docs/04-user-flows/visuals/user-workflow-review.pdf) · [경매와 반환 우편 그림](docs/04-user-flows/visuals/auction.png) · [재접속과 후속 행동 그림](docs/04-user-flows/visuals/return.png)

![첫 아티스트 영입에서 직접 발매까지. 한 발매의 4세션·평점·매출 충족 여부에 따라 재투자 또는 완성 음원 해금으로 이어진다.](docs/04-user-flows/visuals/first-release.png)

검토할 때는 첫 수익을 받은 뒤 다음 행동을 고를 수 있는지, 입찰 반환금을 언제 다시 쓸 수 있는지, 앱을 다시 열었을 때 발매와 우편 수령을 어디서 하는지 따라가 본다.

<details>
<summary>첫 발매부터 진엔딩까지의 경로를 텍스트 도식으로 보기</summary>

```mermaid
flowchart TD
    A["첫 접속 · 기획사 이름 설정"] --> B["튜토리얼 · 첫 아티스트 무료 영입"]
    B --> C["장르 선택 · 세션 배치와 미리듣기"]
    A -->|"튜토리얼 건너뛰기"| H["기획사 허브"]
    H -->|"녹음실"| C
    C --> D["제작 시작 → 완료 후 직접 발매"]
    D --> E{"이번 발매의 해금 결과"}
    E -->|"조건 미달 또는 이미 해금"| H
    E -->|"4세션·평점·매출 충족, 최초 해금"| F["보상 씬 · 완성 음원 진열장 등록"]
    F -->|"남은 장르 있음"| H
    F -->|"출시 장르 모두 해금"| G["진엔딩"]
    G -->|"계속 플레이"| H
    H --> I["발매 수익으로 영입·훈련·시설 투자"]
    I --> C
```

</details>

## 상황별 흐름

| 흐름 | 플레이어 또는 운영자가 하는 일 |
| --- | --- |
| [첫 접속과 첫 발매](docs/04-user-flows/user-flows.md#flow-01) | Google 또는 게스트로 시작해 기획사를 만들고 첫 곡을 직접 발매한다. |
| [영입·훈련·시설 투자](docs/04-user-flows/user-flows.md#flow-02) | 비어 있는 세션, 낮은 숙련도, 보유 한도를 보고 다음 투자처를 고른다. |
| [장르 선택부터 수동 발매까지](docs/04-user-flows/user-flows.md#flow-03) | 배치한 세션의 음원을 들으며 편성하고, 제작 완료 후 직접 발매해 수익을 얻는다. |
| [완성 음원 해금과 진엔딩](docs/04-user-flows/user-flows.md#flow-04) | 결과 카드에서 미달 항목을 확인하거나 장르별 완성 음원을 받아 진엔딩까지 진행한다. |
| [FA 시장 입찰과 우편 반환](docs/04-user-flows/user-flows.md#flow-05) | 현재가를 확인해 입찰하고 낙찰된 아티스트 또는 상회 입찰로 반환된 재화를 확인한다. |
| [주간 빌보드 차트](docs/04-user-flows/user-flows.md#flow-06) | 전체 또는 장르별로 내 발매곡의 성적을 확인하고 다음 발매를 준비한다. |
| [재접속과 놓친 일 확인](docs/04-user-flows/user-flows.md#flow-07) | 부재 중 완료된 제작·훈련, 경매 결과, 받을 우편에서 다음 행동으로 이어간다. |
| [운영자 조회와 지급·회수](docs/04-user-flows/user-flows.md#flow-08) | 운영자 권한으로 대상 유저를 찾고 지급·회수 결과와 운영 지표를 확인한다. |
