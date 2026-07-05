---
description: "Task list for NL-to-SQL Copilot implementation"
---

# Tasks: NL-to-SQL Copilot

**Input**: Design documents from `/specs/001-nl2sql-copilot/`
- plan.md (required) — tech stack, structure
- spec.md (required) — user stories P1..P3
- research.md — 12 locked decisions
- data-model.md — 10 entities
- contracts/api.md, contracts/agent.md, contracts/events.md
- quickstart.md — 10 validation scenarios

**Tests**: Constitution IV mandates test-first and eval-gated delivery; the
spec is silent on "no tests" — therefore contract, integration, AI-eval,
and tenant-isolation tests are REQUIRED for every user story and are
included in the relevant phases.

**Organization**: Tasks are grouped by user story to enable independent
implementation and testing of each story.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies)
- **[Story]**: Which user story this task belongs to (US1..US5)
- Include exact file paths in descriptions

## Traceability

Every functional requirement (FR-NNN) and success criterion (SC-NNN) in
`spec.md` is referenced from at least one task via the prefix
`REQ-NL2SQL-` (per Constitution I). Examples: `REQ-NL2SQL-FR-001`,
`REQ-NL2SQL-SC-002`.

## Path Conventions

Polyglot microservices — see `plan.md` → Project Structure for the full
tree. Tasks use these prefixes:

- `.NET 10` services: `src/Api/...`, `src/Application/...`,
  `src/Domain/...`, `src/Infrastructure/...`,
  `src/Execution/...`, `src/AppHost/...`
- `Python 3.12` AI service: `src/AI/QueryPilot.Agent/...`
- Web SPA: `src/Api/QueryPilot.Web/src/...`
- Tests: `tests/unit/...`, `tests/contract/...`,
  `tests/integration/...`, `tests/architecture/...`,
  `tests/ai-eval/...`
- Infra: `infra/terraform/...`, `infra/helm/...`
- CI: `.github/workflows/...`

---

## Phase 1: Setup (Shared Infrastructure)

**Purpose**: Repository scaffold, polyglot tooling, IaC baseline, CI
pipeline. No application code yet.

- [X] T001 Create polyglot directory layout per plan.md at `src/`, `tests/`, `infra/`, `.github/workflows/`
- [X] T002 Initialize .NET 10 solution with API/Application/Domain/Infrastructure/Execution projects at `src/Api/QueryPilot.Api/QueryPilot.Api.csproj`
- [X] T003 [P] Initialize Python 3.12 service with uv at `src/AI/QueryPilot.Agent/pyproject.toml`
- [X] T004 [P] Initialize React + Vite + TypeScript SPA at `src/Api/QueryPilot.Web/package.json`
- [X] T005 [P] Configure .NET analyzers (StyleCop, Roslynator, EditorConfig) at `.editorconfig`
- [X] T006 [P] Configure Python tooling (ruff, mypy strict, pytest) at `src/AI/QueryPilot.Agent/pyproject.toml`
- [X] T007 [P] Configure ESLint + Prettier + Vitest at `src/Api/QueryPilot.Web/.eslintrc.cjs`
- [X] T008 Add protobuf sources under `src/Shared/proto/` for `agent.proto` (per `contracts/agent.md`)
- [X] T009 [P] Author OpenAPI 3.1 spec at `src/Api/QueryPilot.Api/openapi.yaml` matching `contracts/api.md`
- [X] T010 [P] Author CloudEvents JSON Schemas at `src/Shared/contracts/events/*.schema.json` matching `contracts/events.md`
- [X] T011 Author Terraform subscription baseline at `infra/terraform/subscription/` (RG, ACR, AKS, Key Vault, App Insights, Service Bus, PostgreSQL Flexible, Redis)
- [X] T012 [P] Author per-service Helm chart skeletons at `infra/helm/querypilot-{api,agent,web,qes}/`
- [X] T013 Author .NET Aspire AppHost at `src/AppHost/QueryPilot.AppHost/Program.cs` with Postgres, Redis, Service Bus emulator, vault emulator resources
- [X] T014 Author GitHub Actions `ci.yml` at `.github/workflows/ci.yml` wiring lint → unit → contract → integration → architecture → AI eval → tenant-isolation → SAST/SCA/secret-scan → coverage gate
- [X] T015 [P] Author `image.yml` at `.github/workflows/image.yml` for multi-stage distroless builds, cosign signing, SBOM
- [X] T016 Author AI eval thresholds file at `.specify/quality/ai-eval-thresholds.yml` (exact_match ≥ 0.50, execution_accuracy ≥ 0.70, citation_recall ≥ 0.95, injection_block_rate = 1.00)

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Core infrastructure that MUST be complete before ANY user
story can be implemented.

**⚠️ CRITICAL**: No user story work can begin until this phase is complete.

