#!/usr/bin/env bash
# Packet loss on the client path only (NET-07, profile N7): what Toxiproxy cannot do, because it works on TCP streams.
#   netem.sh loss <percent>   drop that share of packets leaving Toxiproxy towards the clients (port 28089) and Caddy (8088)
#   netem.sh off              remove it
#   netem.sh show
# netem runs in Toxiproxy's network namespace from a throwaway container with NET_ADMIN. The database proxy (23306)
# shares that interface, so the filter keeps it out: only the edge path loses packets. TCP retransmits, so the client
# sees stalls and slow answers rather than errors.
set -Eeuo pipefail
TP=$(MSYS_NO_PATHCONV=1 docker ps --filter name=musictycoon-stage-toxiproxy --format '{{.Names}}' | head -1)
[[ -n $TP ]] || { echo "toxiproxy container not running" >&2; exit 1; }
tc() { MSYS_NO_PATHCONV=1 docker run --rm --net "container:$TP" --cap-add NET_ADMIN alpine:3.22 \
  sh -c "apk add -q iproute2-tc >/dev/null 2>&1; $1"; }

case ${1:-} in
  loss)
    pct=${2:?percent}
    tc "tc qdisc del dev eth0 root 2>/dev/null; \
        tc qdisc add dev eth0 root handle 1: prio && \
        tc qdisc add dev eth0 parent 1:3 handle 30: netem loss ${pct}% && \
        tc filter add dev eth0 protocol ip parent 1:0 prio 3 u32 match ip sport 28089 0xffff flowid 1:3 && \
        tc filter add dev eth0 protocol ip parent 1:0 prio 3 u32 match ip dport 8088 0xffff flowid 1:3 && \
        tc qdisc show dev eth0 | grep netem" ;;
  off) tc "tc qdisc del dev eth0 root 2>/dev/null; tc qdisc show dev eth0" ;;
  show) tc "tc qdisc show dev eth0; tc filter show dev eth0" ;;
  *) sed -n 2,5p "$0"; exit 2 ;;
esac
