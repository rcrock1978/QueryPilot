# API Contract: NL-to-SQL Copilot (v1)

**Feature**: 001-nl2sql-copilot
**Version**: 1.0.0
**Date**: 2026-07-03
**Audience**: Frontend (React), AI Service (Python), External integrators

## Overview

The QueryPilot public API is a single REST surface exposed by the API
Gateway. All endpoints are JSON over HTTPS, authenticated via OIDC bearer
tokens (Microsoft Entra ID for human users; client-credentials for the
AI service). All responses are tenant-scoped; the API will not return
data from a tenant the caller is not a member of.

### Conventions

- Base URL: `https://api.querypilot.example/v1`
- Auth: `Authorization: Bearer <oidc-token>`
- Content-Type: `application/json; charset=utf-8`
- IDs: `uuid v7` strings
- Timestamps: RFC 3339 UTC
- Errors: RFC 7807 `application/problem+json`
- Pagination: cursor-based (`?cursor=<opaque>&limit=50`, max 200)
- Idempotency: `Idempotency-Key` header on POST/PUT
- Correlation: every request must include `X-Correlation-Id` (uuid v4);
  the gateway echoes it in the response and propagates it to all
  downstream services and the audit log.

### Versioning

- The URL prefix carries the major version (`/v1`).
- Breaking changes ship under `/v2`; non-breaking additions to `/v1`
  are documented in `CHANGELOG.md` per release.

### Rate limits

- 60 requests/minute/user for read endpoints.
- 10 requests/minute/user for `POST /queries` and
  `POST /queries/{id}/execute` (LLM-backed paths).
- 429 responses include `Retry-After` (seconds).

---

## Common types

```jsonc
// Tenant
{
  "id": "0190a3b4-7c2e-7abc-9def-...",
  "name": "Acme Analytics",
  "slug": "acme"
}

// Problem (RFC 7807)
{
  "type": "https://api.querypilot.example/problems/validation",
  "title": "Validation failed",
  "status": 422,
  "detail": "datasource_id is required",
  "instance": "/v1/queries",
  "errors": [
    { "field": "datasource_id", "code": "required" }
  ]
}
```

---

## 1. Datasources

### `POST /v1/datasources`

Register a new datasource. Credentials are not stored in the response
or audit log; only a `credential_ref` is returned.

**Request**
```json
{
  "name": "Acme Warehouse",
  "engine": "postgres",
  "host": "warehouse.acme.example",
  "port": 5432,
  "database_name": "analytics",
  "credentials": {
    "user": "readonly",
    "password": "<vault-bound; not echoed back>"
  },
  "tags": ["finance"]
}
```

**Response 201**
```json
{
  "id": "0190a3b4-7c2e-7abc-9def-...",
  "tenant_id": "0190a3b4-...",
  "name": "Acme Warehouse",
  "engine": "postgres",
  "host": "warehouse.acme.example",
  "port": 5432,
  "database_name": "analytics",
  "credential_ref": "vault://tenants/0190.../datasources/0190...",
  "status": "active",
  "schema_ingested_at": "2026-07-03T18:42:11Z",
  "created_at": "2026-07-03T18:42:11Z",
  "updated_at": "2026-07-03T18:42:11Z"
}
```

**Errors**
- `409` — name already exists in tenant.
- `422` — validation error (engine unknown, missing fields).
- `502` — datasource test-connection failed.

### `GET /v1/datasources`

List datasources in the caller's tenant.

**Query params**: `cursor`, `limit`, `status`, `engine`, `q` (name search)

**Response 200**
```json
{
  "items": [ /* Datasource */ ],
  "next_cursor": "eyJzIjoi...",
  "has_more": true
}
```

### `GET /v1/datasources/{id}`

Fetch a single datasource. 404 if not in caller's tenant.

### `DELETE /v1/datasources/{id}`

Soft-disable a datasource. Existing saved queries and audit entries are
retained; new queries are rejected with `409`.

### `POST /v1/datasources/{id}/rotate-credentials`

Replaces the credential entry in the vault. Returns the new
`credential_ref`. Triggers an audit log entry
`datasource.rotate_credentials`.

---

## 2. Queries

### `POST /v1/queries`

Submit a natural-language question. The system may respond with either
a `generated` SQL, a `clarifying` disambiguation, or a `failed` error.

**Request**
```json
{
  "datasource_id": "0190a3b4-...",
  "question": "Show me total sales by region for last quarter",
  "conversation_id": "0190a3b4-..."
}
```