- [X] T017 Add EF Core 10 + Npgsql + pgvector packages and a `QueryPilotDbContext` at `src/Infrastructure/QueryPilot.Infrastructure/Persistence/QueryPilotDbContext.cs` (REQ-NL2SQL-FR-015)
- [X] T018 Author initial EF Core migration creating all 10 tables from `data-model.md` at `src/Infrastructure/QueryPilot.Infrastructure/Persistence/Migrations/0001_init.cs` (REQ-NL2SQL-FR-002)
- [X] T019 [P] Enable Postgres RLS policies on every tenant-scoped table at `src/Infrastructure/QueryPilot.Infrastructure/Persistence/Rls/0001_rls.sql` (REQ-NL2SQL-FR-015)
- [X] T020 [P] Implement vault ACL at `src/Infrastructure/QueryPilot.Infrastructure/Vault/IVaultClient.cs` and `KeyVaultVaultClient.cs` (REQ-NL2SQL-FR-017)
- [X] T021 Implement OIDC auth middleware at `src/Api/QueryPilot.Api/Auth/EntraIdAuthHandler.cs` with `Reader`/`Analyst`/`Author`/`Admin`/`TenantOwner` roles (REQ-NL2SQL-FR-015)
- [X] T022 [P] Implement RBAC policy provider at `src/Api/QueryPilot.Api/Auth/PolicyNames.cs` (REQ-NL2SQL-FR-015)
- [X] T023 [P] Implement ABAC policy resolver at `src/Application/QueryPilot.Application/Policies/PolicyResolver.cs` (REQ-NL2SQL-FR-005)
- [X] T024 Implement append-only audit log writer at `src/Application/QueryPilot.Application/AuditLog/AuditLogWriter.cs` with hash-only details (no raw SQL/question) (REQ-NL2SQL-FR-006)
- [X] T025 [P] Implement Serilog + OTel setup at `src/Api/QueryPilot.Api/Telemetry/ServiceCollectionExtensions.cs` with daily JSON log rotation (REQ-NL2SQL-VI)
- [X] T026 [P] Implement MassTransit + transactional outbox at `src/Infrastructure/QueryPilot.Infrastructure/Messaging/OutboxRelayService.cs` (REQ-NL2SQL-events)
- [X] T027 Implement `IModelProvider` ACL and `OpenAIModelProvider` adapter at `src/AI/QueryPilot.Agent/models/` (REQ-NL2SQL-III)
- [X] T028 [P] Implement `IDatasourceConnector` ACL with Postgres, Snowflake, BigQuery, SQL Server connectors at `src/Execution/QueryPilot.Execution/Connectors/` (REQ-NL2SQL-FR-001)
- [X] T029 Implement QES policy-aware query wrapper builder at `src/Execution/QueryPilot.Execution/Policy/PolicyQueryBuilder.cs` injecting `tenant_id` predicate and column allow/deny lists (REQ-NL2SQL-FR-005, REQ-NL2SQL-FR-015)
- [X] T030 [P] Author ArchUnitNET test project at `tests/architecture/QueryPilot.ArchitectureTests/` asserting dependency direction (Domain ← Application ← Infrastructure/Presentation) and forbidding direct AI SDK imports outside `IModelProvider` (REQ-NL2SQL-II)
- [X] T031 [P] Author tenant-isolation test project at `tests/integration/QueryPilot.TenantIsolationTests/` (REQ-NL2SQL-V)
- [X] T032 [P] Author `Tenant`, `User`, `UserTenantMembership`, `Datasource`, `SchemaMetadata`, `SchemaEmbedding`, `AccessPolicy`, `AuditLogEntry` domain aggregates at `src/Domain/QueryPilot.Domain/` (REQ-NL2SQL-FR-001, FR-002, FR-005, FR-006, FR-015)

**Checkpoint**: Foundation ready — user story implementation can now begin in parallel.

---

## Phase 3: User Story 1 - Schema-Aware Query Generation (Priority: P1) 🎯 MVP

**Goal**: A data analyst connects a database, asks a question in plain
English, and receives a correct, governed SQL query they can review.

**Independent Test**: Register a Postgres datasource, ask
"show me total sales by region for last quarter", receive a valid
`GeneratedQuery` with `confidence ≥ 0.7`, non-empty
`grounding_citations`, and `validation_status` of `passed` or `skipped`
within 6 seconds p95. (REQ-NL2SQL-SC-001, SC-002)

### Tests for User Story 1

- [X] T033 [P] [US1] Contract test for `POST /v1/queries` and `POST /v1/queries/{id}/clarify` at `tests/contract/test_post_queries.py` (REQ-NL2SQL-FR-003)
- [X] T034 [P] [US1] Integration test for full NL→SQL happy path at `tests/integration/test_nl_to_sql_happy_path.py` (REQ-NL2SQL-SC-002)
- [X] T035 [P] [US1] AI eval harness test on BIRD-SQL subset (≥ 10 questions) at `tests/ai-eval/test_bird_sql_subset.py` (REQ-NL2SQL-SC-002, REQ-NL2SQL-IV)

