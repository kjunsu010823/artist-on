# CI deploy role (ADR-015, deploy-cicd 5.5): push images, run the deploy on the node through SSM, record the SHA.
# Trusted by GitLab OIDC for master only when enable_oidc, otherwise by the named IAM principal (Q4 default: a
# least-privilege key on the local runner, created by a person and deleted on the last day).

variable "name" { type = string }
variable "permissions_boundary" {
  description = "bootstrap boundary ARN; new roles must carry it (ADR-019 6)"
  type        = string
  default     = null
}
variable "ssm_prefix" { type = string }
variable "ecr_repository_arns" { type = list(string) }
variable "artifact_bucket_arn" { type = string }
variable "enable_oidc" {
  type    = bool
  default = false
}
variable "gitlab_host" {
  type    = string
  default = "lab.ssafy.com"
}
variable "gitlab_project_path" {
  type    = string
  default = "kjunsu010823/final_project"
}
variable "trusted_principal_arns" {
  type    = list(string)
  default = []
}

data "aws_caller_identity" "current" {}
data "aws_region" "current" {}

resource "aws_iam_openid_connect_provider" "gitlab" {
  count          = var.enable_oidc ? 1 : 0
  url            = "https://${var.gitlab_host}"
  client_id_list = ["sts.amazonaws.com"]
}

data "aws_iam_policy_document" "trust" {
  dynamic "statement" {
    for_each = var.enable_oidc ? [1] : []
    content {
      actions = ["sts:AssumeRoleWithWebIdentity"]
      principals {
        type        = "Federated"
        identifiers = [aws_iam_openid_connect_provider.gitlab[0].arn]
      }
      condition {
        test     = "StringEquals"
        variable = "${var.gitlab_host}:sub"
        values   = ["project_path:${var.gitlab_project_path}:ref_type:branch:ref:master"]
      }
    }
  }
  dynamic "statement" {
    for_each = length(var.trusted_principal_arns) > 0 ? [1] : []
    content {
      actions = ["sts:AssumeRole"]
      principals {
        type        = "AWS"
        identifiers = var.trusted_principal_arns
      }
    }
  }
  # Without OIDC or a principal the role is unusable rather than open: trust only this account's root with MFA.
  dynamic "statement" {
    for_each = !var.enable_oidc && length(var.trusted_principal_arns) == 0 ? [1] : []
    content {
      actions = ["sts:AssumeRole"]
      principals {
        type        = "AWS"
        identifiers = ["arn:aws:iam::${data.aws_caller_identity.current.account_id}:root"]
      }
      condition {
        test     = "Bool"
        variable = "aws:MultiFactorAuthPresent"
        values   = ["true"]
      }
    }
  }
}

resource "aws_iam_role" "deploy" {
  name                 = "${var.name}-ci-deploy"
  permissions_boundary = var.permissions_boundary
  assume_role_policy   = data.aws_iam_policy_document.trust.json
  max_session_duration = 3600
}

data "aws_iam_policy_document" "deploy" {
  statement {
    sid       = "EcrPush"
    actions   = ["ecr:BatchCheckLayerAvailability", "ecr:InitiateLayerUpload", "ecr:UploadLayerPart", "ecr:CompleteLayerUpload", "ecr:PutImage", "ecr:BatchGetImage", "ecr:DescribeImages"]
    resources = var.ecr_repository_arns
  }
  statement {
    sid       = "EcrLogin"
    actions   = ["ecr:GetAuthorizationToken"]
    resources = ["*"]
  }
  statement {
    sid       = "Bundles"
    actions   = ["s3:PutObject"]
    resources = ["${var.artifact_bucket_arn}/deploy/*"]
  }
  statement {
    sid       = "RunOnTaggedNodes"
    actions   = ["ssm:SendCommand"]
    resources = ["arn:aws:ec2:${data.aws_region.current.region}:${data.aws_caller_identity.current.account_id}:instance/*"]
    condition {
      test     = "StringEquals"
      variable = "ssm:resourceTag/Project"
      values   = ["musictycoon"]
    }
  }
  statement {
    sid       = "RunShellDocument"
    actions   = ["ssm:SendCommand"]
    resources = ["arn:aws:ssm:${data.aws_region.current.region}::document/AWS-RunShellScript"]
  }
  statement {
    sid       = "ReadResults"
    actions   = ["ssm:GetCommandInvocation", "ec2:DescribeInstances"]
    resources = ["*"]
  }
  statement {
    sid       = "Params"
    actions   = ["ssm:GetParameter", "ssm:PutParameter"]
    resources = ["arn:aws:ssm:${data.aws_region.current.region}:${data.aws_caller_identity.current.account_id}:parameter${var.ssm_prefix}/*"]
  }
}

resource "aws_iam_role_policy" "deploy" {
  name   = "deploy"
  role   = aws_iam_role.deploy.id
  policy = data.aws_iam_policy_document.deploy.json
}

output "deploy_role_arn" { value = aws_iam_role.deploy.arn }
