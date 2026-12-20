#!/usr/bin/env bash
# Shared by ci/deploy.sh and ci/verify.sh: run a shell script on the app node through SSM Run Command
# (no SSH, no open port; ADR-006, ADR-016). Source it: `. ci/ssm.sh`.
SSM_PREFIX=${SSM_PREFIX:-/musictycoon/test}
AWS_REGION=${AWS_REGION:-ap-northeast-2}; export AWS_REGION

ssm_param() { aws ssm get-parameter --name "$SSM_PREFIX/$1" --query Parameter.Value --output text; }

app_instance() { # the running app node (ASG of one, tag Role=app)
  aws ec2 describe-instances --filters "Name=tag:Project,Values=musictycoon" "Name=tag:Role,Values=app" \
    "Name=instance-state-name,Values=running" --query 'Reservations[].Instances[].InstanceId' --output text | awk '{print $1}'
}

ssm_run() { # ssm_run TIMEOUT_SECONDS SCRIPT -> prints the node's stdout, returns its exit status
  local timeout=$1 script=$2 id cmd status
  id=$(app_instance); [[ -n $id ]] || { echo "no running app node" >&2; return 1; }
  cmd=$(aws ssm send-command --instance-ids "$id" --document-name AWS-RunShellScript \
    --timeout-seconds "$timeout" --parameters "$(python3 -c 'import json,sys; print(json.dumps({"commands":[sys.argv[1]],"executionTimeout":[sys.argv[2]]}))' "$script" "$timeout")" \
    --query Command.CommandId --output text)
  for _ in $(seq 1 $((timeout / 5 + 6))); do
    status=$(aws ssm get-command-invocation --command-id "$cmd" --instance-id "$id" --query Status --output text 2>/dev/null || echo Pending)
    case $status in Success|Failed|Cancelled|TimedOut) break ;; esac
    sleep 5
  done
  aws ssm get-command-invocation --command-id "$cmd" --instance-id "$id" --query StandardOutputContent --output text
  aws ssm get-command-invocation --command-id "$cmd" --instance-id "$id" --query StandardErrorContent --output text >&2
  [[ $status == Success ]]
}