### Implementation for User Story 1

- [X] T036 [P] [US1] Add `QueryRequest`, `GeneratedQuery`, `DisambiguationPrompt`, `RedactionMap` domain entities at `src/Domain/QueryPilot.Domain/Queries/` (REQ-NL2SQL-FR-003, FR-004, FR-012)
- [X] T037 [P] [US1] Add EF Core entity configurations + migration at `src/Infrastructure/QueryPilot.Infrastructure/Persistence/Configurations/QueryRequestConfiguration.cs` (REQ-NL2SQL-FR-003)
- [X] T038 [P] [US1] Implement `QueryRequest` repository at `src/Application/QueryPilot.Application/Queries/QueryRequestRepository.cs` (REQ-NL2SQL-FR-003)
- [X] T039 [US1] Implement Presidio PII redaction pipeline at `src/AI/QueryPilot.Agent/guardrails/pii_redaction.py` (REQ-NL2SQL-FR-016, REQ-NL2SQL-III)
- [X] T040 [P] [US1] Implement prompt-injection classifier wrapper at `src/AI/QueryPilot.Agent/guardrails/injection_classifier.py` (REQ-NL2SQL-III)
- [X] T041 [P] [US1] Implement tool allowlist runtime at `src/AI/QueryPilot.Agent/agent/tool_allowlist.py` keyed by role (REQ-NL2SQL-III)
- [X] T042 [P] [US1] Implement schema retrieval tool (`list_schemas`, `get_table_ddl`, `sample_rows`) at `src/AI/QueryPilot.Agent/tools/schema_tools.py` (REQ-NL2SQL-FR-004)
- [X] T043 [P] [US1] Implement pgvector retrieval helper at `src/Infrastructure/QueryPilot.Infrastructure/Persistence/SchemaRetriever.cs` (REQ-NL2SQL-FR-002, FR-004)
- [X] T044 [US1] Implement LangGraph ReAct agent at `src/AI/QueryPilot.Agent/agent/nl_to_sql_agent.py` emitting `Generated`/`Clarifying`/`Failed` (REQ-NL2SQL-FR-003, FR-004, FR-012)
- [X] T045 [P] [US1] Generate Python gRPC stubs at `src/AI/QueryPilot.Agent/proto/agent_pb2.py` from `src/Shared/proto/agent.proto` (REQ-NL2SQL-contracts-agent)
- [X] T046 [P] [US1] Generate C# gRPC client at `src/Api/QueryPilot.Api/Grpc/AgentGrpcClient.cs` from `src/Shared/proto/agent.proto` (REQ-NL2SQL-contracts-agent)
- [X] T047 [US1] Implement `AgentGateway` .NET adapter at `src/Api/QueryPilot.Api/Gateways/AgentGateway.cs` calling the AI service (REQ-NL2SQL-III)
- [X] T048 [US1] Implement `QueriesController` (`POST /v1/queries`, `POST /v1/queries/{id}/clarify`, `GET /v1/queries/{id}`) at `src/Api/QueryPilot.Api/Controllers/QueriesController.cs` (REQ-NL2SQL-FR-003)
- [X] T049 [P] [US1] Implement `DatasourcesController` (`POST /v1/datasources`, `GET /v1/datasources`, `GET /v1/datasources/{id}/schema`) at `src/Api/QueryPilot.Api/Controllers/DatasourcesController.cs` (REQ-NL2SQL-FR-001, FR-002)
- [X] T050 [P] [US1] Implement datasource registration service at `src/Application/QueryPilot.Application/Datasources/DatasourceService.cs` (REQ-NL2SQL-FR-001)
- [X] T051 [P] [US1] Implement schema ingestion background worker at `src/Application/QueryPilot.Application/Datasources/SchemaIngestionWorker.cs` writing to `schema_metadata` and `schema_embedding` (REQ-NL2SQL-FR-002)
- [X] T052 [P] [US1] Wire audit log entry for `datasource.registered` and `query.generated` in `QueriesController` and `DatasourcesController` (REQ-NL2SQL-FR-006)
- [X] T053 [US1] Implement React query composer + disambiguation card at `src/Api/QueryPilot.Web/src/features/queries/QueryComposer.tsx` (REQ-NL2SQL-FR-003)
- [X] T054 [P] [US1] Implement generated-SQL viewer with citations and explanation at `src/Api/QueryPilot.Web/src/features/queries/GeneratedSqlViewer.tsx` (REQ-NL2SQL-FR-012)
- [X] T055 [P] [US1] Add correlation-id propagation through fetch + state at `src/Api/QueryPilot.Web/src/lib/apiClient.ts` (REQ-NL2SQL-VI)
- [X] T056 [US1] Wire Polly resilience policies (retry+jitter, circuit breaker, bulkhead, timeout) for AI + datasource calls at `src/Api/QueryPilot.Api/Resilience/PollyPolicies.cs` (REQ-NL2SQL-VI)
- [X] T057 [US1] Author unit tests for `QueryRequest` state machine and `GeneratedQuery` validation at `tests/unit/test_query_request_state_machine.cs` (REQ-NL2SQL-FR-003)

