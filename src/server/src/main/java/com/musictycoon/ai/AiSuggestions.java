package com.musictycoon.ai;

import java.util.List;

import com.musictycoon.agency.hub.HubHudService.Goal;

/**
 * Suggested questions for the panel, chosen by code from the hub goal card (T-S09). No AI call: the chips must appear
 * instantly and cost nothing. The first chip always matches what the goal card is asking the player to do.
 */
final class AiSuggestions {
    private AiSuggestions() {}

    static List<String> forGoal(Goal goal) {
        if (goal == null) return List.of("다음에 뭘 하면 좋을까?", "연속 발매하면 매출이 왜 줄어?", "경매는 언제 열려?");
        String genre = goal.genreName() == null ? "다음 곡" : goal.genreName() + " 다음 곡";
        return switch (goal.code()) {
            case FIRST_RECRUIT -> List.of("첫 아티스트는 어떻게 뽑아?", "잠재 등급이 뭐야?", "다시 뽑기는 몇 번 돼?");
            case RELEASE -> List.of("녹음 끝난 곡은 어떻게 발매해?", "평점은 어떻게 정해져?", "발매하면 뭘 받아?");
            case RECORDING -> List.of("녹음은 얼마나 걸려?", "녹음 중에 뭘 하면 좋아?", "제작을 취소하면 어떻게 돼?");
            case FIRST_SONG -> List.of("첫 곡은 어떻게 만들어?", "파트는 몇 명까지 넣을 수 있어?", "제작비는 얼마야?");
            case EARN -> List.of("돈을 빨리 모으려면 뭘 해?", "일감은 뭐가 있어?", "지금 돈 얼마 있어?");
            case RECRUIT -> List.of("멤버를 더 뽑으려면 어떻게 해?", "계약금은 얼마야?", "B 등급 후보는 언제 나와?");
            case AGENCY_LEVEL -> List.of("기획사 레벨은 어떻게 올려?", "레벨이 오르면 뭐가 좋아?", "다음 레벨까지 얼마나 남았어?");
            case UPGRADE_OFFICE -> List.of("기획실 업그레이드하면 뭐가 좋아?", "시설 업그레이드 비용은 얼마야?", "어떤 시설부터 올릴까?");
            case TRAIN -> List.of("훈련은 어떻게 해?", "누구를 훈련시키면 좋아?", "랭크는 어떻게 올라?");
            case CHALLENGE -> List.of(genre + " 해금하려면 뭐가 부족해?", "지금 멤버로 최고 편성은?", "왜 이번 매출이 낮았어?");
        };
    }
}
