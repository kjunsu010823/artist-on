# Data (ADR-004, deploy-cicd 5.3): RDS MySQL 8.4, db.t4g.micro, single AZ, private subnets only, TLS required,
# 7-day automatic backups (PITR), deletion protection. The master password is generated here and kept in SSM
# (SecureString); the application account is created by deploy/bin/bootstrap.sh with its own password.

variable "name" { type = string }
variable "vpc_id" { type = string }
variable "subnet_ids" { type = list(string) }
variable "client_security_group_ids" { type = list(string) }
variable "instance_class" {
  type    = string
  default = "db.t4g.micro"
}
variable "ssm_prefix" { type = string }
variable "backup_retention_days" {
  description = "7 = PITR week (ADR-004). AWS Free plan accounts accept at most 1."
  type        = number
  default     = 7
}
variable "deletion_protection" {
  type    = bool
  default = true
}

resource "aws_security_group" "db" {
  name        = "${var.name}-db"
  description = "MySQL from the app and AI nodes only"
  vpc_id      = var.vpc_id
  tags        = { Name = "${var.name}-db" }
}

resource "aws_vpc_security_group_ingress_rule" "mysql" {
  # count, not for_each: the ids are unknown until the client groups exist (first apply), the list length is not.
  count                        = length(var.client_security_group_ids)
  security_group_id            = aws_security_group.db.id
  referenced_security_group_id = var.client_security_group_ids[count.index]
  ip_protocol                  = "tcp"
  from_port                    = 3306
  to_port                      = 3306
}

resource "aws_db_subnet_group" "this" {
  name       = "${var.name}-db"
  subnet_ids = var.subnet_ids
}

resource "aws_db_parameter_group" "this" {
  name   = "${var.name}-mysql84"
  family = "mysql8.4"
  parameter {
    name  = "require_secure_transport"
    value = "1"
  }
  parameter {
    name         = "performance_schema"
    value        = "1"
    apply_method = "pending-reboot"
  }
  parameter {
    name  = "slow_query_log"
    value = "1"
  }
  parameter {
    name  = "long_query_time"
    value = "0.2"
  }
}

resource "random_password" "master" {
  length  = 32
  special = false
}

resource "aws_db_instance" "this" {
  identifier                   = "${var.name}-db"
  engine                       = "mysql"
  engine_version               = "8.4"
  instance_class               = var.instance_class
  allocated_storage            = 20
  max_allocated_storage        = 30
  storage_type                 = "gp3"
  storage_encrypted            = true
  db_name                      = "music_tycoon"
  username                     = "mtadmin"
  password                     = random_password.master.result
  db_subnet_group_name         = aws_db_subnet_group.this.name
  vpc_security_group_ids       = [aws_security_group.db.id]
  parameter_group_name         = aws_db_parameter_group.this.name
  publicly_accessible          = false
  multi_az                     = false
  backup_retention_period      = var.backup_retention_days
  backup_window                = "18:00-18:30" # 03:00 KST
  maintenance_window           = "sun:19:00-sun:19:30"
  auto_minor_version_upgrade   = true
  deletion_protection          = var.deletion_protection
  skip_final_snapshot          = false
  final_snapshot_identifier    = "${var.name}-db-final"
  copy_tags_to_snapshot        = true
  performance_insights_enabled = false # not free on t4g.micro in all regions; slow log + Prometheus instead
}

resource "aws_ssm_parameter" "master_user" {
  name  = "${var.ssm_prefix}/db/master_user"
  type  = "String"
  value = aws_db_instance.this.username
}

resource "aws_ssm_parameter" "master_password" {
  name  = "${var.ssm_prefix}/db/master_password"
  type  = "SecureString"
  value = random_password.master.result
}

output "endpoint" { value = aws_db_instance.this.address }
output "identifier" { value = aws_db_instance.this.identifier }
output "arn" { value = aws_db_instance.this.arn }
output "security_group_id" { value = aws_security_group.db.id }
output "subnet_group" { value = aws_db_subnet_group.this.name }
