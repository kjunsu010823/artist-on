# Bootstrap (ADR-017, ADR-019 6, deploy-automation A0 item 3). Applied once by a person: this apply is H1.
# Makes the state bucket (versioned, private, encrypted) and the automatic runner's role with a permission boundary
# that refuses expensive or out-of-scope resources even if a plan or a script goes wrong.
# Local state on purpose (it creates the remote one). Keep terraform.tfstate of this folder out of git.

terraform {
  required_version = ">= 1.10"
  required_providers {
    aws = {
      source  = "hashicorp/aws"
      version = "~> 6.0"
    }
    random = {
      source  = "hashicorp/random"
      version = "~> 3.6"
    }
  }
}

variable "expires" { type = string }
variable "runner_principal_arns" {
  description = "Who may assume the runner role (the person's IAM user, or the local runner's user)."
  type        = list(string)
}

provider "aws" {
  region = "ap-northeast-2"
  default_tags {
    tags = { Project = "musictycoon", Env = "test", Owner = "junsu", Expires = var.expires, ManagedBy = "terraform" }
  }
}

data "aws_caller_identity" "current" {}

resource "random_id" "state" {
  byte_length = 4
}

resource "aws_s3_bucket" "state" {
  bucket        = "mt-test-tfstate-${random_id.state.hex}"
  force_destroy = false # the last thing removed at teardown, by a person
}

resource "aws_s3_bucket_versioning" "state" {
  bucket = aws_s3_bucket.state.id
  versioning_configuration { status = "Enabled" }
}

resource "aws_s3_bucket_server_side_encryption_configuration" "state" {
  bucket = aws_s3_bucket.state.id
  rule {
    apply_server_side_encryption_by_default { sse_algorithm = "AES256" }
  }
}

resource "aws_s3_bucket_public_access_block" "state" {
  bucket                  = aws_s3_bucket.state.id
  block_public_acls       = true
  block_public_policy     = true
  ignore_public_acls      = true
  restrict_public_buckets = true
}

locals {
  ec2_allowed = ["t4g.small", "t4g.medium", "m6g.medium", "m7g.medium", "c7g.large", "m7g.large", "t4g.large"]
  rds_allowed = ["db.t4g.micro", "db.t4g.small"]
}

# The boundary: the most the runner (and any role it creates for the nodes) can ever do.
data "aws_iam_policy_document" "boundary" {
  statement {
    sid       = "Everything"
    actions   = ["*"]
    resources = ["*"]
  }
  statement {
    sid       = "OnlyAllowedInstanceTypes"
    effect    = "Deny"
    actions   = ["ec2:RunInstances", "ec2:CreateFleet", "ec2:RequestSpotInstances", "ec2:ModifyInstanceAttribute"]
    resources = ["arn:aws:ec2:*:*:instance/*"]
    condition {
      test     = "ForAnyValue:StringNotEquals"
      variable = "ec2:InstanceType"
      values   = local.ec2_allowed
    }
  }
  statement {
    sid       = "OnlyAllowedDatabaseClasses"
    effect    = "Deny"
    actions   = ["rds:CreateDBInstance", "rds:ModifyDBInstance", "rds:RestoreDBInstanceFromDBSnapshot", "rds:RestoreDBInstanceToPointInTime"]
    resources = ["*"]
    condition {
      test     = "StringNotEquals"
      variable = "rds:DatabaseClass"
      values   = local.rds_allowed
    }
  }
  statement {
    sid    = "NoExpensiveNetworkingOrClusters"
    effect = "Deny"
    actions = [
      "ec2:CreateNatGateway", "ec2:CreateClientVpnEndpoint", "ec2:CreateTransitGateway",
      "elasticloadbalancing:CreateLoadBalancer", "eks:CreateCluster", "rds:CreateDBCluster",
      "elasticache:CreateCacheCluster", "elasticache:CreateReplicationGroup", "redshift:CreateCluster",
      "sagemaker:CreateEndpoint", "sagemaker:CreateNotebookInstance",
    ]
    resources = ["*"]
  }
  statement {
    sid       = "NoBillingOrAccountChanges"
    effect    = "Deny"
    actions   = ["account:*", "billing:*", "payments:*", "tax:*", "aws-portal:Modify*", "organizations:*", "iam:CreateUser", "iam:CreateAccessKey", "iam:CreateLoginProfile"]
    resources = ["*"]
  }
  statement {
    sid       = "KeepTheBoundary"
    effect    = "Deny"
    actions   = ["iam:DeleteRolePermissionsBoundary", "iam:DeletePolicy", "iam:CreatePolicyVersion", "iam:SetDefaultPolicyVersion"]
    resources = ["arn:aws:iam::${data.aws_caller_identity.current.account_id}:policy/mt-test-boundary"]
  }
  statement {
    sid       = "NewRolesCarryTheBoundary"
    effect    = "Deny"
    actions   = ["iam:CreateRole", "iam:PutRolePermissionsBoundary"]
    resources = ["*"]
    condition {
      test     = "StringNotEquals"
      variable = "iam:PermissionsBoundary"
      values   = ["arn:aws:iam::${data.aws_caller_identity.current.account_id}:policy/mt-test-boundary"]
    }
  }
}

resource "aws_iam_policy" "boundary" {
  name   = "mt-test-boundary"
  policy = data.aws_iam_policy_document.boundary.json
}

data "aws_iam_policy_document" "runner_trust" {
  statement {
    actions = ["sts:AssumeRole"]
    principals {
      type        = "AWS"
      identifiers = var.runner_principal_arns
    }
  }
}

resource "aws_iam_role" "runner" {
  name                 = "mt-test-runner"
  assume_role_policy   = data.aws_iam_policy_document.runner_trust.json
  permissions_boundary = aws_iam_policy.boundary.arn
  max_session_duration = 14400
}

resource "aws_iam_role_policy_attachment" "runner_admin" {
  role       = aws_iam_role.runner.name
  policy_arn = "arn:aws:iam::aws:policy/AdministratorAccess" # cut down by the boundary above
}

output "state_bucket" { value = aws_s3_bucket.state.bucket }
output "runner_role_arn" { value = aws_iam_role.runner.arn }
output "boundary_arn" { value = aws_iam_policy.boundary.arn }
