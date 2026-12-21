package com.musictycoon.market;

import java.nio.file.Files;
import java.nio.file.LinkOption;
import java.nio.file.Path;
import java.sql.Timestamp;
import java.time.LocalDate;
import java.util.List;

import com.musictycoon.common.auth.CurrentAgency;
import com.musictycoon.common.error.ApiException;
import com.musictycoon.common.time.GameClock;
import com.musictycoon.wallet.WalletService;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.core.io.FileSystemResource;
import org.springframework.http.CacheControl;
import org.springframework.http.HttpStatus;
import org.springframework.http.MediaType;
import org.springframework.http.ResponseEntity;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.transaction.annotation.Isolation;
import org.springframework.transaction.annotation.Transactional;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PathVariable;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RestController;

@RestController
@RequestMapping("/api/v1/market/spotlight/tracks")
class SpotlightLibrary {
    record Track(long id,String title,long genreId,long price,LocalDate lastFeatured,
                 boolean freeThisWeek,boolean owned,boolean onSale,int vinylPrice,String genreCode) {}
    record Order(long expectedPrice) {}
    record Receipt(long trackId,long paid,long balance,boolean alreadyOwned) {}
    record VinylReceipt(long trackId,int paidVinyl,int vinylBalance,boolean alreadyOwned) {}
    private record Entry(long price,String asset,boolean active,boolean free,boolean owned,int vinylPrice) {}

    private final JdbcClient jdbc;
    private final CurrentAgency agency;
    private final WalletService wallet;
    private final WeeklySpotlight spotlight;
    private final GameClock clock;
    private final Path root;
    private final VinylWallet vinyl;

    SpotlightLibrary(JdbcClient jdbc,CurrentAgency agency,WalletService wallet,WeeklySpotlight spotlight,
                     GameClock clock,VinylWallet vinyl,@Value("${musictycoon.spotlight.directory:private/spotlight}") String directory) {
        this.jdbc=jdbc;
        this.agency=agency;
        this.wallet=wallet;
        this.spotlight=spotlight;
        this.clock=clock;
        this.vinyl=vinyl;
        this.root=Path.of(directory).toAbsolutePath().normalize();
    }

    @GetMapping
    ResponseEntity<List<Track>> library() {
        LocalDate week=spotlight.current();
        var tracks=jdbc.sql("""
                SELECT t.id,t.title,t.genre_id,t.price,w.latest,o.track_id IS NOT NULL,t.active,t.vinyl_price,g.code
                FROM spotlight_track t JOIN genre g ON g.id=t.genre_id JOIN (
                    SELECT track_id,MAX(week_start) latest FROM weekly_spotlight
                    WHERE week_start<=? GROUP BY track_id
                ) w ON w.track_id=t.id
                LEFT JOIN spotlight_ownership o ON o.track_id=t.id AND o.agency_id=?
                ORDER BY w.latest DESC,t.id
                """).params(week,agency.id()).query((rs,n)->{
                    LocalDate latest=rs.getObject(5,LocalDate.class);
                    return new Track(rs.getLong(1),rs.getString(2),rs.getLong(3),rs.getLong(4),latest,
                            week.equals(latest),rs.getBoolean(6),rs.getBoolean(7),rs.getInt(8),rs.getString(9));
                }).list();
        return ResponseEntity.ok().cacheControl(CacheControl.noStore()).body(tracks);
    }

    @PostMapping("/{id}/purchase")
    @Transactional(isolation=Isolation.READ_COMMITTED)
    Receipt buy(@PathVariable long id,@RequestBody Order order) {
        long owner=agency.id();
        // Read the post-lock balance even when current agency lookup preceded a competing purchase.
        jdbc.sql("SELECT id FROM agency WHERE id=? FOR UPDATE").param(owner).query(Long.class).single();
        Entry track=entry(id,owner,true);
        if (track.owned()) return new Receipt(id,0,wallet.balance(owner),true);
        if (!track.active()) throw new ApiException(HttpStatus.CONFLICT,"TRACK_NOT_FOR_SALE","판매가 종료된 곡입니다.");
        if (order.expectedPrice()!=track.price())
            throw new ApiException(HttpStatus.CONFLICT,"PRICE_CHANGED","음원 가격을 다시 확인해 주세요.");
        media(track.asset());
        long balance=wallet.spend(owner,track.price(),"TRACK_PURCHASE",new WalletService.Ref("spotlight_track",id));
        jdbc.sql("INSERT INTO spotlight_ownership(agency_id,track_id,paid,purchased_at) VALUES(?,?,?,?)")
                .params(owner,id,track.price(),Timestamp.from(clock.now())).update();
        return new Receipt(id,track.price(),balance,false);
    }

