package com.musictycoon.ops;

import java.math.BigDecimal;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;
import java.util.regex.Pattern;

import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Component;

/**
 * Every number a balance patch may change, with the shape the game code needs. The game parses these values on each
 * request, so one malformed value would break a feature for everybody: nothing outside this list can be patched, and
 * {@link #problem} must accept a value before it can be saved.
 */
@Component
class BalanceCatalog {
    /**
     * @param size   how many comma-separated numbers; 0 means one or more
     * @param labels name of each number in the list
     * @param lock   why it cannot be changed here, or null
     */
    record Spec(String target, String group, String label, String unit, int size, boolean decimal, double min, double max,
                boolean increasing, List<String> labels, String lock) {}

    record Value(Spec spec, String value) {}

    private static final List<String> PARTS = List.of("솔로", "듀오", "3파트", "4파트");
    private static final List<String> RANKS = List.of("입문", "실무", "숙련", "전문");
    private static final List<String> AGENCY = List.of("Lv.1", "Lv.2", "Lv.3", "Lv.4", "Lv.5");
    private static final List<String> ROOM = List.of("Lv.1", "Lv.2", "Lv.3");
    private static final List<String> MEMBERS = List.of("2번째", "3번째", "4번째", "5번째", "6번째");
    private static final Pattern INTEGER = Pattern.compile("\\d{1,9}");
    private static final Pattern DECIMAL = Pattern.compile("\\d{1,6}(\\.\\d{1,4})?");
    private static final String RANK_EXP = "config:artist.rank.exp";
    private static final String LEVEL_EXP = "config:agency.level.exp";
    private static final String FIRST_EXP = "config:artist.first.exp";

    private final JdbcClient jdbc;
    private final Map<String, Spec> config = new LinkedHashMap<>();

    BalanceCatalog(JdbcClient jdbc) {
        this.jdbc = jdbc;
        one("제작", "production.tutorial.seconds", "튜토리얼 제작 시간", "초", 1, 600);
        list("제작", "production.cost", "제작비", "재화", PARTS, 0, 100_000);
        list("제작", "production.minutes", "제작 시간", "분", PARTS, 1, 1440);
        rate("제작", "production.cancel.refund", "취소 환급 비율", "배", 0, 1);
        one("평점·매출", "score.base", "파트 기본 평점", "점", 1, 25);
        list("평점·매출", "score.rank.bonus", "랭크 보정", "점", RANKS, 0, 25);
        one("평점·매출", "revenue.per.point", "평점 1점당 매출", "재화", 1, 10_000);
        rate("평점·매출", "agency.revenue.step", "기획사 레벨당 매출 배율", "배", 0, 1);
        one("평점·매출", "streak.window.minutes", "연속 발매 판정 시간", "분", 0, 1440);
        rate("평점·매출", "streak.step", "연속 발매 감소 (1회)", "배", 0, 1);
        rate("평점·매출", "streak.max", "연속 발매 감소 한도", "배", 0, 0.9);
        one("성장", "release.artist.exp", "발매 경험치", "exp", 1, 10_000);
        list("성장", "artist.rank.exp", "랭크 기준 (누적 경험치)", "exp", RANKS, 0, 1_000_000);
        list("성장", "agency.level.exp", "기획사 레벨 기준 (누적)", "exp", AGENCY, 0, 1_000_000);
        one("훈련", "training.seconds", "훈련 시간", "초", 10, 86_400);
        one("훈련", "training.cost", "훈련 비용", "재화", 1, 100_000);
        one("훈련", "training.exp", "훈련 경험치", "exp", 1, 10_000);
        list("시설", "facility.office.capacity", "기획실 정원", "명", ROOM, 1, 12);
        list("시설", "facility.office.cost", "기획실 비용", "재화", ROOM, 0, 1_000_000);
        list("시설", "facility.office.requiredLevel", "기획실 필요 레벨", "Lv", ROOM, 1, 5);
        list("시설", "facility.practice.seats", "연습실 좌석", "석", ROOM, 1, 12);
        rates("시설", "facility.practice.efficiency", "연습실 효율", "배", ROOM, 0.1, 10);
        list("시설", "facility.practice.cost", "연습실 비용", "재화", ROOM, 0, 1_000_000);
        list("시설", "facility.practice.requiredLevel", "연습실 필요 레벨", "Lv", ROOM, 1, 5);
        list("시설", "facility.studio.booths", "녹음실 부스", "개", ROOM, 1, 6);
        rates("시설", "facility.studio.time", "녹음 시간 배율", "배", ROOM, 0.1, 10);
        list("시설", "facility.studio.cost", "녹음실 비용", "재화", ROOM, 0, 1_000_000);
        list("시설", "facility.studio.requiredLevel", "녹음실 필요 레벨", "Lv", ROOM, 1, 5);
        one("영입", "agency.start.currency", "시작 자금", "재화", 1, 1_000_000);
        one("영입", "artist.first.rerolls", "첫 영입 재굴림", "회", 0, 10);
        one("영입", "artist.first.exp", "첫 아티스트 경험치 합", "exp", 1, 5000);
        one("영입", "artist.recruit.minutes", "후보 교체 시간", "분", 1, 10_080);
        one("영입", "artist.recruit.refresh.cost", "즉시 교체 비용", "재화", 1, 100_000);
        one("영입", "artist.recruit.b.level", "B등급 등장 레벨", "Lv", 1, 5);
        one("영입", "artist.recruit.c.exp", "C등급 주력 경험치", "exp", 0, 10_000);
        one("영입", "artist.recruit.b.exp", "B등급 주력 경험치", "exp", 0, 10_000);
        list("영입", "artist.recruit.c.cost", "C등급 계약금", "재화", MEMBERS, 1, 1_000_000);
        list("영입", "artist.recruit.b.cost", "B등급 계약금", "재화", MEMBERS, 1, 1_000_000);
        one("일감", "gig.agency.exp", "일감 기획사 경험치", "exp", 1, 10_000);
        put(new Spec("config:auction.grade.weights", "경매", "등급 확률 (합 100)", "%", 3, false, 0, 100, false,
                List.of("S", "A", "B"), null));
        one("경매", "auction.start.S", "S등급 시작가", "재화", 1, 10_000_000);
        one("경매", "auction.start.A", "A등급 시작가", "재화", 1, 10_000_000);
        one("경매", "auction.start.B", "B등급 시작가", "재화", 1, 10_000_000);
        one("경매", "auction.bid.min", "최소 인상액", "재화", 1, 1_000_000);
        one("경매", "auction.bid.percent", "최소 인상률", "%", 0, 100);
        one("경매", "auction.notice.seconds", "개장 예고", "초", 0, 3600);
        one("경매", "auction.extend.window.seconds", "연장 판정 구간", "초", 1, 300);
        one("경매", "auction.extend.max", "최대 연장 횟수", "회", 0, 5);
        put(new Spec("config:auction.hours", "경매", "개장 시각", "시", 0, false, 0, 23, true, List.of(), null));
        String schema = "회차 길이는 DB 제약(600초 + 연장 30초)과 묶여 있어 스키마를 함께 바꿔야 합니다";
        locked("경매", "auction.duration.seconds", "회차 길이", "초", schema);
        locked("경매", "auction.extend.seconds", "연장 시간", "초", schema);
        locked("평점·매출", "release.cover.count", "장르별 커버 수", "장", "앱에 들어 있는 커버 이미지 수와 같아야 합니다");
        one("우편", "mail.expire.days", "우편 보관 기간", "일", 1, 3650);
    }

