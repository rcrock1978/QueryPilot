# Quickstart: NL-to-SQL Copilot

**Feature**: 001-nl2sql-copilot
**Date**: 2026-07-03

A runnable validation guide that proves the feature works end-to-end.
This document describes **how to verify** the implementation; it does
**not** contain implementation code. Implementation details live in
`tasks.md` and the implementation phase.

## Prerequisites

- .NET 10 SDK
- Python 3.12 with `uv` (or `poetry`)
- Docker + Docker Compose (for the local Aspire/dev stack)
- `psql` 16+ and `redis-cli`
- `azd` (Azure Developer CLI) — only for the Azure deploy path
- An OpenAI-compatible LLM endpoint (real or local via Ollama + a
  function-calling model such as `qwen2.5-coder:14b`)

## Local development stack

The .NET Aspire AppHost boots the full polyglot stack with one command:

```bash
dotnet run --project src/AppHost/QueryPilot.AppHost.csproj
```

This brings up:

| Service | Local URL |
|---|---|
| API gateway (.NET 10) | `http://localhost:5180` |
| Agent (Python 3.12) | `http://localhost:5181` (gRPC) |
| Web (React/Vite) | `http://localhost:5173` |
| Postgres 16 + pgvector | `localhost:5432` |
| Redis 7 | `localhost:6379` |
| Azure Service Bus emulator | `localhost:5672` |
| Vault emulator (or `vault dev`) | `http://localhost:8200` |
| OpenTelemetry collector | `http://localhost:4317` (OTLP gRPC) |

Health endpoints:

- `GET http://localhost:5180/health` — gateway liveness
- `GET http://localhost:5180/ready` — readiness (DB, Redis, agent)
- `GET http://localhost:5181/health` — agent liveness

## Validation scenarios

Each scenario maps to one or more `REQ-NL2SQL-*` acceptance criteria.
The scenarios are ordered by P1 → P2 → P3 from the spec.

### Scenario 1 — Register a datasource and ingest schema (P1)

**Pre-req**: A running Postgres instance with the `acme` demo database
and the demo schema from
`tests/Fixtures/db/acme-demo.sql`.

**Steps**:

1. `POST /v1/datasources` with a name, engine `postgres`, host
   `localhost:5432`, and credentials in the body.
2. Expect `201 Created` with `status: "active"` and a non-null
   `schema_ingested_at`.
3. `GET /v1/datasources/{id}/schema` and confirm the response includes
   the `public.orders` and `public.customers` tables.

**Pass criteria**:
- The datasource becomes `active` within 5 seconds. *(This measures
  datasource-activation latency, a sub-step of the spec's SC-001
  "first-time setup in < 3 minutes" budget. The 3-minute budget covers
  the full flow: register → schema ingest → first generated SQL;
  activation is a sub-second component of that budget.)*
- The schema contains ≥ 2 tables and ≥ 10 columns.
- An audit log entry `datasource.registered` exists.

### Scenario 2 — End-to-end NL-to-SQL with execution (P1)

**Pre-req**: Scenario 1 has passed.

**Steps**:

1. `POST /v1/queries` with `datasource_id` from Scenario 1 and
   `question: "show me total sales by region for last quarter"`.
2. Expect `200 OK` with `status: "generated"` and a SQL that includes
   `GROUP BY region`.
3. `POST /v1/queries/{id}/execute`.
4. Expect `200 OK` with at least one row in `rows`.

**Pass criteria**:
- The agent's `confidence` ≥ 0.7.
- `grounding_citations` is non-empty.
- The execution result row count is > 0 and matches a hand-rolled
  `SELECT region, SUM(amount) ...` reference query (within 0.5%
  tolerance).
- The whole flow completes in < 6 seconds p95.

### Scenario 3 — Interactive disambiguation (P1)

**Pre-req**: Scenario 2 has passed.

**Steps**:

1. `POST /v1/queries` with `question: "show me the amount"` against a
   schema that has both `orders.gross_amount` and `orders.net_amount`.
2. Expect `200 OK` with `status: "clarifying"` and an
   `options[]` array of length ≥ 2.
3. `POST /v1/queries/{id}/clarify` with `selected_option_key: "gross"`.
4. Expect a `generated` response whose SQL references
   `gross_amount`.

**Pass criteria**:
- The disambiguation round trip completes in < 4 seconds p95.
- The resulting SQL does not reference `net_amount`.
- An audit entry `query.clarify` is written.

### Scenario 4 — Row-level access policy enforcement (P1)

**Pre-req**: Scenario 2 has passed; two users (`alice@acme`,
`bob@acme`) belong to the tenant, both with role `Analyst`.

**Steps**:

1. As `TenantOwner`, create a policy:
   `POST /v1/access-policies` with
   `row_predicate: "region = :subject.region"` and
   `subject_role: "Analyst"`.
2. As `alice@acme`, set her user attribute `region: "WEST"` via
   `PATCH /v1/tenants/{tid}/members/{alice}` (test-only endpoint
   under `appsettings.Development.json`).
3. As `alice`, run
   `POST /v1/queries` with
   `question: "show me total sales by region"`.
4. `POST /v1/queries/{id}/execute`.
5. Expect only `WEST` rows in `rows[]`.

**Pass criteria**:
- Alice's result set is restricted to her region.
- An automated tenant-isolation test
  (`tests/Integration/TenantIsolationTests.cs`) passes.
- The audit log records `query.execute` with the `policy_ids_applied`
  list non-empty.

### Scenario 5 — Column-level redaction (P1)

**Pre-req**: Scenario 4.

**Steps**:

1. As `TenantOwner`, add a policy
   `column_denylist: ["public.customers.email"]`.
2. As `alice`, query
   `question: "show me customer emails for last month"`.