**Response 200 — `generated`**
```json
{
  "id": "0190a3b4-...",
  "status": "generated",
  "generated_query": {
    "id": "0190a3b4-...",
    "sql_text": "SELECT region, SUM(amount) FROM sales WHERE quarter = 'Q2' GROUP BY region",
    "explanation": "Groups sales by region for the previous quarter and sums the amount column.",
    "confidence": 0.91,
    "grounding_citations": [
      { "table": "public.sales", "column": "amount" }
    ],
    "validation_status": "passed",
    "validation_reasons": []
  }
}
```

**Response 200 — `clarifying`**
```json
{
  "id": "0190a3b4-...",
  "status": "clarifying",
  "disambiguation": {
    "id": "0190a3b4-...",
    "question": "Which 'amount' did you mean?",
    "options": [
      { "key": "gross", "label": "Gross amount", "rationale": "Includes tax" },
      { "key": "net",   "label": "Net amount",   "rationale": "After discounts" }
    ],
    "candidate_interpretations": [
      { "key": "gross", "sql_preview": "SELECT SUM(gross_amount) ...", "confidence": 0.62 },
      { "key": "net",   "sql_preview": "SELECT SUM(net_amount) ...",   "confidence": 0.31 }
    ]
  }
}
```

**Response 200 — `failed`**
```json
{
  "id": "0190a3b4-...",
  "status": "failed",
  "error": {
    "code": "schema_not_ingested",
    "message": "Schema metadata for this datasource is not yet available."
  }
}
```

**Errors**
- `401` — missing/invalid token.
- `403` — caller not authorized for the datasource.
- `404` — datasource not found.
- `422` — question too long (>4 KB), empty, or invalid engine binding.
- `429` — rate-limited.
- `503` — AI service unavailable; safe to retry.

### `POST /v1/queries/{id}/clarify`

Submit the user's answer to a disambiguation prompt.

**Request**
```json
{
  "disambiguation_id": "0190a3b4-...",
  "selected_option_key": "gross"
}
```

**Response 200** — same shape as `POST /v1/queries` `generated` branch.

### `POST /v1/queries/{id}/validate`

Run validation (governance rules, type checks, cost estimate) on the
generated query without executing it.

**Response 200**
```json
{
  "validation_status": "passed",
  "validation_reasons": [],
  "estimated_row_count": 124,
  "estimated_cost_usd": 0.0012,
  "dry_run_explain_plan": "HashAggregate  (cost=120.00..130.00 rows=124)"
}
```

### `POST /v1/queries/{id}/execute`

Execute the generated query on the datasource through the governed
execution path. Only `generated` queries with `validation_status` in
(`passed`, `skipped`) can be executed.

**Request** (optional, only for parameterized saved queries)
```json
{
  "parameters": { "region": "WEST" }
}
```

**Response 200**
```json
{
  "execution_id": "0190a3b4-...",
  "columns": [
    { "name": "region", "type": "text" },
    { "name": "total",  "type": "numeric" }
  ],
  "rows": [
    ["WEST", 1234567.89],
    ["EAST",  987654.32]
  ],
  "row_count": 4,
  "duration_ms": 87,
  "explanation": {
    "summary": "Sales are highest in the West region, 30% above the next region.",
    "citations": [ { "row": 0, "field": "total", "claim": "West total" } ],
    "chart_hint": { "type": "bar", "x": "region", "y": "total" }
  }
}
```

**Response 200 — empty**
```json
{ "execution_id": "...", "columns": [...], "rows": [], "row_count": 0, "explanation": { "summary": "No rows matched." } }
```

**Errors**
- `403` — caller is not authorized to execute (policy denies).
- `409` — query not in `generated` state, or `validation_status=failed`.
- `504` — datasource timeout.

### `GET /v1/queries/{id}`

Fetch the latest state of a query, including any disambiguation
history and (if executed) the last execution result.

---

## 3. Saved queries

### `POST /v1/saved-queries`

Create a saved query. The body is the initial revision.

**Request**
```json
{
  "name": "Monthly Sales by Region",
  "description": "Totals by region, current month.",
  "datasource_id": "0190a3b4-...",
  "sql_text": "SELECT region, SUM(amount) FROM sales WHERE month = :month GROUP BY region",
  "parameters": [
    { "name": "month", "type": "text", "required": true }
  ],
  "tags": ["sales","monthly"]
}
```

**Response 201** — full `SavedQuery` with `current_revision`.

### `POST /v1/saved-queries/{id}/revisions`