**Checkpoint**: At this point, User Story 1 is fully functional and testable independently — this is the **MVP**.

---

## Phase 4: User Story 2 - Governed Query Execution (Priority: P1)

**Goal**: A business user runs a generated query and sees results, with
row- and column-level security enforced so they only see data they are
authorized to view.

**Independent Test**: A user with a row predicate and a column denylist
executes a generated query; result set is restricted to their authorized
scope, restricted columns are omitted, and the audit log contains a
`query.execute` entry with non-empty `policy_ids_applied`.
(REQ-NL2SQL-FR-005, FR-006, REQ-NL2SQL-SC-003, REQ-NL2SQL-SC-005)

### Tests for User Story 2

- [X] T058 [P] [US2] Contract test for `POST /v1/queries/{id}/execute` at `tests/contract/test_post_queries_execute.py` (REQ-NL2SQL-FR-005)
- [X] T059 [P] [US2] Tenant-isolation test: cross-tenant query attempt is rejected with 404 at `tests/integration/QueryPilot.TenantIsolationTests/CrossTenantQueryTests.cs` (REQ-NL2SQL-FR-015, REQ-NL2SQL-SC-003)
- [X] T060 [P] [US2] Integration test: row predicate + column denylist enforced on real Postgres at `tests/integration/test_policy_enforcement.py` (REQ-NL2SQL-FR-005)

### Implementation for User Story 2

- [X] T061 [P] [US2] Add `AccessPolicy` entity + configuration + migration at `src/Domain/QueryPilot.Domain/Policies/AccessPolicy.cs` (REQ-NL2SQL-FR-005)
- [X] T062 [P] [US2] Implement `AccessPoliciesController` (`POST /v1/access-policies`, `GET /v1/access-policies`, `PATCH`, `DELETE`) at `src/Api/QueryPilot.Api/Controllers/AccessPoliciesController.cs` (REQ-NL2SQL-FR-005)
- [X] T063 [US2] Implement `QueryExecutionService` at `src/Execution/QueryPilot.Execution/QueryExecutionService.cs` taking `(tenantId, subject, datasourceId, sqlText)` and applying `PolicyQueryBuilder` (REQ-NL2SQL-FR-005, FR-015)
- [X] T064 [US2] Implement `ExecutionsController` (`POST /v1/queries/{id}/execute`) calling `QueryExecutionService` and writing audit log entry (REQ-NL2SQL-FR-005, FR-006)
- [X] T065 [P] [US2] Add `QueryRequest.status='executed'` transition in `QueryRequest` aggregate (REQ-NL2SQL-FR-005)
- [X] T066 [P] [US2] Emit `querypilot.v1.query.executed` event from outbox on success and `query.failed` on policy denial (REQ-NL2SQL-events)
- [X] T067 [P] [US2] Implement QES → vault lookup with per-request secret retrieval and per-tenant connection scoping at `src/Execution/QueryPilot.Execution/VaultLookup/` (REQ-NL2SQL-FR-017)
- [X] T068 [US2] Implement React execution panel with typed result set rendering at `src/Api/QueryPilot.Web/src/features/queries/ExecutionPanel.tsx` (REQ-NL2SQL-FR-005)
- [X] T069 [P] [US2] Implement policy management UI at `src/Api/QueryPilot.Web/src/features/policies/PolicyEditor.tsx` (REQ-NL2SQL-FR-005)
- [X] T070 [US2] Author unit tests for `PolicyQueryBuilder` (allow/deny merging, priority sort, parameterized predicates) at `tests/unit/test_policy_query_builder.cs` (REQ-NL2SQL-FR-005)
- [X] T071 [US2] Add `gitleaks` pre-commit and CI secret-scan; ensure no raw credentials in repos (REQ-NL2SQL-V)

**Checkpoint**: US1 + US2 are now both end-to-end functional with governance; this is the **secure MVP**.

---

## Phase 5: User Story 3 - Query Validation & Dry Run (Priority: P2)

**Goal**: A user validates a generated query against governance rules
and previews its impact before execution.

**Independent Test**: A user submits a generated query for validation;
the system returns `validation_status`, an `EXPLAIN` plan, and an
estimated row count within 2s. A query that contains DDL/DML is rejected
with `policy_violation`. (REQ-NL2SQL-FR-007, FR-008, REQ-NL2SQL-SC-005)

### Tests for User Story 3