3. The agent's generated SQL MUST NOT reference `customers.email`
   (verified by automated test). The agent may surface a clarifying
   question or rewrite to a non-PII column.

**Pass criteria**:
- The generated SQL contains no `email` reference.
- The execution result does not include an `email` column.
- An audit entry `policy.column_redacted` is written.

### Scenario 6 — Validation & dry run (P2)

**Pre-req**: Scenario 2.

**Steps**:

1. Submit a query that aggregates a large fact table and joins three
   other tables.
2. `POST /v1/queries/{id}/validate`.
3. Expect `validation_status: "passed"` and a non-null
   `dry_run_explain_plan`.
4. Submit a query that uses `DROP` or `DELETE` directly.
5. Expect `validation_status: "failed"` with `policy_violation`.

**Pass criteria**:
- All DDL/DML outside `SELECT` is rejected before execution.
- `estimated_row_count` is within 50% of the actual
  `EXPLAIN ANALYZE` row count.

### Scenario 7 — Save a parameterized query and re-execute (P2)

**Pre-req**: Scenario 2.

**Steps**:

1. `POST /v1/saved-queries` with
   `parameters: [{name: "region", type: "text", required: true}]`.
2. `POST /v1/saved-queries/{id}/execute` with
   `parameters: {region: "WEST"}`.
3. Expect a successful execution restricted to `WEST`.
4. `POST /v1/saved-queries/{id}/revisions` with an updated SQL and
   `change_note: "..."`.
5. Re-execute; the response indicates the new revision.

**Pass criteria**:
- A new `SavedQueryRevision` is created; the old revision is
  immutable.
- The execution uses the current revision.
- The audit log shows `saved_query.published` and
  `saved_query.revision_added`.

### Scenario 8 — Schema drift detection (P2)

**Pre-req**: Scenario 7; a saved query references `public.orders.amount`.

**Steps**:

1. Apply the migration in
   `tests/Fixtures/db/drop-amount-column.sql` to remove
   `public.orders.amount`.
2. Wait for the next schema-ingest cycle (or trigger via
   `POST /v1/datasources/{id}/refresh-schema`).
3. `POST /v1/saved-queries/{id}/execute`.
4. Expect `409` with code `schema_drift_detected` and a list of the
   affected references.

**Pass criteria**:
- The system never silently executes a query that references a missing
  column.
- A `datasource.schema_drift_detected` event is emitted.
- The saved query is flagged for review in the UI.

### Scenario 9 — Result explanation and chart hint (P3)

**Pre-req**: Scenario 2.

**Steps**:

1. Run a query whose result has 1 categorical column and 1 numeric
   column (e.g., `region`, `total`).
2. Inspect the `explanation` block.

**Pass criteria**:
- `summary` is non-empty and references the top row.
- `citations` includes at least one entry with a `row` index.
- `chart_hint.type` is one of `bar`, `line`, `scatter`, `area`,
  `table` and `chart_hint.x` / `chart_hint.y` are valid column names.

### Scenario 10 — PII redaction (Constitution III)

**Pre-req**: Scenario 2.

**Steps**:

1. `POST /v1/queries` with
   `question: "Find orders for john.doe@example.com last week"`.
2. Inspect the persisted `redaction_map_id` and the audit log.

**Pass criteria**:
- The persisted `redaction_map_id` is non-null.
- The raw email is not present in any log line or audit log
  `details` field.
- The agent's prompt contained `<EMAIL_TOKEN>` instead of the raw
  address.
- The redacted value is restored in the final result.

## Test commands

- **Unit**: `dotnet test src/Tests/QueryPilot.UnitTests`
- **Contract**: `dotnet test src/Tests/QueryPilot.ContractTests`
- **Integration**: `dotnet test src/Tests/QueryPilot.IntegrationTests`
- **Architecture (ArchUnitNET)**: `dotnet test src/Tests/QueryPilot.ArchitectureTests`
- **AI evaluation harness**: `python -m pytest src/AI/tests/evals`
  (runs BIRD-SQL + Spider 2.0 + the golden set)
- **Tenant isolation**: `dotnet test src/Tests/QueryPilot.TenantIsolationTests`

## CI gate

The `ci.yml` GitHub Actions workflow runs the test pyramid in order
and **fails the build** if any of these are true:

- Any unit, contract, integration, or architecture test fails.
- Any AI eval falls below the thresholds in
  `.specify/quality/ai-eval-thresholds.yml`:
  `exact_match ≥ 0.50`, `execution_accuracy ≥ 0.70`,
  `citation_recall ≥ 0.95`, `injection_block_rate = 1.00`.
- A tenant-isolation test fails.
- A SAST/SCA/secret-scan finding has severity `high` or `critical`.
- Coverage on changed files < 80% (lines) and < 70% (branches).
- DCO sign-off is missing.

## Smoke test against a deployed environment

```bash
# after `azd up` against a test subscription
export QP_BASE=https://api.querypilot.eus.example
export QP_TOKEN=$(az account get-access-token --resource api://querypilot --query accessToken -o tsv)

curl -fsS -H "Authorization: Bearer $QP_TOKEN" "$QP_BASE/health"
curl -fsS -H "Authorization: Bearer $QP_TOKEN" "$QP_BASE/v1/datasources" | jq
```

## References

- Feature spec: [`spec.md`](./spec.md)
- Data model: [`data-model.md`](./data-model.md)
- API contract: [`contracts/api.md`](./contracts/api.md)
- Agent contract: [`contracts/agent.md`](./contracts/agent.md)
- Event contract: [`contracts/events.md`](./contracts/events.md)
- Research: [`research.md`](./research.md)
- Constitution: [`../../.specify/memory/constitution.md`](../../.specify/memory/constitution.md)
