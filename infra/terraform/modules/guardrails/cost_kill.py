"""Emergency stop (ADR-019): scale every Project=musictycoon ASG to 0, stop the database, tell the team.

Triggered by Budgets (100 % actual) or the EstimatedCharges alarm through SNS. Data is kept: the RDS instance is
stopped, not deleted (AWS starts a stopped instance again after 7 days; the runner re-stops it or resumes with
approval). DRY_RUN=1 only reports what it would do (T-$5 drill).
"""
import json
import os

import boto3

PROJECT = "musictycoon"


def _tagged_groups(asg):
    groups = []
    for page in asg.get_paginator("describe_auto_scaling_groups").paginate():
        for g in page["AutoScalingGroups"]:
            tags = {t["Key"]: t["Value"] for t in g.get("Tags", [])}
            if tags.get("Project") == PROJECT:
                groups.append(g)
    return groups


def handler(event, context):
    dry = os.environ.get("DRY_RUN") == "1"
    asg = boto3.client("autoscaling")
    rds = boto3.client("rds")
    sns = boto3.client("sns")
    done = []
    for g in _tagged_groups(asg):
        if g["DesiredCapacity"] or g["MinSize"]:
            if not dry:
                asg.update_auto_scaling_group(AutoScalingGroupName=g["AutoScalingGroupName"], MinSize=0, DesiredCapacity=0)
            done.append(f"asg {g['AutoScalingGroupName']} -> 0")
    db = os.environ["DB_IDENTIFIER"]
    try:
        if not dry:
            rds.stop_db_instance(DBInstanceIdentifier=db)
        done.append(f"rds {db} stopped")
    except rds.exceptions.InvalidDBInstanceStateFault:
        done.append(f"rds {db} already stopping or stopped")
    message = {"emergency_stop": not dry, "dry_run": dry, "actions": done,
               "trigger": (event.get("Records") or [{}])[0].get("Sns", {}).get("Subject", "manual")}
    sns.publish(TopicArn=os.environ["ALERT_TOPIC"], Subject="musictycoon emergency stop" + (" (dry run)" if dry else ""),
                Message=json.dumps(message, ensure_ascii=False, indent=2))
    return message
