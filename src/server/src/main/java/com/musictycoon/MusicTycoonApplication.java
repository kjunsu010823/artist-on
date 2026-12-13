package com.musictycoon;

import org.springframework.boot.SpringApplication;
import org.springframework.boot.autoconfigure.SpringBootApplication;
import org.springframework.boot.context.properties.ConfigurationPropertiesScan;

@SpringBootApplication
@ConfigurationPropertiesScan
public class MusicTycoonApplication {
    public static void main(String[] args) {
        SpringApplication.run(MusicTycoonApplication.class, args);
    }
}
