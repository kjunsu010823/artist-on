package com.musictycoon.common.config;

import static org.assertj.core.api.Assertions.assertThat;

import org.junit.jupiter.api.AfterEach;
import org.junit.jupiter.api.Test;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.mock.web.MockHttpServletRequest;
import org.springframework.transaction.annotation.Transactional;
import org.springframework.web.context.request.RequestContextHolder;
import org.springframework.web.context.request.ServletRequestAttributes;

import com.musictycoon.support.IntegrationTest;

@Transactional
class GameConfigTest extends IntegrationTest {
    @Autowired GameConfig config;

    @AfterEach
    void leaveNoRequest() {
        RequestContextHolder.resetRequestAttributes();
    }

    @Test
    void aRequestKeepsTheValuesItSawAndTheNextOneSeesTheChange() {
        startPlayerRequest();
        int before = config.getInt("training.exp");
        jdbc.sql("UPDATE game_config SET `value` = ? WHERE `key` = 'training.exp'").param(before + 5).update();
        assertThat(config.getInt("training.exp")).isEqualTo(before);

        startPlayerRequest();
        assertThat(config.getInt("training.exp")).isEqualTo(before + 5);
        assertThat(config.find("no.such.key")).isEmpty();
    }

    @Test
    void jobsAndOperatorsReadEveryTime() {
        RequestContextHolder.resetRequestAttributes();
        int before = config.getInt("training.exp");
        jdbc.sql("UPDATE game_config SET `value` = ? WHERE `key` = 'training.exp'").param(before + 5).update();
        assertThat(config.getInt("training.exp")).isEqualTo(before + 5);
    }

    private static void startPlayerRequest() {
        var request = new MockHttpServletRequest("GET", "/api/v1/productions/board");
        request.setAttribute(GameConfig.CACHE, GameConfig.emptyCache());
        RequestContextHolder.setRequestAttributes(new ServletRequestAttributes(request));
    }
}
