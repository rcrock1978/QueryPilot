# Data Model: NL-to-SQL Copilot

**Feature**: 001-nl2sql-copilot
**Date**: 2026-07-03
**Source**: spec.md FR-001..FR-017; Key Entities; Edge Cases

All entities are tenant-scoped per Constitution V. Every table carries a
non-null `tenant_id` and the application injects a `tenant_id` predicate on
every query (Postgres RLS is enabled as defense-in-depth).

## Conventions

- IDs: `uuid v7` (sortable, generated application-side).
- Timestamps: `timestamptz` UTC, columns named `created_at` / `updated_at`.
- Soft-delete: `deleted_at timestamptz NULL` where required (audit tables
  use append-only and do not soft-delete).
- Tenant column: `tenant_id uuid NOT NULL` with `INDEX (tenant_id, ...)`
  on every query-path table.
- All enums are stored as `text` with a `CHECK` constraint enumerating
  valid values; cross-language parity is maintained via a shared schema
  package.

---

## Tenant

The root isolation unit. Owns all other entities.

| Field | Type | Notes |
|---|---|---|
| `id` | uuid v7 PK | |
| `name` | text NOT NULL | display name |
| `slug` | text NOT NULL UNIQUE | URL-safe, used in subdomains |
| `status` | text NOT NULL CHECK in ('active','suspended') | |
| `created_at` | timestamptz NOT NULL | |
| `updated_at` | timestamptz NOT NULL | |

**Validation**:
- `slug` must match `^[a-z0-9](-?[a-z0-9]){1,38}$`.
- `status` transitions: `suspended → active` only by `TenantOwner`.

---

## User

A principal that can sign in. Tenant-scoped; the same human may belong
to multiple tenants via separate `UserTenantMembership` rows.

| Field | Type | Notes |
|---|---|---|
| `id` | uuid v7 PK | global user id |
| `external_subject` | text NOT NULL UNIQUE | OIDC `sub` claim |
| `email` | text NOT NULL | |
| `display_name` | text | |
| `created_at` | timestamptz NOT NULL | |

### UserTenantMembership

| Field | Type | Notes |
|---|---|---|
| `tenant_id` | uuid FK → tenant.id PK part | |
| `user_id` | uuid FK → user.id PK part | |
| `role` | text NOT NULL CHECK in ('Reader','Analyst','Author','Admin','TenantOwner') | |
| `status` | text NOT NULL CHECK in ('active','invited','disabled') | |
| `created_at` | timestamptz NOT NULL | |

**Validation**:
- One `TenantOwner` per tenant minimum (enforced by partial unique
  index when `role='TenantOwner'` AND `status='active'`).
- A user may hold at most one active role per tenant.

---

## Datasource

A registered database connection. Credentials are stored externally (see
§Credential Reference).

| Field | Type | Notes |
|---|---|---|
| `id` | uuid v7 PK | |
| `tenant_id` | uuid FK → tenant.id NOT NULL | |
| `name` | text NOT NULL | human label |
| `engine` | text NOT NULL CHECK in ('postgres','snowflake','bigquery','sqlserver') | |
| `host` | text | nullable for engine-managed endpoints (e.g. BigQuery project ref) |
| `port` | int | |
| `database_name` | text | |
| `credential_ref` | text NOT NULL | opaque pointer to vault entry |
| `status` | text NOT NULL CHECK in ('active','disconnected','disabled') | |
| `schema_ingested_at` | timestamptz | |
| `created_at` / `updated_at` | timestamptz NOT NULL | |

**Validation**:
- Unique `(tenant_id, name)`.
- `credential_ref` must be a non-empty vault URI; the application
  rejects any value that is not a vault URI.
- `schema_ingested_at` is required before queries can be executed.

### Credential Reference (external)

Stored only in the tenant's secret store. The application DB holds
`credential_ref` (a vault URI) and never the raw secret.

| Field | Type | Notes |
|---|---|---|
| `vault_uri` | text | e.g. `vault://tenants/<tid>/datasources/<did>` |
| `secret_format` | text | `connection_string` or `{user,password,host,port,db}` |
| `cmk_key_id` | text | customer-managed key reference |
| `rotation_policy_days` | int DEFAULT 90 | |

---

## SchemaMetadata

Snapshot of a datasource's catalog, used for retrieval and grounding.

| Field | Type | Notes |
|---|---|---|
| `id` | uuid v7 PK | |
| `datasource_id` | uuid FK → datasource.id NOT NULL | |
| `ingested_at` | timestamptz NOT NULL | |
| `table_count` | int NOT NULL | |
| `column_count` | int NOT NULL | |
| `raw_manifest` | jsonb NOT NULL | tables, columns, types, FKs, comments |
| `content_hash` | text NOT NULL | SHA-256 of `raw_manifest` |

### SchemaTable (projection inside `raw_manifest`)

