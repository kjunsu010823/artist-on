variable "expires" {
  description = "Last day of the operating period (Q3), YYYY-MM-DD. status.sh warns on resources past it (S6)."
  type        = string
  validation {
    condition     = can(regex("^\\d{4}-\\d{2}-\\d{2}$", var.expires))
    error_message = "expires must be YYYY-MM-DD."
  }
}

variable "duckdns_subdomain" {
  description = "DuckDNS name without .duckdns.org (A0 item 4). The token itself is put into SSM by a person."
  type        = string
}

variable "alert_email" {
  description = "Where Budgets, anomaly and alarm mails go. Empty: SNS topic only (subscribe by hand)."
  type        = string
  default     = ""
  sensitive   = true
}

variable "app_instance_types" {
  description = "First is the launch template type; all are spot candidates (ADR-003). P-11 decides t4g.small or t4g.medium."
  type        = list(string)
  default     = ["t4g.medium", "m6g.medium", "m7g.medium"]
}

variable "app_desired" {
  type    = number
  default = 1
}

variable "ai_desired" {
  description = "0 = AI off (default, ADR-020). The CI job ai:on sets 1 for N hours."
  type        = number
  default     = 0
}

variable "enable_oidc" {
  description = "GitLab OIDC for the CI deploy role (Q4). false = trust ci_principal_arns instead."
  type        = bool
  default     = false
}

variable "ci_principal_arns" {
  description = "IAM principals allowed to assume the CI deploy role when OIDC is off (the runner's user)."
  type        = list(string)
  default     = []
}

variable "google_client_ids" {
  description = "Google OAuth client ids (public values, comma separated). Empty turns Google login off."
  type        = string
  default     = ""
}

variable "db_deletion_protection" {
  description = "true while operating; teardown.sh sets false right before destroy (H2)."
  type        = bool
  default     = true
}

variable "permissions_boundary_arn" {
  description = "Output boundary_arn of ../../bootstrap. Roles made here carry it, or the runner may not create them."
  type        = string
  default     = null
}
