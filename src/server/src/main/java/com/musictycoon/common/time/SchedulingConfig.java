package com.musictycoon.common.time;

import org.springframework.boot.autoconfigure.condition.ConditionalOnProperty;
import org.springframework.context.annotation.Configuration;
import org.springframework.scheduling.annotation.EnableScheduling;

/** Background jobs (production completion now; auction settlement later). Tests turn it off and call jobs directly. */
@Configuration(proxyBeanMethods = false)
@EnableScheduling
@ConditionalOnProperty(name = "musictycoon.jobs.enabled", havingValue = "true", matchIfMissing = true)
class SchedulingConfig {
}