    @PostMapping("/{id}/exchange")
    @Transactional(isolation=Isolation.READ_COMMITTED)
    VinylReceipt exchange(@PathVariable long id,@RequestBody Order order) {
        long owner=agency.id();
        jdbc.sql("SELECT id FROM agency WHERE id=? FOR UPDATE").param(owner).query(Long.class).single();
        Entry track=entry(id,owner,true);
        if (track.owned()) return new VinylReceipt(id,0,vinyl.balance(owner),true);
        if (!track.active()) throw new ApiException(HttpStatus.CONFLICT,"TRACK_NOT_FOR_SALE","판매가 종료된 곡입니다.");
        if (order.expectedPrice()!=track.vinylPrice())
            throw new ApiException(HttpStatus.CONFLICT,"PRICE_CHANGED","음원 가격을 다시 확인해 주세요.");
        media(track.asset());
        int balance=vinyl.spend(owner,track.vinylPrice());
        jdbc.sql("""
                INSERT INTO spotlight_ownership(agency_id,track_id,paid,purchased_at,payment_type)
                VALUES(?,?,?,?,'VINYL')
                """).params(owner,id,track.vinylPrice(),Timestamp.from(clock.now())).update();
        return new VinylReceipt(id,track.vinylPrice(),balance,false);
    }

    @GetMapping(value="/{id}/audio",produces="audio/mpeg")
    ResponseEntity<FileSystemResource> audio(@PathVariable long id) {
        Entry track=entry(id,agency.id(),false);
        if (!track.free() && !track.owned())
            throw new ApiException(HttpStatus.FORBIDDEN,"TRACK_LOCKED","무료 감상 기간이 끝났어요.");
        return ResponseEntity.ok().cacheControl(CacheControl.noStore()).contentType(
                MediaType.parseMediaType("audio/mpeg")).body(media(track.asset()));
    }

    private Entry entry(long id,long owner,boolean lock) {
        LocalDate week=spotlight.current();
        return jdbc.sql("""
                SELECT t.price,t.asset_key,t.active,w.week_start=?,o.track_id IS NOT NULL,t.vinyl_price
                FROM spotlight_track t JOIN weekly_spotlight w ON w.track_id=t.id
                LEFT JOIN spotlight_ownership o ON o.track_id=t.id AND o.agency_id=?
                WHERE t.id=? AND w.week_start<=? ORDER BY w.week_start DESC LIMIT 1
                """+(lock?" FOR UPDATE":"")).params(week,owner,id,week)
                .query((rs,n)->new Entry(rs.getLong(1),rs.getString(2),rs.getBoolean(3),rs.getBoolean(4),rs.getBoolean(5),rs.getInt(6)))
                .optional().orElseThrow(()->new ApiException(HttpStatus.NOT_FOUND,"TRACK_UNKNOWN","공개된 음원이 없습니다."));
    }

    private FileSystemResource media(String key) {
        if (key.matches("[A-Za-z0-9_-]{1,150}")) {
            Path file=root.resolve(key+".mp3");
            if (Files.isRegularFile(file,LinkOption.NOFOLLOW_LINKS) && Files.isReadable(file) && file.toFile().length()>0)
                return new FileSystemResource(file);
        }
        throw new ApiException(HttpStatus.SERVICE_UNAVAILABLE,"AUDIO_UNAVAILABLE","음원을 준비하고 있어요.");
    }
}