- [X] T072 [P] [US3] Contract test for `POST /v1/queries/{id}/validate` at `tests/contract/test_post_queries_validate.py` (REQ-NL2SQL-FR-007)
- [X] T073 [P] [US3] Integration test: DDL/DML rejection at `tests/integration/test_validate_ddl_dml_rejection.py` (REQ-NL2SQL-FR-007)
- [X] T074 [P] [US3] Integration test: dry-run explain plan matches `EXPLAIN ANALYZE` within tolerance at `tests/integration/test_dry_run_accuracy.py` (REQ-NL2SQL-FR-008)

### Implementation for User Story 3

- [X] T075 [P] [US3] Implement SQL safety linter (DDL/DML detector, allow only SELECT/CTE in v1) at `src/Application/QueryPilot.Application/Validation/SqlSafetyLinter.cs` (REQ-NL2SQL-FR-007)
- [X] T076 [P] [US3] Implement `validate_sql` and `dry_run` Python tools calling QES at `src/AI/QueryPilot.Agent/tools/validation_tools.py` (REQ-NL2SQL-FR-007, FR-008)
- [X] T077 [US3] Implement `AgentGateway.Validate` gRPC method dispatch at `src/Api/QueryPilot.Api/Gateways/AgentGateway.cs` (REQ-NL2SQL-contracts-agent)
- [X] T078 [P] [US3] Implement `POST /v1/queries/{id}/validate` endpoint in `QueriesController` (REQ-NL2SQL-FR-007)
- [X] T079 [P] [US3] Add `validation_status` / `validation_reasons` persistence to `GeneratedQuery` (REQ-NL2SQL-FR-007)
- [X] T080 [US3] Implement React validation panel with pass/fail, reasons, and dry-run plan viewer at `src/Api/QueryPilot.Web/src/features/queries/ValidationPanel.tsx` (REQ-NL2SQL-FR-007, FR-008)
- [X] T081 [US3] Author unit tests for `SqlSafetyLinter` (positive and negative cases) at `tests/unit/test_sql_safety_linter.cs` (REQ-NL2SQL-FR-007)
- [X] T082 [P] [US3] Wire audit log entry for `query.validate` and `query.dry_run` (REQ-NL2SQL-FR-006)

**Checkpoint**: US1 + US2 + US3 are functional; user can validate before executing.

---

## Phase 6: User Story 4 - Saved Queries & Semantic Layer (Priority: P2)

**Goal**: A user saves a useful query with a business-friendly name and
description, with versioning and parameterization, so the team can reuse
it without rewriting.

**Independent Test**: User saves a parameterized query as
"Monthly Sales by Region" (parameter `region`), another team member
discovers it via `GET /v1/saved-queries` and executes it with
`{region: "WEST"}` in < 30 seconds. Adding a new revision creates an
immutable `SavedQueryRevision` and the current revision pointer advances.
(REQ-NL2SQL-FR-009, FR-010, FR-011, REQ-NL2SQL-SC-004)

### Tests for User Story 4

- [X] T083 [P] [US4] Contract test for `POST /v1/saved-queries`, `POST /v1/saved-queries/{id}/revisions`, `POST /v1/saved-queries/{id}/execute` at `tests/contract/test_saved_queries.py` (REQ-NL2SQL-FR-009, FR-010)
- [X] T084 [P] [US4] Integration test: discovery and parameter binding in < 30s at `tests/integration/test_saved_query_discovery.py` (REQ-NL2SQL-SC-004)
- [X] T085 [P] [US4] Integration test: schema-drift detection flags saved query on missing column at `tests/integration/test_schema_drift_saved_query.py` (REQ-NL2SQL-FR-011)

### Implementation for User Story 4

- [X] T086 [P] [US4] Add `SavedQuery` and `SavedQueryRevision` entities + configuration + migration at `src/Domain/QueryPilot.Domain/SavedQueries/` (REQ-NL2SQL-FR-009, FR-010)
- [X] T087 [US4] Implement `SavedQueryService` with `Publish`, `AddRevision`, `ExecuteCurrent` at `src/Application/QueryPilot.Application/SavedQueries/SavedQueryService.cs` (REQ-NL2SQL-FR-009, FR-010)
- [X] T088 [P] [US4] Implement `SavedQueriesController` (`POST /v1/saved-queries`, `GET /v1/saved-queries`, `GET /v1/saved-queries/{id}`, `GET /v1/saved-queries/{id}/revisions`, `POST .../revisions`, `POST .../execute`) at `src/Api/QueryPilot.Api/Controllers/SavedQueriesController.cs` (REQ-NL2SQL-FR-009, FR-010)
- [X] T089 [P] [US4] Implement schema-drift detector that flags affected saved queries at `src/Application/QueryPilot.Application/Datasources/SchemaDriftDetector.cs` (REQ-NL2SQL-FR-011)
- [X] T090 [US4] Wire QES to accept saved-query parameters and bind at execution time at `src/Execution/QueryPilot.Execution/QueryExecutionService.cs` (REQ-NL2SQL-FR-010)
- [X] T091 [P] [US4] Emit `querypilot.v1.saved_query.published` and `querypilot.v1.saved_query.revision_added` events (REQ-NL2SQL-events)
- [X] T092 [US4] Implement React saved-query library with parameter binder at `src/Api/QueryPilot.Web/src/features/savedQueries/SavedQueryLibrary.tsx` (REQ-NL2SQL-FR-010)
- [X] T093 [P] [US4] Implement parameter input form (typed, validated, keyboard-navigable) at `src/Api/QueryPilot.Web/src/features/savedQueries/ParameterBinder.tsx` (REQ-NL2SQL-FR-010)
- [X] T094 [P] [US4] Implement saved-query "needs review" badge on schema-drift at `src/Api/QueryPilot.Web/src/features/savedQueries/DriftBadge.tsx` (REQ-NL2SQL-FR-011)
- [X] T095 [US4] Author unit tests for revision immutability and current-revision pointer at `tests/unit/test_saved_query_revision.cs` (REQ-NL2SQL-FR-009)
- [X] T096 [US4] Wire audit log entries for `saved_query.publish` and `saved_query.revision_added` (REQ-NL2SQL-FR-006)

