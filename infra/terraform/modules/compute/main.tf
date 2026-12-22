# App node (ADR-003, deploy-cicd 5.2): one spot instance in an ASG (a lost spot node comes back by itself),
# Graviton t4g.medium with m6g/m7g.medium as fallbacks, unlimited credits, IMDSv2 only, no SSH (SSM only).
# On boot it takes the Elastic IP, points DuckDNS at it, installs Docker and deploys the SHA recorded in SSM.

variable "name" { type = string }
variable "permissions_boundary" {
  description = "bootstrap boundary ARN; new roles must carry it (ADR-019 6)"
  type        = string
  default     = null
}
variable "vpc_id" { type = string }
variable "subnet_ids" { type = list(string) }
variable "instance_types" {
  type    = list(string)
  default = ["t4g.medium", "m6g.medium", "m7g.medium"]
}
variable "spot" {
  description = "true = spot (ADR-003). false = on-demand, e.g. t4g.small inside its free trial (P-11)."
  type        = bool
  default     = true
}
variable "desired" {
  type    = number
  default = 1
}
variable "ssm_prefix" { type = string }
variable "artifact_bucket_arn" { type = string }
variable "artifact_bucket" { type = string }
variable "ecr_repository_arns" { type = list(string) }
variable "duckdns_subdomain" { type = string }
variable "compose_version" {
  type    = string
  default = "v2.29.7"
}

data "aws_ssm_parameter" "al2023_arm64" {
  name = "/aws/service/ami-amazon-linux-latest/al2023-ami-kernel-default-arm64"
}

resource "aws_security_group" "edge" {
  name        = "${var.name}-edge"
  description = "Players: 80 and 443 (TCP, UDP for HTTP/3). Nothing else from outside."
  vpc_id      = var.vpc_id
  tags        = { Name = "${var.name}-edge" }
}

resource "aws_vpc_security_group_ingress_rule" "web" {
  for_each          = { http = ["tcp", 80], https = ["tcp", 443], quic = ["udp", 443] }
  security_group_id = aws_security_group.edge.id
  cidr_ipv4         = "0.0.0.0/0"
  ip_protocol       = each.value[0]
  from_port         = each.value[1]
  to_port           = each.value[1]
}

resource "aws_vpc_security_group_egress_rule" "all" {
  security_group_id = aws_security_group.edge.id
  cidr_ipv4         = "0.0.0.0/0"
  ip_protocol       = "-1"
}

resource "aws_eip" "app" {
  domain = "vpc"
  tags   = { Name = "${var.name}-app" }
}

data "aws_iam_policy_document" "assume_ec2" {
  statement {
    actions = ["sts:AssumeRole"]
    principals {
      type        = "Service"
      identifiers = ["ec2.amazonaws.com"]
    }
  }
}

resource "aws_iam_role" "app" {
  name                 = "${var.name}-app-node"
  permissions_boundary = var.permissions_boundary
  assume_role_policy   = data.aws_iam_policy_document.assume_ec2.json
}

resource "aws_iam_role_policy_attachment" "ssm_core" {
  role       = aws_iam_role.app.name
  policy_arn = "arn:aws:iam::aws:policy/AmazonSSMManagedInstanceCore"
}

data "aws_caller_identity" "current" {}
data "aws_region" "current" {}

data "aws_iam_policy_document" "app" {
  statement {
    sid       = "EcrPull"
    actions   = ["ecr:BatchGetImage", "ecr:GetDownloadUrlForLayer", "ecr:BatchCheckLayerAvailability"]
    resources = var.ecr_repository_arns
  }
  statement {
    sid       = "EcrLogin"
    actions   = ["ecr:GetAuthorizationToken"]
    resources = ["*"]
  }
  statement {
    sid       = "Config"
    actions   = ["ssm:GetParameter", "ssm:GetParameters", "ssm:GetParametersByPath", "ssm:PutParameter"]
    resources = ["arn:aws:ssm:${data.aws_region.current.region}:${data.aws_caller_identity.current.account_id}:parameter${var.ssm_prefix}/*"]
  }
  statement {
    sid       = "Artifacts"
    actions   = ["s3:GetObject", "s3:PutObject"]
    resources = ["${var.artifact_bucket_arn}/deploy/*", "${var.artifact_bucket_arn}/dumps/*"]
  }
  statement {
    sid       = "TakeTheElasticIp"
    actions   = ["ec2:AssociateAddress"]
    resources = ["*"]
    condition {
      test     = "StringEquals"
      variable = "ec2:ResourceTag/Project"
      values   = ["musictycoon"]
    }
  }
  statement {
    sid       = "ReadTheElasticIp" # user_data reads the address for DuckDNS; Describe* has no resource-level scope
    actions   = ["ec2:DescribeAddresses"]
    resources = ["*"]
  }
}

