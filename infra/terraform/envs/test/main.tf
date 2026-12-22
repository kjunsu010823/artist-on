# Test environment (deploy-cicd 2.2, 5): one region, two AZs, one app node, RDS, everything tagged.
# Apply only after H1 (deploy-automation 4): plan -> policy/check.py -> cost model -> a person says go.

locals {
  name       = "mt-test"
  ssm_prefix = "/musictycoon/test"
}

module "network" {
  source        = "../../modules/network"
  name          = local.name
  cidr          = "10.20.0.0/16"
  azs           = ["ap-northeast-2a", "ap-northeast-2c"]
  public_cidrs  = ["10.20.1.0/24", "10.20.2.0/24"]
  private_cidrs = ["10.20.11.0/24", "10.20.12.0/24"]
}

module "registry" {
  source = "../../modules/registry"
  name   = local.name
}

module "compute" {
  permissions_boundary = var.permissions_boundary_arn
  source               = "../../modules/compute"
  name                 = local.name
  vpc_id               = module.network.vpc_id
  subnet_ids           = module.network.public_subnet_ids
  instance_types       = var.app_instance_types
  spot                 = var.app_spot
  desired              = var.app_desired
  ssm_prefix           = local.ssm_prefix
  artifact_bucket      = module.registry.bucket
  artifact_bucket_arn  = module.registry.bucket_arn
  ecr_repository_arns  = module.registry.repository_arns
  duckdns_subdomain    = var.duckdns_subdomain
}

module "ai_node" {
  permissions_boundary  = var.permissions_boundary_arn
  source                = "../../modules/ai_node"
  name                  = local.name
  vpc_id                = module.network.vpc_id
  subnet_id             = module.network.public_subnet_ids[0]
  app_security_group_id = module.compute.security_group_id
  ssm_prefix            = local.ssm_prefix
  ecr_repository_arns   = module.registry.repository_arns
  desired               = var.ai_desired
}

module "database" {
  source                    = "../../modules/database"
  name                      = local.name
  vpc_id                    = module.network.vpc_id
  subnet_ids                = module.network.private_subnet_ids
  client_security_group_ids = [module.compute.security_group_id, module.ai_node.security_group_id]
  ssm_prefix                = local.ssm_prefix
  deletion_protection       = var.db_deletion_protection
  backup_retention_days     = var.db_backup_retention_days
}

module "ci" {
  permissions_boundary   = var.permissions_boundary_arn
  source                 = "../../modules/ci"
  name                   = local.name
  ssm_prefix             = local.ssm_prefix
  ecr_repository_arns    = module.registry.repository_arns
  artifact_bucket_arn    = module.registry.bucket_arn
  enable_oidc            = var.enable_oidc
  trusted_principal_arns = var.ci_principal_arns
}

module "observability" {
  source        = "../../modules/observability"
  name          = local.name
  alert_email   = var.alert_email
  asg_name      = module.compute.asg_name
  db_identifier = module.database.identifier
}

module "guardrails" {
  permissions_boundary = var.permissions_boundary_arn
  source               = "../../modules/guardrails"
  providers            = { aws = aws, aws.us_east_1 = aws.us_east_1 }
  name                 = local.name
  alert_email          = var.alert_email
  alert_topic_arn      = module.observability.topic_arn
  db_identifier        = module.database.identifier
  anomaly_monitor_arn  = var.anomaly_monitor_arn
}

# ---- configuration the node turns into deploy/.env (names under app/ are the .env keys, deploy.sh write_env) ----
resource "random_password" "app_db" {
  length  = 32
  special = false
}
resource "random_password" "jwt" {
  length  = 48
  special = false
}
resource "random_password" "metrics" {
  length  = 40
  special = false
}
resource "random_password" "ai_internal" {
  length  = 40
  special = false
}
resource "random_password" "admin_bootstrap" {
  length  = 24
  special = false
}

# A person puts the operator IP range here first (A0 item 6); the plan fails clearly when it is missing.
data "aws_ssm_parameter" "admin_allow" {
  name = "${local.ssm_prefix}/edge/admin_allow"
}

locals {
  app_plain = {
    API_IMAGE                      = "${module.registry.registry}/musictycoon-api"
    ADMIN_IMAGE                    = "${module.registry.registry}/musictycoon-admin"
    DOMAIN                         = "${var.duckdns_subdomain}.duckdns.org"
    MUSIC_TYCOON_DB_HOST           = module.database.endpoint
    MUSIC_TYCOON_DB_NAME           = "music_tycoon"
    MUSIC_TYCOON_DB_USER           = "music_tycoon"
    MUSIC_TYCOON_AI_URL            = "http://${module.ai_node.private_ip}:8765"
    MUSIC_TYCOON_API_DOCS          = "false"
    MUSIC_TYCOON_DEV_FIXTURES      = "false"
    MUSIC_TYCOON_GOOGLE_CLIENT_IDS = var.google_client_ids
  }
  app_secret = {
    MUSIC_TYCOON_DB_PASSWORD              = random_password.app_db.result
    MUSIC_TYCOON_JWT_SECRET               = random_password.jwt.result
    MUSIC_TYCOON_METRICS_TOKEN            = random_password.metrics.result
    MUSIC_TYCOON_AI_INTERNAL_TOKEN        = random_password.ai_internal.result
    MUSIC_TYCOON_ADMIN_BOOTSTRAP_PASSWORD = random_password.admin_bootstrap.result
  }
}

resource "aws_ssm_parameter" "app_plain" {
  for_each = local.app_plain
  name     = "${local.ssm_prefix}/app/${each.key}"
  type     = "String"
  value    = each.value == "" ? " " : each.value # SSM refuses empty values; a blank reads as off
}

resource "aws_ssm_parameter" "app_secret" {
  for_each = local.app_secret
  name     = "${local.ssm_prefix}/app/${each.key}"
  type     = "SecureString"
  value    = each.value
}

resource "aws_ssm_parameter" "admin_allow" {
  name  = "${local.ssm_prefix}/app/ADMIN_ALLOW"
  type  = "String"
  value = data.aws_ssm_parameter.admin_allow.value
}

resource "aws_ssm_parameter" "ai_internal" {
  name  = "${local.ssm_prefix}/ai/INTERNAL_TOKEN" # aimanager Settings.internal_token (no env prefix)
  type  = "SecureString"
  value = random_password.ai_internal.result
}

resource "aws_ssm_parameter" "infra" {
  for_each = {
    artifact_bucket   = module.registry.bucket
    ecr_registry      = module.registry.registry
    db_subnet_group   = module.database.subnet_group
    db_security_group = module.database.security_group_id
  }
  name  = "${local.ssm_prefix}/infra/${each.key}"
  type  = "String"
  value = each.value
}