**Checkpoint**: US1 + US2 + US3 + US4 are functional; saved queries work end-to-end with versioning and drift detection.

---

## Phase 7: User Story 5 - Result Explanation & Visualization (Priority: P3)

**Goal**: A user sees query results explained in plain language alongside
a chart, making the data immediately understandable without manual
analysis.

**Independent Test**: User runs a query returning sales by region; the
system returns a `summary` mentioning the top region, a `chart_hint`
with `type: "bar"` and valid `x`/`y` column names, and at least one
citation per claim. (REQ-NL2SQL-FR-013, FR-014)

### Tests for User Story 5

- [X] T097 [P] [US5] Contract test for the `explanation` block in `POST /v1/queries/{id}/execute` at `tests/contract/test_explanation_block.py` (REQ-NL2SQL-FR-013)
- [X] T098 [P] [US5] AI eval test: explanation faithfulness on golden set at `tests/ai-eval/test_explanation_faithfulness.py` (REQ-NL2SQL-III, REQ-NL2SQL-IV)

### Implementation for User Story 5

- [X] T099 [P] [US5] Implement output classifier for unsafe summaries at `src/AI/QueryPilot.Agent/guardrails/output_classifier.py` (REQ-NL2SQL-III)
- [X] T100 [US5] Implement `Explain` agent at `src/AI/QueryPilot.Agent/agent/explain_agent.py` taking typed result rows and returning summary, citations, chart hint (REQ-NL2SQL-FR-013, FR-014)
- [X] T101 [P] [US5] Implement `AgentGateway.Explain` gRPC method dispatch at `src/Api/QueryPilot.Api/Gateways/AgentGateway.cs` (REQ-NL2SQL-contracts-agent)
- [X] T102 [P] [US5] Add `explanation` block to execution response shape in `ExecutionsController` (REQ-NL2SQL-FR-013, FR-014)
- [X] T103 [US5] Implement chart selector (bar/line/scatter/area/table) at `src/AI/QueryPilot.Agent/agent/chart_selector.py` (REQ-NL2SQL-FR-014)
- [X] T104 [US5] Implement React chart renderer using Visx primitives at `src/Api/QueryPilot.Web/src/features/results/ResultChart.tsx` (REQ-NL2SQL-FR-014)
- [X] T105 [P] [US5] Implement React summary panel with citations and "show reasoning" disclosure at `src/Api/QueryPilot.Web/src/features/results/SummaryPanel.tsx` (REQ-NL2SQL-FR-013)
- [X] T106 [P] [US5] Wire a11y: keyboard-navigable chart, screen-reader summary, color-contrast safe palette (REQ-NL2SQL-a11y)
- [X] T107 [US5] Author unit tests for `chart_selector` decision table at `tests/unit/test_chart_selector.py` (REQ-NL2SQL-FR-014)

**Checkpoint**: All five user stories are independently functional.

---

## Phase 8: Polish & Cross-Cutting Concerns

**Purpose**: Improvements that affect multiple user stories.

