# Implementation Plan: NL-to-SQL Copilot

**Branch**: `001-nl2sql-copilot` | **Date**: 2026-07-03 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `/specs/001-nl2sql-copilot/spec.md`

## Summary

Build a multi-tenant, governed NL-to-SQL Copilot that lets analysts and
business users ask plain-English questions of their registered relational
datasources and receive grounded, validated SQL plus typed results,
explanations, and chart hints. The system uses direct execution through
a Query Execution Service that enforces row- and column-level access
policies, runs a polyglot agent loop (.NET 10 API + Python 3.12 AI
service) backed by schema retrieval over pgvector, and stores everything
tenant-isolated with a full append-only audit log.

Architecture is documented in [`research.md`](./research.md), with
contracts in [`contracts/`](./contracts/) and a runnable validation guide
in [`quickstart.md`](./quickstart.md).

## Technical Context

**Language/Version**: .NET 10 (C# 14) for API/UI tier; Python 3.12 for
the AI/agent service.

**Primary Dependencies**:
- .NET: ASP.NET Core 10, EF Core 10, MassTransit, Serilog, OpenTelemetry
  .NET SDK, Polly, MediatR, FluentValidation, ArchUnitNET, xUnit.
- Python: LangGraph, LangChain, pydantic v2, Presidio, structlog,
  OpenTelemetry Python SDK, tenacity, vLLM/Ollama client, grpcio,
  pytest.

**Storage**: PostgreSQL 16 + pgvector (system of record + embeddings);
Redis 7 (session, rate-limit, ephemeral disambiguation cache); Azure
Service Bus (async events) with the transactional outbox pattern.

**Testing**: xUnit (.NET), pytest (Python), ArchUnitNET for
architecture enforcement, Testcontainers for integration tests
(Postgres, Redis, Service Bus emulator), BIRD-SQL + Spider 2.0 subsets
plus a tenant-curated golden set for AI evaluation.

**Target Platform**: Linux containers (distroless, non-root) on
Azure Kubernetes Service (AKS); Linux also supported for local dev
via .NET Aspire AppHost and docker-compose fallback.

**Project Type**: Web service — polyglot microservices
(API gateway + agent service) with a React SPA frontend.

**Performance Goals**:
- API reads p95 < 200ms, writes p95 < 400ms (Constitution VI).
- AI first token < 1.5s, grounded answer < 6s p95 (Constitution VI).
- Disambiguation round trip < 4s p95.
- Validation < 2s p95.
- ≥ 5 concurrent users per tenant without degradation (SC-006).

**Constraints**:
- Tenant isolation enforced at the database row level with
  `tenant_id` on every table and at the application layer (no
  cross-tenant queries without a tenant filter; RLS as
  defense-in-depth).
- All state-changing operations logged to the append-only audit log
  (no raw SQL or raw question text in audit details).
- Credentials never persisted in the application database; encrypted
  under a customer-managed key in a managed external secret store.
- AI guardrails: PII redaction, prompt-injection defense, output
  moderation, tool allowlist per role.
- Caching and embeddings scoped to ≤ 1,000 tables / 50,000 columns
  per datasource.

**Scale/Scope**:
- 10,000 saved queries per tenant, versioned + parameterized.
- 5 concurrent users per tenant minimum; headroom to 25 via HPA.
- 4 supported engines in v1: Postgres, Snowflake, BigQuery, SQL Server.
- English NL input only (other languages deferred).

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

The plan must satisfy every principle in
[`.specify/memory/constitution.md`](../../.specify/memory/constitution.md)
v1.0.0. Each principle is mapped to a concrete implementation decision.

### I. Spec-Driven Development

- **Status**: PASS
- **Evidence**: Every requirement in `spec.md` (`FR-001..FR-017`,
  `SC-001..SC-006`) is referenced in `tasks.md` via `REQ-NL2SQL-*`
  traceability IDs.

### II. Clean Architecture & DDD

- **Status**: PASS
- **Evidence**:
  - Dependency direction enforced: Domain → Application →
    Infrastructure → Presentation. Bounded contexts are mapped
    1:1 to the directory layout in
    [Project Structure](#project-structure).
  - Anti-corruption layer lives in
    `src/AI/QueryPilot.Agent/Tools/` (Python) and
    `src/Api/QueryPilot.Api/Gateways/` (.NET) — model providers and
    datasource engines are behind ACL interfaces.
  - ArchUnitNET tests assert dependency direction; CI fails on
    violation.
  - Ubiquitous language: `Tenant`, `Datasource`, `QueryRequest`,
    `GeneratedQuery`, `DisambiguationPrompt`, `AccessPolicy`,
    `SavedQuery`, `AuditLogEntry` are used identically in spec, code,
    contracts, and tests.

### III. AI Amplifies Engineering

- **Status**: PASS
- **Evidence**:
  - Every agent response includes grounding citations
    (`GeneratedQuery.grounding_citations`).
  - Eval thresholds defined and CI-gated (see
    `quickstart.md` → "CI gate").
  - Guardrails (PII redaction via Presidio, prompt-injection and
    output-safety classifiers, tool allowlist) are required at
    runtime and validated by tests in
    `src/AI/tests/test_guardrails.py`.
  - Model providers are behind the `IModelProvider` interface in
    `src/AI/QueryPilot.Agent/Models/`.

### IV. Test-First & Eval-Gated

- **Status**: PASS
- **Evidence**:
  - Tests are written before implementation per `tasks.md`; CI
    enforces Red-Green-Refactor at the PR level.
  - AI eval suites run in CI; thresholds defined in
    `.specify/quality/ai-eval-thresholds.yml`.
  - Contract tests validate every public API and event schema
    (`tests/contract/`).
  - Tenant-isolation tests are required for every change
    (`tests/Integration/TenantIsolationTests`).

### V. Security & Governance by Design

- **Status**: PASS
- **Evidence**:
  - Multi-tenant isolation enforced by `tenant_id` on every table
    and by repository patterns; Postgres RLS enabled as
    defense-in-depth.
  - Append-only `audit_log_entry` table; no UPDATE/DELETE allowed
    at the application layer.
  - OIDC/OAuth2 (Microsoft Entra ID) for human auth, client-credentials
    for the AI service; RBAC roles
    (`Reader`/`Analyst`/`Author`/`Admin`/`TenantOwner`) and ABAC
    row/column policies enforced at the Query Execution Service.
  - Prompt-injection, output-safety, and PII defenses applied to
    every LLM interaction.
  - Secrets in a managed external secret store under a
    customer-managed key; never in code, images, or logs.

### VI. Observability & Reliability

- **Status**: PASS
- **Evidence**:
  - Serilog (.NET) and structlog (Python) emit structured logs with
    correlation IDs; daily rotating JSON files at
    `logs/yyyy-MM-dd.json`.
  - OpenTelemetry traces and metrics flow to Azure Monitor /
    Application Insights; performance budgets in
    [Technical Context](#technical-context) are enforced by SLO
    alerts.
  - Resilience patterns (retries with jitter, circuit breakers,
    bulkheads, timeouts) wrap every external and AI dependency via
    Polly / tenacity.
  - Distributed tracing crosses gateway → services → QES → AI service
    → model/tool calls.

### Technology & Infrastructure Standards

- **Status**: PASS
- **Evidence**:
  - .NET 10 + Python 3.12 (Constitution §Tech).
  - PostgreSQL + pgvector (Constitution §Tech).
  - Redis cache (Constitution §Tech).
  - Azure Service Bus via MassTransit + transactional outbox
    (Constitution §Tech).
  - Multi-stage distroless Docker images with non-root user.
  - AKS + Helm charts + HPA + KEDA scalers.
  - Terraform (preferred) for subscription/tenant infrastructure.
  - GitHub Actions with SAST/SCA/secret-scan, cosign-signed images,
    SBOM, progressive rollout.
  - Azure-first; portability hooks are documented in
    `src/Infrastructure/QueryPilot.CloudAbstractions/`.

### Development Workflow & Quality Gates

- **Status**: PASS
- **Evidence**: CI runs the full pipeline (lint → unit → contract →
  integration → architecture → AI eval → tenant-isolation →
  SAST/SCA/secret-scan) and blocks merge on any failure.

### Re-evaluation post-design

After Phase 1, all six principles remain PASS. No violations require
justification in the Complexity Tracking table below.

## Project Structure

### Documentation (this feature)

```text
specs/001-nl2sql-copilot/
├── plan.md              # This file (/speckit.plan command output)
├── research.md          # Phase 0 output (/speckit.plan command)
├── data-model.md        # Phase 1 output (/speckit.plan command)
├── quickstart.md        # Phase 1 output (/speckit.plan command)
├── contracts/           # Phase 1 output (/speckit.plan command)
│   ├── api.md           # Public REST contract
│   ├── agent.md         # Internal AI service contract
│   └── events.md        # Async domain events
├── checklists/
│   └── requirements.md  # Spec quality checklist
└── tasks.md             # Phase 2 output (/speckit.tasks command - NOT created by /speckit.plan)
```

### Source Code (repository root)

Polyglot microservices with a shared `proto/` package and a
dedicated frontend.

```text
src/
├── AppHost/                                 # .NET Aspire local-dev orchestrator
│   └── QueryPilot.AppHost/
├── Api/                                     # .NET 10 API gateway & web app
│   ├── QueryPilot.Api/                      # REST + gRPC server
│   ├── QueryPilot.Web/                      # React SPA (Vite, TypeScript)
│   └── QueryPilot.Shared/                   # cross-cutting types, errors
├── Application/                             # Use cases (MediatR handlers)
│   └── QueryPilot.Application/
│       ├── Queries/
│       ├── SavedQueries/
│       ├── Datasources/
│       ├── Policies/
│       └── AuditLog/
├── Domain/                                  # Aggregates, value objects, events
│   └── QueryPilot.Domain/
│       ├── Tenants/
│       ├── Datasources/
│       ├── Queries/
│       ├── SavedQueries/
│       ├── Policies/
│       └── AuditLog/
├── Infrastructure/                          # EF Core, Service Bus, vault, telemetry
│   └── QueryPilot.Infrastructure/
│       ├── Persistence/                     # DbContext, repositories, RLS
│       ├── Messaging/                       # MassTransit + outbox
│       ├── Vault/                           # Secret store ACL
│       └── Telemetry/                       # Serilog + OTel setup
├── AI/                                      # Python 3.12 agent service
│   └── QueryPilot.Agent/
│       ├── agent/                           # LangGraph ReAct runtime
│       ├── tools/                           # ACL tools (list_schemas, get_ddl, ...)
│       ├── models/                          # IModelProvider ACL
│       ├── guardrails/                      # PII redaction, injection/out classifiers
│       ├── proto/                           # generated protobuf
│       └── tests/
├── Execution/                               # Query Execution Service (QES)
│   └── QueryPilot.Execution/
│       ├── Connectors/                      # ACL: Postgres, Snowflake, BigQuery, SQL Server
│       ├── Policy/                          # row/column wrapper builder
│       └── VaultLookup/
└── Shared/
    ├── proto/                               # versioned .proto files
    └── contracts/                           # generated TypeScript / C# / Python clients

tests/
├── unit/
│   ├── QueryPilot.UnitTests/                # .NET unit
│   └── ai/                                  # Python unit
├── contract/                                # OpenAPI + protobuf + CloudEvents validation
├── integration/                             # Testcontainers: Postgres, Redis, Service Bus
│   ├── QueryPilot.IntegrationTests/
│   └── QueryPilot.TenantIsolationTests/
├── architecture/                            # ArchUnitNET
│   └── QueryPilot.ArchitectureTests/
└── ai-eval/                                 # BIRD-SQL, Spider 2.0, golden set

infra/
├── terraform/                               # subscription + tenant infrastructure
├── helm/                                    # per-service Helm charts
└── policies/                                # Azure Policy + OPA bundles

.github/
└── workflows/
    ├── ci.yml
    ├── image.yml
    └── release.yml
```

**Structure Decision**: Polyglot microservices (Option 2 variant) with
an explicit AI/agent service, a dedicated Query Execution Service, and
DDD-aligned bounded contexts. The structure satisfies Constitution II
(dependency direction), III (AI behind an ACL), and V (security
boundaries), and is small enough to be operated by the founding
team while leaving headroom for further context splits.

## Complexity Tracking

> **Fill ONLY if Constitution Check has violations that must be justified**

No violations. The polyglot + QES split is justified by the
Constitution's mandated stack (.NET + Python), the need for a hardened
execution boundary (Constitution V), and the team's existing expertise.

| Violation | Why Needed | Simpler Alternative Rejected Because |
|---|---|---|
| _(none)_ | | |