| Field | Type |
|---|---|
| `name` | text |
| `schema` | text |
| `comment` | text nullable |
| `columns` | SchemaColumn[] |
| `foreign_keys` | ForeignKey[] |

### SchemaColumn

| Field | Type |
|---|---|
| `name` | text |
| `data_type` | text |
| `nullable` | bool |
| `comment` | text nullable |
| `is_pii` | bool |
| `sample_values` | jsonb (≤ 5) |

### ForeignKey

| Field | Type |
|---|---|
| `columns` | text[] |
| `references_table` | text |
| `references_columns` | text[] |

### SchemaEmbedding (pgvector)

| Field | Type |
|---|---|
| `id` | uuid v7 PK |
| `datasource_id` | uuid FK NOT NULL |
| `kind` | text CHECK in ('table','column','comment') |
| `ref_name` | text (e.g. `public.orders.amount`) |
| `text` | text (rendered for embedding) |
| `embedding` | vector(1536) |
| `model` | text (e.g. `text-embedding-3-large`) |
| `created_at` | timestamptz |

HNSW index on `embedding` keyed by `datasource_id`.

---

## QueryRequest

A natural-language question submitted by a user.

| Field | Type | Notes |
|---|---|---|
| `id` | uuid v7 PK | |
| `tenant_id` | uuid FK NOT NULL | |
| `user_id` | uuid FK NOT NULL | |
| `datasource_id` | uuid FK NOT NULL | |
| `question` | text NOT NULL | redacted form stored; raw form never persisted |
| `redaction_map_id` | uuid FK → redaction_map.id NULL | |
| `conversation_id` | uuid | groups follow-up clarifications |
| `status` | text CHECK in ('pending','clarifying','generated','executed','failed') | |
| `created_at` | timestamptz NOT NULL | |

**State machine**:
```
pending → clarifying → generated → executed
                  ↘ failed
        ↘ generated
        ↘ failed
```
`clarifying` is reachable only from `pending` and returns to `generated`
on user response. `failed` is terminal.

### RedactionMap

Stores the reversible mapping for a `QueryRequest` so redacted tokens
can be substituted back into the final result. Encrypted at rest with the
tenant's CMK.

| Field | Type |
|---|---|
| `id` | uuid v7 PK |
| `tenant_id` | uuid FK NOT NULL |
| `encrypted_map` | bytea NOT NULL |
| `expires_at` | timestamptz NOT NULL |
| `created_at` | timestamptz NOT NULL |

`expires_at` ≤ `created_at + 24h`. A scheduled job purges expired maps.

---

## GeneratedQuery

The SQL produced by the agent for a `QueryRequest`.

| Field | Type | Notes |
|---|---|---|
| `id` | uuid v7 PK | |
| `query_request_id` | uuid FK NOT NULL | |
| `sql_text` | text NOT NULL | final SQL with policy wrapper |
| `explanation` | text NOT NULL | plain-English summary |
| `confidence` | numeric(4,3) NOT NULL CHECK between 0 and 1 | |
| `grounding_citations` | jsonb NOT NULL | array of `{table, column, row_id?}` |
| `validation_status` | text CHECK in ('passed','failed','skipped') | |
| `validation_reasons` | jsonb | per-rule pass/fail |
| `created_at` | timestamptz NOT NULL | |

---

## DisambiguationPrompt

Returned to the UI when confidence < threshold or `needs_clarification` fires.

| Field | Type | Notes |
|---|---|---|
| `id` | uuid v7 PK | |
| `query_request_id` | uuid FK NOT NULL | |
| `question` | text NOT NULL | |
| `options` | jsonb NOT NULL | `[{key, label, rationale}]` |
| `candidate_interpretations` | jsonb | `[{key, sql_preview, confidence}]` |
| `answered_option_key` | text NULL | |
| `created_at` / `answered_at` | timestamptz | |

---

## AccessPolicy

Row-level and column-level rules. Tenant-scoped.

| Field | Type | Notes |
|---|---|---|
| `id` | uuid v7 PK | |
| `tenant_id` | uuid FK NOT NULL | |
| `datasource_id` | uuid FK NOT NULL | |
| `subject_role` | text | role or user id; NULL = applies to all |
| `row_predicate` | text | SQL fragment injected as `WHERE` |
| `column_allowlist` | text[] | NULL = no column restriction |
| `column_denylist` | text[] | NULL = no column denials |
| `priority` | int NOT NULL | higher wins on conflict |
| `enabled` | bool NOT NULL DEFAULT true | |
| `created_at` / `updated_at` | timestamptz NOT NULL | |

**Validation**:
- A column may not appear in both `column_allowlist` and
  `column_denylist`.
- `row_predicate` is a whitelisted template (parameter substitution only;
  no free-form SQL injection at policy write time).