- [X] T108 [P] Author end-user docs in `docs/user-guide/` covering registration, query, validation, saved queries, results
- [X] T109 [P] Author operator runbook in `docs/operator-runbook/` covering deploy, observability, incident response, secret rotation
- [X] T110 [P] Author developer onboarding in `docs/dev-onboarding/` covering local stack, Aspire, AI eval harness, contract tests
- [X] T111 [P] Add `AuditLogController` (`GET /v1/audit-log`) restricted to `Admin`/`TenantOwner` at `src/Api/QueryPilot.Api/Controllers/AuditLogController.cs` (REQ-NL2SQL-FR-006)
- [X] T112 [P] Add tenant admin endpoints (`POST /v1/tenants`, `POST /v1/tenants/{id}/members`, `PATCH .../members/{userId}`) at `src/Api/QueryPilot.Api/Controllers/TenantsController.cs` (REQ-NL2SQL-FR-015)
- [X] T113 Implement OpenTelemetry → Azure Monitor exporter wiring and SLO alert rules at `infra/terraform/observability/` (REQ-NL2SQL-VI, REQ-NL2SQL-SC-002)
- [X] T114 [P] Implement rate limiting at the gateway (60 rpm read, 10 rpm LLM-backed) with `Retry-After` at `src/Api/QueryPilot.Api/Middleware/RateLimitMiddleware.cs` (REQ-NL2SQL-VI)
- [X] T115 [P] Implement Snyk/Dependabot config at `.github/dependabot.yml` and SAST (CodeQL) at `.github/workflows/codeql.yml` (REQ-NL2SQL-V)
- [X] T116 [P] Implement progressive rollout via Argo Rollouts at `infra/helm/rollouts/` (REQ-NL2SQL-V)
- [X] T117 [P] Implement progressive rollout smoke tests (canary step gates) at `tests/integration/test_canary_smoke.py` (REQ-NL2SQL-V)
- [X] T118 [P] Author golden NL→SQL evaluation set in `tests/ai-eval/golden/` with ≥ 100 tenant-curated questions
- [X] T119 [P] Author tenant-isolation fuzz tests in `tests/integration/QueryPilot.TenantIsolationTests/FuzzTests.cs` (REQ-NL2SQL-V)
- [X] T120 [P] Author threat model document in `docs/security/threat-model.md` covering injection, SSRF, secret leak, cross-tenant (REQ-NL2SQL-V)
- [X] T121 [P] Add secret rotation policy and test at `tests/integration/test_credential_rotation.py` (REQ-NL2SQL-FR-017)
- [X] T122 Add `azd` template for one-command Azure deploy at `azure.yaml` and `infra/azure/` (REQ-NL2SQL-V)
- [X] T123 [P] Performance test: validate p95 < 6s grounded answer, p95 < 200ms reads, p95 < 400ms writes at `tests/integration/test_performance_budgets.py` (REQ-NL2SQL-VI, REQ-NL2SQL-SC-002, SC-006)
- [X] T124 [P] Author cloud-portability design notes at `docs/portability/aws-gcp-notes.md` documenting the AWS/GCP equivalents for every Azure-specific dependency in `infra/terraform/subscription/` (REQ-NL2SQL-V, Constitution §Tech Standards — portability) (addresses analyze A1)
- [X] T125 [P] Run quickstart.md validation scenarios 1-10 and capture evidence in `docs/validation/quickstart-evidence.md` (REQ-NL2SQL-SC-001..SC-006)

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: No dependencies — can start immediately.
- **Foundational (Phase 2)**: Depends on Setup completion — **BLOCKS** all user stories.
- **User Stories (Phase 3–7)**: All depend on Foundational phase completion.
  - User stories can then proceed in parallel (if staffed).
  - Or sequentially in priority order (P1 → P2 → P3).
- **Polish (Phase 8)**: Depends on all desired user stories being complete.

### User Story Dependencies

- **US1 (P1) — Schema-Aware Query Generation**: Can start after Foundational. **No dependencies on other stories.** This is the MVP.
- **US2 (P1) — Governed Query Execution**: Can start after Foundational. Reuses `GeneratedQuery` from US1 but is independently testable (uses a stub `GeneratedQuery` in tests).
- **US3 (P2) — Validation & Dry Run**: Can start after Foundational. Reuses `GeneratedQuery` from US1; independently testable.
- **US4 (P2) — Saved Queries & Semantic Layer**: Can start after Foundational. Reuses `GeneratedQuery` shape from US1; independently testable.
- **US5 (P3) — Result Explanation & Visualization**: Can start after Foundational. Reuses the execution result envelope from US2; independently testable.

All five stories are **independently testable** after Foundational. There
are no cross-story blockers beyond the shared schema.

### Within Each User Story

1. Tests are written and shown to FAIL before implementation (Red-Green-Refactor per Constitution IV).
2. Domain entities / configurations before repositories.
3. Repositories before services.
4. Services before controllers.
5. Controllers before UI.
6. Audit log entries wired in every state-changing controller.
7. Story checkpoint validated before moving to the next priority.

### Parallel Opportunities

- All Setup tasks marked `[P]` can run in parallel.
- All Foundational tasks marked `[P]` can run in parallel (within Phase 2).
- Once Foundational phase completes, all five user stories can start in parallel (if team capacity allows).
- All tests for a user story marked `[P]` can run in parallel.
- Domain entities / configurations within a story marked `[P]` can run in parallel.
- Different user stories can be worked on by different team members.
- US1 + US2 (both P1) should be merged into the secure MVP.

---

## Parallel Examples

