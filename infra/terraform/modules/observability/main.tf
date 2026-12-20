# Free alarms (ADR-018, deploy-cicd 8): no CloudWatch Logs, no custom metrics; Prometheus on the node does the rest.

variable "name" { type = string }
variable "alert_email" { type = string }
variable "asg_name" { type = string }
variable "db_identifier" { type = string }

resource "aws_sns_topic" "alerts" {
  name = "${var.name}-alerts"
}

resource "aws_sns_topic_subscription" "email" {
  count     = var.alert_email == "" ? 0 : 1
  topic_arn = aws_sns_topic.alerts.arn
  protocol  = "email"
  endpoint  = var.alert_email
}

locals {
  alarms = {
    app-credits-low = {
      namespace = "AWS/EC2", metric = "CPUCreditBalance", stat = "Average", op = "LessThanThreshold", threshold = 30,
      periods   = 3, dims = { AutoScalingGroupName = var.asg_name },
      text      = "App node CPU credits nearly gone: unlimited mode keeps speed but costs extra (deploy-cicd 8)"
    }
    app-status-failed = {
      namespace = "AWS/EC2", metric = "StatusCheckFailed", stat = "Maximum", op = "GreaterThanOrEqualToThreshold", threshold = 1,
      periods   = 2, dims = { AutoScalingGroupName = var.asg_name }, text = "App node failed its status check"
    }
    db-cpu-high = {
      namespace = "AWS/RDS", metric = "CPUUtilization", stat = "Average", op = "GreaterThanThreshold", threshold = 80,
      periods   = 3, dims = { DBInstanceIdentifier = var.db_identifier }, text = "RDS CPU above 80 % for 15 minutes"
    }
    db-credits-low = {
      namespace = "AWS/RDS", metric = "CPUCreditBalance", stat = "Average", op = "LessThanThreshold", threshold = 20,
      periods   = 3, dims = { DBInstanceIdentifier = var.db_identifier }, text = "RDS CPU credits nearly gone"
    }
    db-storage-low = {
      namespace = "AWS/RDS", metric = "FreeStorageSpace", stat = "Minimum", op = "LessThanThreshold", threshold = 2147483648,
      periods   = 1, dims = { DBInstanceIdentifier = var.db_identifier }, text = "RDS free storage under 2 GB"
    }
  }
}

resource "aws_cloudwatch_metric_alarm" "this" {
  for_each            = local.alarms
  alarm_name          = "${var.name}-${each.key}"
  alarm_description   = each.value.text
  namespace           = each.value.namespace
  metric_name         = each.value.metric
  statistic           = each.value.stat
  comparison_operator = each.value.op
  threshold           = each.value.threshold
  period              = 300
  evaluation_periods  = each.value.periods
  dimensions          = each.value.dims
  treat_missing_data  = "notBreaching"
  alarm_actions       = [aws_sns_topic.alerts.arn]
  ok_actions          = [aws_sns_topic.alerts.arn]
}

output "topic_arn" { value = aws_sns_topic.alerts.arn }