    private void one(String group, String key, String label, String unit, double min, double max) {
        put(new Spec("config:" + key, group, label, unit, 1, false, min, max, false, List.of(), null));
    }

    private void locked(String group, String key, String label, String unit, String why) {
        put(new Spec("config:" + key, group, label, unit, 1, false, 0, 0, false, List.of(), why));
    }

    private void rate(String group, String key, String label, String unit, double min, double max) {
        put(new Spec("config:" + key, group, label, unit, 1, true, min, max, false, List.of(), null));
    }

    private void list(String group, String key, String label, String unit, List<String> labels, double min, double max) {
        put(new Spec("config:" + key, group, label, unit, labels.size(), false, min, max, true, labels, null));
    }

    private void rates(String group, String key, String label, String unit, List<String> labels, double min, double max) {
        put(new Spec("config:" + key, group, label, unit, labels.size(), true, min, max, false, labels, null));
    }

    private void put(Spec spec) {
        config.put(spec.target(), spec);
    }

    /** Current value of everything that can be patched, songs and gigs included. */
    List<Value> values() {
        Map<String, String> stored = new LinkedHashMap<>();
        jdbc.sql("SELECT `key`, `value` FROM game_config").query(r -> {
            stored.put("config:" + r.getString(1), r.getString(2));
        });
        List<Value> list = new ArrayList<>();
        config.values().forEach(s -> {
            if (stored.containsKey(s.target())) list.add(new Value(s, stored.get(s.target())));
        });
        jdbc.sql("""
                        SELECT s.id, g.name, s.unlock_order, s.title, s.required_score, s.required_revenue
                        FROM song s JOIN genre g ON g.id = s.genre_id ORDER BY g.sort_order, s.unlock_order
                        """).query(r -> {
            String name = r.getString(2) + " " + r.getInt(3) + " · " + r.getString(4);
            String prefix = "song:" + r.getLong(1) + ":";
            list.add(new Value(row(prefix + "required_score", "해금 기준", name + " 평점", "점", 0, 100), r.getString(5)));
            list.add(new Value(row(prefix + "required_revenue", "해금 기준", name + " 매출", "재화", 0, 10_000_000), r.getString(6)));
        });
        jdbc.sql("SELECT id, name, minutes, pay, exp_gain, kind FROM gig ORDER BY kind = 'PART_TIME' DESC, required_rank, kind, id").query(r -> {
            String prefix = "gig:" + r.getLong(1) + ":";
            String name = r.getString(2);
            list.add(new Value(row(prefix + "minutes", "일감", name + " 시간", "분", 1, 10_080), r.getString(3)));
            list.add(new Value(row(prefix + "pay", "일감", name + " 보수", "재화", 1, 1_000_000), r.getString(4)));
            if (!"PART_TIME".equals(r.getString(6)))
                list.add(new Value(row(prefix + "exp_gain", "일감", name + " 경험치", "exp", 0, 10_000), r.getString(5)));
        });
        return list;
    }

