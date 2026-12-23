# AI node (ADR-020, deploy-cicd 11): off by default (ASG 0). A CI job `ai:on hours=N` sets it to 1 and back to 0.
# Spot m7g.large or t4g.large, a fixed private address on its own network interface so the app node's AI_URL never
# changes, port 8765 from the app node only.

variable "name" { type = string }
variable "permissions_boundary" {
  description = "bootstrap boundary ARN; new roles must carry it (ADR-019 6)"
  type        = string
  default     = null
}
variable "vpc_id" { type = string }
variable "subnet_id" { type = string }
variable "private_ip" {
  type    = string
  default = "10.20.1.50"
}
variable "app_security_group_id" { type = string }
variable "ssm_prefix" { type = string }
variable "ecr_repository_arns" { type = list(string) }
variable "desired" {
  type    = number
  default = 0
}

data "aws_ssm_parameter" "al2023_arm64" {
  name = "/aws/service/ami-amazon-linux-latest/al2023-ami-kernel-default-arm64"
}
data "aws_caller_identity" "current" {}
data "aws_region" "current" {}

resource "aws_security_group" "ai" {
  name        = "${var.name}-ai"
  description = "AI service from the app node only"
  vpc_id      = var.vpc_id
  tags        = { Name = "${var.name}-ai" }
}

resource "aws_vpc_security_group_ingress_rule" "from_app" {
  security_group_id            = aws_security_group.ai.id
  referenced_security_group_id = var.app_security_group_id
  ip_protocol                  = "tcp"
  from_port                    = 8765
  to_port                      = 8765
}

resource "aws_vpc_security_group_egress_rule" "all" {
  security_group_id = aws_security_group.ai.id
  cidr_ipv4         = "0.0.0.0/0"
  ip_protocol       = "-1"
}

resource "aws_network_interface" "ai" {
  subnet_id       = var.subnet_id
  private_ips     = [var.private_ip]
  security_groups = [aws_security_group.ai.id]
  tags            = { Name = "${var.name}-ai", Role = "ai" }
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

resource "aws_iam_role" "ai" {
  name                 = "${var.name}-ai-node"
  permissions_boundary = var.permissions_boundary
  assume_role_policy   = data.aws_iam_policy_document.assume_ec2.json
}

resource "aws_iam_role_policy_attachment" "ssm_core" {
  role       = aws_iam_role.ai.name
  policy_arn = "arn:aws:iam::aws:policy/AmazonSSMManagedInstanceCore"
}

data "aws_iam_policy_document" "ai" {
  statement {
    actions   = ["ecr:BatchGetImage", "ecr:GetDownloadUrlForLayer", "ecr:BatchCheckLayerAvailability"]
    resources = var.ecr_repository_arns
  }
  statement {
    actions   = ["ecr:GetAuthorizationToken"]
    resources = ["*"]
  }
  statement {
    actions = ["ssm:GetParameter", "ssm:GetParametersByPath"]
    # GetParametersByPath is checked against the path itself (.../ai), not the names under it.
    resources = [
      "arn:aws:ssm:${data.aws_region.current.region}:${data.aws_caller_identity.current.account_id}:parameter${var.ssm_prefix}/ai",
      "arn:aws:ssm:${data.aws_region.current.region}:${data.aws_caller_identity.current.account_id}:parameter${var.ssm_prefix}/ai/*",
    ]
  }
}

resource "aws_iam_role_policy" "ai" {
  name   = "ai-node"
  role   = aws_iam_role.ai.id
  policy = data.aws_iam_policy_document.ai.json
}

resource "aws_iam_instance_profile" "ai" {
  name = "${var.name}-ai-node"
  role = aws_iam_role.ai.name
}

resource "aws_launch_template" "ai" {
  name                   = "${var.name}-ai"
  image_id               = data.aws_ssm_parameter.al2023_arm64.value
  instance_type          = "m7g.large"
  update_default_version = true
  iam_instance_profile { arn = aws_iam_instance_profile.ai.arn }
  metadata_options {
    http_tokens   = "required"
    http_endpoint = "enabled"
  }
  network_interfaces {
    network_interface_id = aws_network_interface.ai.id
    device_index         = 0
  }
  block_device_mappings {
    device_name = "/dev/xvda"
    ebs {
      volume_size           = 30 # models (bge-m3, reranker) and the Qdrant index
      volume_type           = "gp3"
      encrypted             = true
      delete_on_termination = true
    }
  }
  tag_specifications {
    resource_type = "instance"
    tags          = { Name = "${var.name}-ai", Role = "ai" }
  }
}

resource "aws_autoscaling_group" "ai" {
  name               = "${var.name}-ai"
  min_size           = 0
  max_size           = 1
  desired_capacity   = var.desired
  availability_zones = [data.aws_subnet.ai.availability_zone] # the fixed interface lives in one AZ
  mixed_instances_policy {
    instances_distribution {
      on_demand_base_capacity                  = 0
      on_demand_percentage_above_base_capacity = 0
      spot_allocation_strategy                 = "price-capacity-optimized"
    }
    launch_template {
      launch_template_specification {
        launch_template_id = aws_launch_template.ai.id
        version            = "$Latest"
      }
      override { instance_type = "m7g.large" }
      override { instance_type = "t4g.large" }
    }
  }
  tag {
    key                 = "Role"
    value               = "ai"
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

data "aws_subnet" "ai" {
  id = var.subnet_id
}
data "aws_default_tags" "this" {}

output "security_group_id" { value = aws_security_group.ai.id }
output "private_ip" { value = var.private_ip }
output "asg_name" { value = aws_autoscaling_group.ai.name }