- The Query Execution Service resolves the active policy set as
  `{subject, action='execute', resource=datasource}` sorted by `priority
  DESC`, and merges them deterministically.

---

## SavedQuery

A user-published, versioned, parameterized query.

| Field | Type | Notes |
|---|---|---|
| `id` | uuid v7 PK | (immutable across revisions) |
| `tenant_id` | uuid FK NOT NULL | |
| `current_revision_id` | uuid FK → saved_query_revision.id NULL | |
| `name` | text NOT NULL | |
| `description` | text | |
| `datasource_id` | uuid FK NOT NULL | |
| `owner_user_id` | uuid FK NOT NULL | |
| `created_at` / `updated_at` | timestamptz NOT NULL | |

Unique `(tenant_id, name)`.

### SavedQueryRevision

| Field | Type | Notes |
|---|---|---|
| `id` | uuid v7 PK | |
| `saved_query_id` | uuid FK NOT NULL | |
| `revision_number` | int NOT NULL | monotonic per `saved_query_id` |
| `sql_text` | text NOT NULL | |
| `parameters` | jsonb | `[{name, type, default?, required}]` |
| `created_by` | uuid FK NOT NULL | |
| `created_at` | timestamptz NOT NULL | |
| `change_note` | text | |

Unique `(saved_query_id, revision_number)`. Revisions are immutable; the
only mutation is creating a new revision.

### SavedQueryTag (optional)

| Field | Type |
|---|---|
| `saved_query_id` | uuid FK |
| `tag` | text |
| PK | (saved_query_id, tag) |

---

## AuditLogEntry

Append-only. Every state-changing operation creates one entry.

| Field | Type | Notes |
|---|---|---|
| `id` | uuid v7 PK | |
| `tenant_id` | uuid NOT NULL | not FK-constrained; entries are never deleted |
| `actor_user_id` | uuid | null for system actions |
| `action` | text NOT NULL CHECK in (catalog) | e.g. `query.execute`, `query.validate`, `datasource.register`, `saved_query.publish` |
| `resource_type` | text | e.g. `datasource`, `saved_query` |
| `resource_id` | uuid | |
| `outcome` | text CHECK in ('success','denied','failed') | |
| `details` | jsonb | sql_hash, row_count, duration_ms, etc. — never raw SQL text or raw question text |
| `correlation_id` | uuid | |
| `created_at` | timestamptz NOT NULL | |

**Notes**:
- Append-only at the application layer; rows are never UPDATEd or
  DELETEd.
- Raw SQL and raw questions are not stored; only hashes and
  pre-redaction summaries.
- Indexed `(tenant_id, created_at DESC)`, `(actor_user_id, created_at
  DESC)`, and `(action, created_at DESC)`.

---

## Relationships (summary)

```
Tenant 1───* UserTenantMembership *───1 User
Tenant 1───* Datasource 1───1 SchemaMetadata 1───* SchemaEmbedding
Tenant 1───* Datasource 1───* AccessPolicy
Tenant 1───* QueryRequest 1───1 GeneratedQuery
QueryRequest 1───* DisambiguationPrompt
QueryRequest 1───* RedactionMap
Tenant 1───* SavedQuery 1───* SavedQueryRevision
Tenant 1───* AuditLogEntry
```

---

## Validation & Lifecycle Summary

- **Identity / uniqueness**:
  - `User.external_subject` UNIQUE (OIDC `sub`).
  - `(tenant_id, name)` UNIQUE on `datasource`, `saved_query`.
  - `(saved_query_id, revision_number)` UNIQUE.
  - Partial unique index: one active `TenantOwner` per tenant.
- **Lifecycle**:
  - `datasource.status` driven by health checks; transitions logged.
  - `query_request.status` follows the state machine above.
  - `saved_query` revisions are immutable.
  - `audit_log_entry` rows are immutable.
- **Tenant boundaries**:
  - Every row in every table (except the append-only `audit_log_entry`
    view) has `tenant_id` and is filtered at the data access layer.
  - Cross-tenant references are rejected by the application and by
    Postgres RLS defense-in-depth.
- **Audit log RLS (special case)**:
  - `audit_log_entry` carries `tenant_id` and **is** tenant-scoped, but
    RLS is asymmetric: the application uses a dedicated connection
    role (`app_audit_writer`) that **bypasses** RLS for `INSERT` so the
    audit-log writer service can record entries on behalf of any
    tenant; the standard read-only role (`app_reader`) is restricted
    by RLS to `tenant_id = current_setting('app.tenant_id')`.
  - `UPDATE` and `DELETE` on `audit_log_entry` are revoked from all
    application roles at the database level (no `GRANT`), making the
    table append-only by privilege, not just convention.
  - Background audit-purge jobs run under `app_audit_writer` and are
    themselves audited in a separate `audit_log_purge` table outside
    the tenant-RLS scope.