    private static Spec row(String target, String group, String label, String unit, double min, double max) {
        return new Spec(target, group, label, unit, 1, false, min, max, false, List.of(), null);
    }

    /** Korean reason the value cannot be used, or null when it is fine on its own. */
    static String problem(Spec spec, String value) {
        if (spec.lock() != null) return spec.label() + ": " + spec.lock() + ".";
        String[] parts = value.split(",", -1);
        if (spec.size() > 0 && parts.length != spec.size()) return spec.label() + ": 값이 " + spec.size() + "개여야 합니다.";
        if (parts.length > 24) return spec.label() + ": 값이 너무 많습니다.";
        BigDecimal previous = null;
        BigDecimal sum = BigDecimal.ZERO;
        for (String part : parts) {
            if (!(spec.decimal() ? DECIMAL : INTEGER).matcher(part).matches())
                return spec.label() + ": " + (spec.decimal() ? "숫자(소수 4자리까지)만" : "0 이상의 정수만") + " 쓸 수 있습니다.";
            BigDecimal number = new BigDecimal(part);
            if (number.doubleValue() < spec.min() || number.doubleValue() > spec.max())
                return spec.label() + ": " + plain(spec.min()) + " ~ " + plain(spec.max()) + " 사이여야 합니다.";
            if (spec.increasing() && previous != null && number.compareTo(previous) < 0)
                return spec.label() + ": 뒤로 갈수록 작아질 수 없습니다.";
            previous = number;
            sum = sum.add(number);
        }
        String target = spec.target();
        boolean steps = target.equals(RANK_EXP) || target.equals(LEVEL_EXP);
        if (steps && !parts[0].equals("0")) return spec.label() + ": 첫 값은 0이어야 합니다.";
        if ((steps || target.equals("config:auction.hours")) && Arrays.stream(parts).distinct().count() != parts.length)
            return spec.label() + ": 같은 값을 두 번 쓸 수 없습니다.";
        if (target.equals("config:auction.grade.weights") && sum.intValue() != 100)
            return spec.label() + ": 합이 100이어야 합니다. 지금은 " + sum.toPlainString() + "입니다.";
        // The wallet refuses to spend zero, so a free upgrade would fail instead of being free.
        if (target.startsWith("config:facility.") && target.endsWith(".cost") && parts[1].matches("0+"))
            return spec.label() + ": Lv.2부터는 1 이상이어야 합니다.";
        return null;
    }

    /** Rules between two values. The first artist starts at 실무 and shares out the rest of the experience. */
    static String conflict(Map<String, String> values) {
        String ranks = values.get(RANK_EXP);
        String first = values.get(FIRST_EXP);
        if (ranks != null && first != null && Integer.parseInt(first) < Integer.parseInt(ranks.split(",")[1]))
            return "첫 아티스트 경험치 합(" + first + ")은 실무 기준(" + ranks.split(",")[1] + ") 이상이어야 합니다.";
        return null;
    }

    private static String plain(double value) {
        return BigDecimal.valueOf(value).stripTrailingZeros().toPlainString();
    }

    /** Writes one value if it still holds {@code expected}. Returns false when someone changed it meanwhile. */
    boolean replace(String target, String expected, String value) {
        String[] parts = target.split(":", 3);
        return switch (parts[0]) {
            case "config" -> jdbc.sql("UPDATE game_config SET `value` = ? WHERE `key` = ? AND `value` = ?")
                    .params(value, target.substring(7), expected).update() == 1;
            case "song" -> column(parts, "song", List.of("required_score", "required_revenue"), expected, value);
            case "gig" -> column(parts, "gig", List.of("minutes", "pay", "exp_gain"), expected, value);
            default -> throw new IllegalArgumentException("Unknown target " + target);
        };
    }

    private boolean column(String[] parts, String table, List<String> allowed, String expected, String value) {
        // Column names cannot be bound, so they must come from this fixed list.
        String column = allowed.get(allowed.indexOf(parts[2]));
        return jdbc.sql("UPDATE " + table + " SET " + column + " = ? WHERE id = ? AND " + column + " = ?")
                .params(Long.parseLong(value), Long.parseLong(parts[1]), Long.parseLong(expected)).update() == 1;
    }
}
