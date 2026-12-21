#!/usr/bin/env bash
# CC-07 helper: TcpExt ListenOverflows and ListenDrops inside the live api and caddy containers (each has its own
# network namespace). Prints "<service> <overflows> <drops>".
QA=$(cd "$(dirname "$0")" && pwd)
color=$(sed -n 's/^COLOR=//p' "$QA/../../deploy/state/images.env")
for svc in "api-$color" caddy; do
  "$QA/stack.sh" dc exec -T "$svc" cat /proc/net/netstat 2>/dev/null | awk -v s="$svc" '
    /^TcpExt:/ { if (!h) { for (i = 1; i <= NF; i++) n[i] = $i; h = 1 } else { for (i = 1; i <= NF; i++) v[n[i]] = $i } }
    END { print s, v["ListenOverflows"] + 0, v["ListenDrops"] + 0 }'
done
