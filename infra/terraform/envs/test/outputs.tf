output "public_ip" { value = module.compute.eip }
output "domain" { value = "${var.duckdns_subdomain}.duckdns.org" }
output "ecr_registry" { value = module.registry.registry }
output "artifact_bucket" { value = module.registry.bucket }
output "db_endpoint" { value = module.database.endpoint }
output "ci_deploy_role_arn" { value = module.ci.deploy_role_arn }
output "app_asg" { value = module.compute.asg_name }
output "ai_asg" { value = module.ai_node.asg_name }