Append a new immutable revision.

**Request**
```json
{
  "sql_text": "...",
  "parameters": [ ... ],
  "change_note": "Switched to gross_amount per finance request."
}
```

**Response 201** — new `SavedQueryRevision`.

### `GET /v1/saved-queries`

List saved queries in the caller's tenant.

**Query params**: `cursor`, `limit`, `datasource_id`, `tag`, `q`

### `GET /v1/saved-queries/{id}`

Fetch a saved query with its current revision.

### `GET /v1/saved-queries/{id}/revisions`

List all revisions (newest first).

### `POST /v1/saved-queries/{id}/execute`

Execute the current revision. Same request body as
`POST /v1/queries/{id}/execute`. On schema drift the endpoint returns
`409 SCHEMA_DRIFT` with the list of changed references.

---

## 4. Access policies

### `POST /v1/access-policies`

Create a policy. The `row_predicate` is parameterized at write time
and rendered at execute time.

**Request**
```json
{
  "datasource_id": "0190a3b4-...",
  "subject_role": "Analyst",
  "row_predicate": "tenant_partition = :subject.tenant_id",
  "column_denylist": ["public.users.ssn"],
  "priority": 100
}
```

**Response 201** — `AccessPolicy` (see data-model.md).

### `GET /v1/access-policies?datasource_id=...`

List policies (descending priority).

### `PATCH /v1/access-policies/{id}` / `DELETE /v1/access-policies/{id}`

Mutate or disable. Mutations are versioned; an audit log entry is
written for every change.

---

## 5. Audit log

### `GET /v1/audit-log`

Read the audit log. Restricted to `Admin` and `TenantOwner` roles.

**Query params**: `cursor`, `limit`, `actor_user_id`, `action`,
`resource_type`, `resource_id`, `from`, `to`

**Response 200**
```json
{
  "items": [
    {
      "id": "0190a3b4-...",
      "actor_user_id": "0190a3b4-...",
      "action": "query.execute",
      "resource_type": "datasource",
      "resource_id": "0190a3b4-...",
      "outcome": "success",
      "details": { "sql_hash": "sha256:...", "row_count": 4, "duration_ms": 87 },
      "correlation_id": "0190a3b4-...",
      "created_at": "2026-07-03T18:42:11Z"
    }
  ],
  "next_cursor": "...",
  "has_more": true
}
```

`details` never contains raw SQL or raw question text.

---

## 6. Tenants (admin)

Endpoints in this section require the `TenantOwner` role for the
target tenant. Used for first-run setup and onboarding.

### `POST /v1/tenants` — create tenant.
### `POST /v1/tenants/{id}/members` — invite user.
### `PATCH /v1/tenants/{id}/members/{userId}` — change role.
### `GET /v1/tenants/{id}` — read tenant metadata.

---

## 7. Schemas (introspection)

### `GET /v1/datasources/{id}/schema`

Returns the most recent `SchemaMetadata` snapshot. Paginated by table
when > 200 tables.

### `GET /v1/datasources/{id}/schema/drift`

Returns the diff between the most recent two snapshots. Used by the
schema-drift detector to flag saved queries.

---

## 8. Error catalog

| Code | HTTP | Meaning |
|---|---|---|
| `unauthorized` | 401 | missing/invalid token |
| `forbidden` | 403 | RBAC/ABAC denied |
| `not_found` | 404 | resource not in caller's tenant |
| `conflict` | 409 | name collision, invalid state transition, schema drift |
| `validation` | 422 | request body invalid |
| `rate_limited` | 429 | retry with backoff |
| `internal` | 500 | unexpected; safe to retry once with idempotency key |
| `ai_unavailable` | 503 | AI service degraded; retry |
| `datasource_timeout` | 504 | datasource did not respond in time |
| `policy_violation` | 422 | generated query violates an access policy |

---

## 9. Webhooks (outbound, optional v1.1)

For tenant integrations that want push notifications on schema drift
or new saved-query revisions:

- `POST https://<tenant-webhook>/...` signed with HMAC-SHA256.
- Events: `saved_query.published`, `saved_query.revision_added`,
  `datasource.schema_drift_detected`, `audit.policy_changed`.

Not in scope for v1.0; contract reserved for forward compatibility.

---

## 10. Schemas (OpenAPI)

A machine-readable OpenAPI 3.1 document ships with the implementation
at `src/Api/QueryPilot.Api/openapi.yaml`. The contract above is the
normative source; the OpenAPI is generated from it.
