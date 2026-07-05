# Cloud portability notes

This document maps every Azure-specific dependency in
`infra/terraform/subscription/` to the AWS / GCP equivalent so the
team can lift-and-shift the platform when needed.

> **Status**: Living document. Updated whenever a new Azure-specific
> resource is added.

## Compute

| Azure | AWS | GCP |
|---|---|---|
| AKS (Azure Kubernetes Service) | EKS | GKE Autopilot |
| Azure Container Apps | ECS Fargate / App Runner | Cloud Run |
| App Service | Elastic Beanstalk / App Runner | App Engine / Cloud Run |

## Data

| Azure | AWS | GCP |
|---|---|---|
| PostgreSQL Flexible Server + pgvector | RDS for PostgreSQL + pgvector | Cloud SQL for PostgreSQL + pgvector |
| Azure Redis | ElastiCache for Redis | Memorystore for Redis |
| Service Bus | SQS + SNS | Pub/Sub |

## Security & governance

| Azure | AWS | GCP |
|---|---|---|
| Entra ID (OIDC) | Cognito / IAM Identity Center | Cloud Identity / Workforce Identity Federation |
| Key Vault | KMS + Secrets Manager | Secret Manager + KMS |
| Azure Policy / Defender | AWS Config + GuardDuty | Org Policy + Security Command Center |

## Observability

| Azure | AWS | GCP |
|---|---|---|
| Application Insights / Log Analytics | CloudWatch + X-Ray | Cloud Operations (Trace, Logging, Monitoring) |
| OpenTelemetry Collector | ADOT Collector | OpenTelemetry Collector |

## Migration checklist

1. Provision managed equivalents of AKS, Postgres, Redis, Service Bus in
   the target cloud.
2. Re-run `infra/terraform/subscription/` against the target provider
   (a new module directory `infra/terraform-aws/` and
   `infra/terraform-gcp/` is required — Terraform is provider-specific).
3. Replace the workload identity with the target cloud's equivalent
   (IRSA for AWS, Workload Identity Federation for GCP).
4. Re-export the OpenTelemetry config to the target observability stack.
5. Update `azure.yaml` to use the target deploy tool (`gcloud` for GCP,
   `eksctl`/`cdk` for AWS).

The application code itself is cloud-agnostic. The only Azure-specific
classes live in `src/Infrastructure/.../Vault/` and can be swapped for
the AWS/GCP equivalents by registering a different `IVaultClient`
implementation at startup.
