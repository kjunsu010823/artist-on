# Cost guardrails (ADR-019): Budgets $19/month with mail at 50/80/100 % actual and 100 % forecast, anomaly detection,
# and an automatic emergency stop at 100 %: Budgets -> SNS -> Lambda scales the tagged ASGs to 0 and stops RDS.
# EstimatedCharges (us-east-1, updated several times a day) triggers the same Lambda at $17 as a faster backstop.
# Data is kept; resuming is ci/resume.sh with a person's approval (H2).

terraform {
  required_providers {
    aws = {
      source                = "hashicorp/aws"
      configuration_aliases = [aws.us_east_1]
    }
  }
}

variable "name" { type = string }
variable "permissions_boundary" {
  description = "bootstrap boundary ARN; new roles must carry it (ADR-019 6)"
  type        = string
  default     = null
}
variable "budget_usd" {
  type    = number
  default = 19
}
variable "estimated_charges_usd" {
  type    = number
  default = 17
}
variable "alert_email" { type = string }
variable "alert_topic_arn" { type = string }
variable "anomaly_monitor_arn" {
  description = "Use this existing SERVICE monitor (new accounts get Default-Services-Monitor; only one is allowed). Empty: create one."
  type        = string
  default     = ""
}
variable "db_identifier" { type = string }

data "aws_caller_identity" "current" {}
data "aws_region" "current" {}

resource "aws_sns_topic" "cost" {
  name = "${var.name}-cost-kill"
}

data "aws_iam_policy_document" "cost_topic" {
  statement {
    actions   = ["sns:Publish"]
    resources = [aws_sns_topic.cost.arn]
    principals {
      type        = "Service"
      identifiers = ["budgets.amazonaws.com"]
    }
  }
}

resource "aws_sns_topic_policy" "cost" {
  arn    = aws_sns_topic.cost.arn
  policy = data.aws_iam_policy_document.cost_topic.json
}

resource "aws_budgets_budget" "monthly" {
  name         = "${var.name}-monthly"
  budget_type  = "COST"
  limit_amount = tostring(var.budget_usd)
  limit_unit   = "USD"
  time_unit    = "MONTHLY"

  dynamic "notification" {
    for_each = [
      { percent = 50, kind = "ACTUAL" },
      { percent = 80, kind = "ACTUAL" },
      { percent = 100, kind = "FORECASTED" },
    ]
    content {
      comparison_operator        = "GREATER_THAN"
      threshold                  = notification.value.percent
      threshold_type             = "PERCENTAGE"
      notification_type          = notification.value.kind
      subscriber_email_addresses = var.alert_email == "" ? [] : [var.alert_email]
      subscriber_sns_topic_arns  = [var.alert_topic_arn]
    }
  }
  notification { # 100 % actual: the emergency stop
    comparison_operator        = "GREATER_THAN"
    threshold                  = 100
    threshold_type             = "PERCENTAGE"
    notification_type          = "ACTUAL"
    subscriber_email_addresses = var.alert_email == "" ? [] : [var.alert_email]
    subscriber_sns_topic_arns  = [aws_sns_topic.cost.arn]
  }
}

resource "aws_ce_anomaly_monitor" "services" {
  count             = var.anomaly_monitor_arn == "" ? 1 : 0
  name              = "${var.name}-services"
  monitor_type      = "DIMENSIONAL"
  monitor_dimension = "SERVICE"
}

resource "aws_ce_anomaly_subscription" "mail" {
  count            = var.alert_email == "" ? 0 : 1
  name             = "${var.name}-anomalies"
  frequency        = "DAILY"
  monitor_arn_list = [var.anomaly_monitor_arn != "" ? var.anomaly_monitor_arn : aws_ce_anomaly_monitor.services[0].arn]
  subscriber {
    type    = "EMAIL"
    address = var.alert_email
  }
  threshold_expression {
    dimension {
      key           = "ANOMALY_TOTAL_IMPACT_ABSOLUTE"
      match_options = ["GREATER_THAN_OR_EQUAL"]
      values        = ["2"]
    }
  }
}

# ---- emergency stop ----
data "archive_file" "kill" {
  type        = "zip"
  output_path = "${path.module}/.build/cost_kill.zip"
  source {
    filename = "cost_kill.py"
    content  = file("${path.module}/cost_kill.py")
  }
}