### User Story 1 (US1)

```bash
# Launch all US1 tests together:
Task: "Contract test for POST /v1/queries at tests/contract/test_post_queries.py"
Task: "Integration test for NL→SQL happy path at tests/integration/test_nl_to_sql_happy_path.py"
Task: "AI eval harness test on BIRD-SQL subset at tests/ai-eval/test_bird_sql_subset.py"

# Launch all US1 entities together (independent files):
Task: "Add QueryRequest/GeneratedQuery/DisambiguationPrompt/RedactionMap at src/Domain/QueryPilot.Domain/Queries/"
Task: "Add EF Core configurations + migration at src/Infrastructure/QueryPilot.Infrastructure/Persistence/Configurations/"
Task: "Add QueryRequest repository at src/Application/QueryPilot.Application/Queries/QueryRequestRepository.cs"

# Launch all US1 frontend components together (independent files):
Task: "QueryComposer at src/Api/QueryPilot.Web/src/features/queries/QueryComposer.tsx"
Task: "GeneratedSqlViewer at src/Api/QueryPilot.Web/src/features/queries/GeneratedSqlViewer.tsx"
Task: "apiClient correlation-id wiring at src/Api/QueryPilot.Web/src/lib/apiClient.ts"
```

### User Story 2 (US2)

```bash
# Launch all US2 tests together:
Task: "Contract test for POST /v1/queries/{id}/execute at tests/contract/test_post_queries_execute.py"
Task: "Tenant-isolation test for cross-tenant query at tests/integration/QueryPilot.TenantIsolationTests/CrossTenantQueryTests.cs"
Task: "Integration test for row predicate + column denylist at tests/integration/test_policy_enforcement.py"

# Launch all US2 implementation tasks that are independent:
Task: "AccessPolicy entity + configuration + migration at src/Domain/QueryPilot.Domain/Policies/AccessPolicy.cs"
Task: "AccessPoliciesController at src/Api/QueryPilot.Api/Controllers/AccessPoliciesController.cs"
Task: "QES vault lookup at src/Execution/QueryPilot.Execution/VaultLookup/"
Task: "ExecutionPanel at src/Api/QueryPilot.Web/src/features/queries/ExecutionPanel.tsx"
```

---

## Implementation Strategy

### MVP First (US1 only, P1)

1. Complete Phase 1: Setup.
2. Complete Phase 2: Foundational.
3. Complete Phase 3: User Story 1 (Schema-Aware Query Generation).
4. **STOP and VALIDATE**: Run quickstart scenarios 1, 2, 3, 10 (registration, end-to-end NL→SQL, disambiguation, PII redaction).
5. Deploy / demo if ready.

This delivers the **core value proposition** of the product — a user can
ask a question and get a SQL query. It does not yet execute the query or
enforce policies.

### Secure MVP (US1 + US2, P1 + P1)

6. Complete Phase 4: User Story 2 (Governed Query Execution).
7. **STOP and VALIDATE**: Run quickstart scenarios 4, 5, 6 (row/column
   policies, validation, DDL/DML rejection, dry-run accuracy).
8. Deploy / demo.

This is the **production-ready minimum** for a regulated environment:
every query is executed through a governed path, every action is
audited, and tenant isolation is enforced.

### Incremental Delivery

9. Complete Phase 5: User Story 3 (Validation & Dry Run). Independent value.
10. Complete Phase 6: User Story 4 (Saved Queries & Semantic Layer).
    Independent value; turns ad-hoc questions into team assets.
11. Complete Phase 7: User Story 5 (Result Explanation & Visualization).
    Independent value; differentiator for non-analyst users.
12. Complete Phase 8: Polish & cross-cutting concerns.

### Parallel Team Strategy

With multiple developers:

1. Team completes Setup + Foundational together (T001..T032).
2. Once Foundational is done:
   - Developer A: US1 + US3 (NL→SQL pipeline)
   - Developer B: US2 + QES hardening
   - Developer C: US4 (saved queries + drift detection)
   - Developer D: US5 (explanation + chart selection)
3. Phase 8 (Polish) absorbs the remaining integration work.

---

## Notes

- `[P]` tasks = different files, no dependencies on incomplete tasks.
- `[Story]` label maps task to specific user story for traceability.
- Each user story is independently completable and testable after Phase 2.
- Tests fail before implementing (Constitution IV, Red-Green-Refactor).
- Every state-changing controller writes an audit log entry (REQ-NL2SQL-FR-006).
- Every LLM call passes through PII redaction + injection/output classifiers (Constitution III).
- Tenant isolation is enforced at the data layer AND the application layer; tests in
  `tests/integration/QueryPilot.TenantIsolationTests` are required to pass on every change.
- AI eval thresholds are non-negotiable (Constitution IV); CI fails the build if any threshold drops.
- Avoid: vague tasks, same-file conflicts, cross-story dependencies that break independence.
