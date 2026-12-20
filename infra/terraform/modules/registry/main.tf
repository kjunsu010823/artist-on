# Images and artifacts (ADR-015): ECR for api · admin · caddy (keep 10, scan on push), one private bucket for
# deploy bundles (30 days) and nightly dumps (7 days).

variable "name" { type = string }
variable "repositories" {
  type    = list(string)
  default = ["musictycoon-api", "musictycoon-admin", "musictycoon-caddy"]
}

resource "aws_ecr_repository" "this" {
  for_each             = toset(var.repositories)
  name                 = each.value
  image_tag_mutability = "IMMUTABLE" # a SHA tag always means the same image; rollbacks rely on it
  force_delete         = true        # teardown removes images with the repository (A9)
  image_scanning_configuration { scan_on_push = true }
  encryption_configuration { encryption_type = "AES256" }
}

resource "aws_ecr_lifecycle_policy" "this" {
  for_each   = aws_ecr_repository.this
  repository = each.value.name
  policy = jsonencode({
    rules = [{
      rulePriority = 1
      description  = "keep the last 10 images"
      selection    = { tagStatus = "any", countType = "imageCountMoreThan", countNumber = 10 }
      action       = { type = "expire" }
    }]
  })
}

resource "random_id" "bucket" {
  byte_length = 4
}

resource "aws_s3_bucket" "artifacts" {
  bucket        = "${var.name}-artifacts-${random_id.bucket.hex}"
  force_destroy = true
}

resource "aws_s3_bucket_public_access_block" "artifacts" {
  bucket                  = aws_s3_bucket.artifacts.id
  block_public_acls       = true
  block_public_policy     = true
  ignore_public_acls      = true
  restrict_public_buckets = true
}

resource "aws_s3_bucket_server_side_encryption_configuration" "artifacts" {
  bucket = aws_s3_bucket.artifacts.id
  rule {
    apply_server_side_encryption_by_default { sse_algorithm = "AES256" }
  }
}

resource "aws_s3_bucket_lifecycle_configuration" "artifacts" {
  bucket = aws_s3_bucket.artifacts.id
  rule {
    id     = "deploy-bundles"
    status = "Enabled"
    filter { prefix = "deploy/" }
    expiration { days = 30 }
  }
  rule {
    id     = "dumps"
    status = "Enabled"
    filter { prefix = "dumps/" }
    expiration { days = 7 }
  }
}

output "repository_arns" { value = [for r in aws_ecr_repository.this : r.arn] }
output "registry" { value = split("/", values(aws_ecr_repository.this)[0].repository_url)[0] }
output "bucket" { value = aws_s3_bucket.artifacts.bucket }
output "bucket_arn" { value = aws_s3_bucket.artifacts.arn }
