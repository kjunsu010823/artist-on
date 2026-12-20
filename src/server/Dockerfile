# syntax=docker/dockerfile:1
# API image (ADR-015, deploy-cicd 7.3). Local: `docker compose --profile api up -d --build` (compose.yaml).
# The build stage runs on the builder's own architecture ($BUILDPLATFORM) because the jar is the same everywhere;
# only the runtime stage follows the target, so an x86 runner makes the arm64 image without emulating Gradle.
FROM --platform=$BUILDPLATFORM eclipse-temurin:21-jdk AS build
WORKDIR /src
COPY gradlew settings.gradle build.gradle ./
COPY gradle gradle
RUN sed -i 's/\r$//' gradlew && chmod +x gradlew && ./gradlew --no-daemon -q dependencies > /dev/null
COPY src/main src/main
RUN ./gradlew --no-daemon -q bootJar

FROM eclipse-temurin:21-jre
WORKDIR /app
RUN useradd --system --uid 10001 app
COPY --from=build /src/build/libs/*.jar app.jar
# Shown at /actuator/info in the prod profile; CI passes the commit.
ARG GIT_SHA=dev
ENV GIT_SHA=${GIT_SHA}
# Heap follows the container limit (api 640 MB, worker 400 MB; deploy-cicd 5.2). Exit on OOM so Docker restarts it
# instead of a half-dead JVM. JAVA_OPTS can add more without rebuilding.
ENV JAVA_TOOL_OPTIONS="-XX:MaxRAMPercentage=60 -XX:+ExitOnOutOfMemoryError -XX:+UseG1GC -Djava.io.tmpdir=/tmp"
USER 10001
EXPOSE 8080
ENTRYPOINT ["sh", "-c", "exec java $JAVA_OPTS -jar /app/app.jar"]
