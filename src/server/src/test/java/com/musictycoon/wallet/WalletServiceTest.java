package com.musictycoon.wallet;

import static org.assertj.core.api.Assertions.assertThat;
import static org.assertj.core.api.Assertions.assertThatThrownBy;

import java.util.ArrayList;
import java.util.List;
import java.util.concurrent.CountDownLatch;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;
import java.util.concurrent.Future;

import com.musictycoon.support.IntegrationTest;
import org.junit.jupiter.api.Test;
import org.springframework.beans.factory.annotation.Autowired;

class WalletServiceTest extends IntegrationTest {
    @Autowired
    WalletService wallet;

    @Test
    void spendAndEarnKeepTheLedgerInStepWithTheBalance() {
        long agency = createAgency(createUser(), 0);

        assertThat(wallet.earn(agency, 500, "RELEASE_REVENUE", new WalletService.Ref("release", 1))).isEqualTo(500);
        assertThat(wallet.spend(agency, 300, "PRODUCTION_COST", new WalletService.Ref("production", 7))).isEqualTo(200);
        assertThatThrownBy(() -> wallet.spend(agency, 300, "PRODUCTION_COST", null))
                .isInstanceOf(InsufficientCurrencyException.class);
        assertThat(wallet.balance(agency)).isEqualTo(200);

        List<String> ledger = jdbc.sql("""
                        SELECT CONCAT(delta, '/', balance_after, '/', reason, '/', COALESCE(ref_type, '-'))
                        FROM currency_ledger WHERE agency_id = ? ORDER BY id
                        """)
                .param(agency).query(String.class).list();
        assertThat(ledger).containsExactly("500/500/RELEASE_REVENUE/release", "-300/200/PRODUCTION_COST/production");
    }

    @Test
    void badInputIsAProgrammingError() {
        long agency = createAgency(createUser(), 100);
        assertThatThrownBy(() -> wallet.spend(agency, 0, "X", null)).isInstanceOf(IllegalArgumentException.class);
        assertThatThrownBy(() -> wallet.earn(agency, 10, " ", null)).isInstanceOf(IllegalArgumentException.class);
        assertThatThrownBy(() -> wallet.spend(-1, 10, "X", null)).isInstanceOf(java.util.NoSuchElementException.class);
    }

    @Test
    void parallelSpendsNeverOverdraw() throws Exception {
        long agency = createAgency(createUser(), 100);
        int threads = 10;
        ExecutorService pool = Executors.newFixedThreadPool(threads);
        CountDownLatch start = new CountDownLatch(1);
        List<Future<Boolean>> results = new ArrayList<>();
        for (int i = 0; i < threads; i++) {
            results.add(pool.submit(() -> {
                start.await();
                try {
                    wallet.spend(agency, 30, "BID_HOLD", null);
                    return true;
                } catch (InsufficientCurrencyException e) {
                    return false;
                }
            }));
        }
        start.countDown();
        int succeeded = 0;
        for (Future<Boolean> result : results) if (result.get()) succeeded++;
        pool.shutdown();

        assertThat(succeeded).isEqualTo(3);
        assertThat(wallet.balance(agency)).isEqualTo(10);
        assertThat(jdbc.sql("SELECT COUNT(*) FROM currency_ledger WHERE agency_id = ?").param(agency)
                .query(Long.class).single()).isEqualTo(3);
    }
}
