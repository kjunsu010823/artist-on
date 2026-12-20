package com.musictycoon.ops;

import java.util.List;
import java.util.Map;
import java.util.function.Function;
import java.util.stream.Collectors;

/**
 * Names for the screens the game reports (PlayTracker in the client). A screen that is not here yet still works: it
 * shows its own id, outside the building.
 */
final class Screens {
    /** @param room where it belongs on the building picture: STUDIO, OFFICE, LOUNGE, PRACTICE, HUB or OUTSIDE */
    record Screen(String id, String label, String room) {}

    static final List<Screen> ALL = List.of(
            new Screen("Login", "로그인", "OUTSIDE"),
            new Screen("Hub", "사옥", "HUB"),
            new Screen("Room.Studio", "녹음실", "STUDIO"),
            new Screen("Production", "곡 제작", "STUDIO"),
            new Screen("ProductionPreview", "완성곡 듣기", "STUDIO"),
            new Screen("Room.Office", "기획실", "OFFICE"),
            new Screen("Recruit", "첫 영입", "OFFICE"),
            new Screen("PaidRecruit", "영입", "OFFICE"),
            new Screen("RecruitCatalog", "영입 후보", "OFFICE"),
            new Screen("Gig", "일감", "OFFICE"),
            new Screen("Facilities", "시설", "OFFICE"),
            new Screen("Room.Lounge", "대기실", "LOUNGE"),
            new Screen("Artist", "아티스트", "LOUNGE"),
            new Screen("Room.Practice", "연습실", "PRACTICE"),
            new Screen("Training", "훈련", "PRACTICE"),
            new Screen("Auction", "FA 경매", "OUTSIDE"),
            new Screen("Showcase", "음반 진열장", "HUB"),
            new Screen("Mail", "우편함", "HUB"),
            new Screen("Notification", "알림함", "HUB"),
            new Screen("Settings", "설정", "HUB"),
            new Screen("AiManager", "AI 매니저", "HUB"),
            new Screen("Summary", "자리 비운 동안", "HUB"),
            new Screen("Reward", "해금 보상", "STUDIO"),
            new Screen("Ending", "트루 엔딩", "HUB"));

    private static final Map<String, Screen> BY_ID =
            ALL.stream().collect(Collectors.toMap(Screen::id, Function.identity()));

    /** Buttons without a text of their own, such as a room on the building or a card in a list. */
    private static final Map<String, String> BUTTONS = Map.ofEntries(
            Map.entry("Production room", "녹음실로 가기"),
            Map.entry("Recruit room", "기획실로 가기"),
            Map.entry("Training room", "연습실로 가기"),
            Map.entry("Artist room", "대기실로 가기"),
            Map.entry("Mail", "우편함 열기"),
            Map.entry("Goal", "목표 보기"),
            Map.entry("BGM", "배경음악 켜고 끄기"),
            Map.entry("Artist", "아티스트 고르기"),
            Map.entry("Candidate", "후보 고르기"),
            Map.entry("Sort", "정렬 바꾸기"),
            Map.entry("Detail", "자세히 보기"),
            Map.entry("Collect", "보수 받기"),
            Map.entry("Lot", "매물 고르기"),
            Map.entry("Amount", "입찰액 고르기"),
            Map.entry("Notification", "알림 누르기"),
            Map.entry("Music", "배경음악 크기"),
            Map.entry("Effects", "효과음 크기"));

    private Screens() {}

    /** What an operator calls the button: the text on it, or what it is for when it has none. */
    static String button(String name, String caption) {
        String text = caption == null || caption.isBlank() ? BUTTONS.getOrDefault(name, name) : caption;
        return text.replaceAll("\\s+", " ").strip();
    }

    static Screen of(String id) {
        Screen known = BY_ID.get(id);
        return known != null ? known : new Screen(id, id, "OUTSIDE");
    }

    static String label(String id) {
        return of(id).label();
    }
}