resource "aws_iam_role_policy" "app" {
  name   = "app-node"
  role   = aws_iam_role.app.id
  policy = data.aws_iam_policy_document.app.json
}

resource "aws_iam_instance_profile" "app" {
  name = "${var.name}-app-node"
  role = aws_iam_role.app.name
}

resource "aws_launch_template" "app" {
  name                   = "${var.name}-app"
  image_id               = data.aws_ssm_parameter.al2023_arm64.value
  instance_type          = var.instance_types[0]
  update_default_version = true
  # A temporary public address at boot: without it the node cannot reach the EC2 API to take the Elastic IP
  # (no NAT, no EC2 endpoint). Associating the EIP releases it, so the steady-state cost is unchanged.
  network_interfaces {
    associate_public_ip_address = true
    security_groups             = [aws_security_group.edge.id]
    delete_on_termination       = true
  }
  iam_instance_profile { arn = aws_iam_instance_profile.app.arn }
  credit_specification { cpu_credits = "unlimited" }
  metadata_options {
    http_tokens                 = "required" # IMDSv2 only (S3 stop condition)
    http_put_response_hop_limit = 2          # containers on the bridge network still reach it for the SDK
    http_endpoint               = "enabled"
  }
  block_device_mappings {
    device_name = "/dev/xvda"
    ebs {
      volume_size           = 20
      volume_type           = "gp3"
      encrypted             = true
      delete_on_termination = true
    }
  }
  user_data = base64encode(templatefile("${path.module}/user_data.sh.tftpl", {
    eip_allocation  = aws_eip.app.allocation_id
    region          = data.aws_region.current.region
    ssm_prefix      = var.ssm_prefix
    bucket          = var.artifact_bucket
    duckdns         = var.duckdns_subdomain
    compose_version = var.compose_version
  }))
  tag_specifications {
    resource_type = "instance"
    tags          = { Name = "${var.name}-app", Role = "app" }
  }
  tag_specifications {
    resource_type = "volume"
    tags          = { Name = "${var.name}-app", Role = "app" }
  }
}

resource "aws_autoscaling_group" "app" {
  name                = "${var.name}-app"
  min_size            = 0
  max_size            = 1
  desired_capacity    = var.desired
  vpc_zone_identifier = var.subnet_ids
  health_check_type   = "EC2"
  capacity_rebalance  = var.spot # replace a spot node on the rebalance signal, before the 2-minute notice
  mixed_instances_policy {
    instances_distribution {
      on_demand_base_capacity                  = var.spot ? 0 : 1
      on_demand_percentage_above_base_capacity = var.spot ? 0 : 100
      spot_allocation_strategy                 = "price-capacity-optimized"
    }
    launch_template {
      launch_template_specification {
        launch_template_id = aws_launch_template.app.id
        version            = "$Latest"
      }
      dynamic "override" {
        for_each = var.instance_types
        content { instance_type = override.value }
      }
    }
  }
  tag {
    key                 = "Role"
    value               = "app"
    propagate_at_launch = true
  }
  dynamic "tag" {
    for_each = data.aws_default_tags.this.tags
    content {
      key                 = tag.key
      value               = tag.value
      propagate_at_launch = true
    }
  }
}

data "aws_default_tags" "this" {}

output "security_group_id" { value = aws_security_group.edge.id }
output "asg_name" { value = aws_autoscaling_group.app.name }
output "asg_arn" { value = aws_autoscaling_group.app.arn }
output "eip" { value = aws_eip.app.public_ip }
output "role_name" { value = aws_iam_role.app.name }
