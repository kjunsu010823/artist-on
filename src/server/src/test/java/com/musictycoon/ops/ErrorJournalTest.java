package com.musictycoon.ops;

import static org.assertj.core.api.Assertions.assertThat;

import org.junit.jupiter.api.AfterEach;
import org.junit.jupiter.api.BeforeEach;
import org.junit.jupiter.api.Test;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;

class ErrorJournalTest {
    private final Logger log = LoggerFactory.getLogger("journal.test");
    private final ErrorJournal journal = new ErrorJournal();

    @BeforeEach
    void listen() {
        journal.attach();
    }

    @AfterEach
    void stop() {
        journal.detach();
    }

    @Test
    void linesThatDifferOnlyInNumbersAreOneProblem() {
        log.warn("Health check took 12307ms to respond");
        log.warn("Health check took 30001ms to respond");
        log.warn("Lost connection Impl@2f4ea147");
        log.warn("Lost connection Impl@54dffb36");

        var mine = journal.problems().stream().filter(p -> p.where().equals("journal.test")).toList();

        assertThat(mine).hasSize(2).allMatch(p -> p.count() == 2);
    }
}