data "aws_iam_policy_document" "assume_lambda" {
  statement {
    actions = ["sts:AssumeRole"]
    principals {
      type        = "Service"
      identifiers = ["lambda.amazonaws.com"]
    }
  }
}

resource "aws_iam_role" "kill" {
  name                 = "${var.name}-cost-kill"
  permissions_boundary = var.permissions_boundary
  assume_role_policy   = data.aws_iam_policy_document.assume_lambda.json
}

data "aws_iam_policy_document" "kill" {
  statement {
    sid       = "ScaleTaggedGroupsToZero"
    actions   = ["autoscaling:UpdateAutoScalingGroup"]
    resources = ["*"]
    condition {
      test     = "StringEquals"
      variable = "autoscaling:ResourceTag/Project"
      values   = ["musictycoon"]
    }
  }
  statement {
    sid       = "Find"
    actions   = ["autoscaling:DescribeAutoScalingGroups"]
    resources = ["*"]
  }
  statement {
    sid       = "StopDatabase"
    actions   = ["rds:StopDBInstance"]
    resources = ["arn:aws:rds:${data.aws_region.current.region}:${data.aws_caller_identity.current.account_id}:db:${var.db_identifier}"]
  }
  statement {
    sid       = "Tell"
    actions   = ["sns:Publish"]
    resources = [var.alert_topic_arn]
  }
  statement {
    sid       = "Logs"
    actions   = ["logs:CreateLogGroup", "logs:CreateLogStream", "logs:PutLogEvents"]
    resources = ["arn:aws:logs:*:${data.aws_caller_identity.current.account_id}:*"]
  }
}

resource "aws_iam_role_policy" "kill" {
  name   = "cost-kill"
  role   = aws_iam_role.kill.id
  policy = data.aws_iam_policy_document.kill.json
}

resource "aws_lambda_function" "kill" {
  function_name    = "${var.name}-cost-kill"
  role             = aws_iam_role.kill.arn
  runtime          = "python3.13"
  handler          = "cost_kill.handler"
  filename         = data.archive_file.kill.output_path
  source_code_hash = data.archive_file.kill.output_base64sha256
  architectures    = ["arm64"]
  timeout          = 60
  memory_size      = 128
  environment {
    variables = {
      DB_IDENTIFIER = var.db_identifier
      ALERT_TOPIC   = var.alert_topic_arn
      DRY_RUN       = "0"
    }
  }
}

resource "aws_cloudwatch_log_group" "kill" {
  name              = "/aws/lambda/${aws_lambda_function.kill.function_name}"
  retention_in_days = 14
}

resource "aws_lambda_permission" "from_cost_topic" {
  statement_id  = "budgets"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.kill.function_name
  principal     = "sns.amazonaws.com"
  source_arn    = aws_sns_topic.cost.arn
}

resource "aws_sns_topic_subscription" "kill" {
  topic_arn = aws_sns_topic.cost.arn
  protocol  = "lambda"
  endpoint  = aws_lambda_function.kill.arn
}

# Billing metrics live only in us-east-1 (needs "Receive Billing Alerts" on, A0 item 2).
resource "aws_sns_topic" "billing" {
  provider = aws.us_east_1
  name     = "${var.name}-billing"
}

resource "aws_cloudwatch_metric_alarm" "estimated_charges" {
  provider            = aws.us_east_1
  alarm_name          = "${var.name}-estimated-charges"
  alarm_description   = "Estimated charges reached $${var.estimated_charges_usd}: emergency stop (ADR-019)"
  namespace           = "AWS/Billing"
  metric_name         = "EstimatedCharges"
  dimensions          = { Currency = "USD" }
  statistic           = "Maximum"
  period              = 21600
  evaluation_periods  = 1
  threshold           = var.estimated_charges_usd
  comparison_operator = "GreaterThanOrEqualToThreshold"
  alarm_actions       = [aws_sns_topic.billing.arn]
}

resource "aws_lambda_permission" "from_billing_topic" {
  statement_id  = "billing"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.kill.function_name
  principal     = "sns.amazonaws.com"
  source_arn    = aws_sns_topic.billing.arn
}

resource "aws_sns_topic_subscription" "billing_kill" {
  provider  = aws.us_east_1
  topic_arn = aws_sns_topic.billing.arn
  protocol  = "lambda"
  endpoint  = aws_lambda_function.kill.arn
}

output "kill_function" { value = aws_lambda_function.kill.function_name }
