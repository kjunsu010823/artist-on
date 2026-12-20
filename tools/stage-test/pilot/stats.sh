#!/bin/bash
# sample CPU/mem of the bench containers every 2 s into stats.csv until killed
while true; do docker stats --no-stream --format '{{.Name}},{{.CPUPerc}},{{.MemUsage}}' mtbench-api-1 mtbench-db-1 | sed "s/^/$(date +%s),/"; sleep 1; done
