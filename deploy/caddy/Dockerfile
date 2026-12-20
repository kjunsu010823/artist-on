# Caddy with the rate_limit plugin (ADR-027: per-address limits on the public AI paths). Pinned versions.
FROM caddy:2.10-builder AS build
RUN xcaddy build --with github.com/mholt/caddy-ratelimit@v0.1.0

FROM caddy:2.10
COPY --from=build /usr/bin/caddy /usr/bin/caddy
