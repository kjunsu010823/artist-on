terraform {
  required_version = ">= 1.10" # S3 backend native locking (use_lockfile)
  required_providers {
    aws = {
      source  = "hashicorp/aws"
      version = "~> 6.0"
    }
    random = {
      source  = "hashicorp/random"
      version = "~> 3.6"
    }
    archive = {
      source  = "hashicorp/archive"
      version = "~> 2.7"
    }
  }
  # Partial config: `terraform init -backend-config=backend.hcl` with the bucket made by ../../bootstrap.
  backend "s3" {
    key          = "envs/test/terraform.tfstate"
    region       = "ap-northeast-2"
    encrypt      = true
    use_lockfile = true
  }
}

locals {
  tags = {
    Project   = "musictycoon"
    Env       = "test"
    Owner     = "junsu"
    Expires   = var.expires
    ManagedBy = "terraform"
  }
}

provider "aws" {
  region = "ap-northeast-2"
  default_tags { tags = local.tags }
}

provider "aws" {
  alias  = "us_east_1" # billing metrics only exist here
  region = "us-east-1"
  default_tags { tags = local.tags }
}
