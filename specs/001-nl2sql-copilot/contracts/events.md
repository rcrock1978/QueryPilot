# Event Contracts: QueryPilot Domain Events (v1)

**Feature**: 001-nl2sql-copilot
**Version**: 1.0.0
**Date**: 2026-07-03
**Audience**: Backend service implementers, integration testers

## Purpose

Defines the async events emitted on Azure Service Bus. All events are
emitted via the transactional outbox pattern — a row is inserted in
`outbox_events` in the same Postgres transaction as the business state
change, and a relay process publishes them to Service Bus. This
guarantees at-least-once delivery and prevents lost events on partial
failures.

## Conventions

- **Topic namespace**: `querypilot.v1`
- **Encoding**: CloudEvents 1.0 (`application/cloudevents+json`)
- **Schema**: CloudEvents `type` carries the event name; `dataschema`
  is a URL to the versioned JSON Schema for the `data` payload.
- **Auth**: SAS for the topic; receivers use managed identities with
  topic-level claims.
- **Ordering**: per-aggregate ordering is preserved by routing on
  `tenant_id` and `aggregate_id`.

## Common envelope

```json
{
  "specversion": "1.0",
  "id": "0190a3b4-...",            // uuid v7
  "source": "querypilot/api",
  "type": "querypilot.v1.query.executed",
  "subject": "query/0190a3b4-...",
  "time": "2026-07-03T18:42:11Z",
  "datacontenttype": "application/json",
  "dataschema": "https://schemas.querypilot.example/v1/query.executed.json",
  "tenantid": "0190a3b4-...",
  "correlationid": "0190a3b4-...",
  "data": { /* event-specific */ }
}
```

## Events

### `querypilot.v1.query.generated`

Emitted when the agent returns a `Generated` result.

```json
{
  "type": "querypilot.v1.query.generated",
  "data": {
    "query_request_id": "0190a3b4-...",
    "generated_query_id": "0190a3b4-...",
    "datasource_id": "0190a3b4-...",
    "user_id": "0190a3b4-...",
    "confidence": 0.91,
    "validation_status": "passed",
    "sql_hash": "sha256:...",
    "grounding_citation_count": 3
  }
}
```

Consumers: analytics, eval-trigger, audit mirror.

### `querypilot.v1.query.executed`

Emitted after a successful `execute_sql` tool call.

```json
{
  "type": "querypilot.v1.query.executed",
  "data": {
    "query_request_id": "0190a3b4-...",
    "execution_id": "0190a3b4-...",
    "datasource_id": "0190a3b4-...",
    "user_id": "0190a3b4-...",
    "row_count": 4,
    "duration_ms": 87,
    "policy_ids_applied": ["0190a3b4-..."]
  }
}
```

Consumers: audit mirror, cost-meter, dashboard.

### `querypilot.v1.query.failed`

```json
{
  "type": "querypilot.v1.query.failed",
  "data": {
    "query_request_id": "0190a3b4-...",
    "datasource_id": "0190a3b4-...",
    "user_id": "0190a3b4-...",
    "error_code": "policy_violation",
    "error_message": "..."
  }
}
```

### `querypilot.v1.datasource.registered`

```json
{
  "type": "querypilot.v1.datasource.registered",
  "data": {
    "datasource_id": "0190a3b4-...",
    "engine": "postgres",
    "actor_user_id": "0190a3b4-..."
  }
}
```

### `querypilot.v1.datasource.schema_ingested`

```json
{
  "type": "querypilot.v1.datasource.schema_ingested",
  "data": {
    "datasource_id": "0190a3b4-...",
    "table_count": 412,
    "column_count": 4821,
    "content_hash": "sha256:...",
    "ingested_at": "2026-07-03T18:42:11Z"
  }
}
```

### `querypilot.v1.datasource.schema_drift_detected`

```json
{
  "type": "querypilot.v1.datasource.schema_drift_detected",
  "data": {
    "datasource_id": "0190a3b4-...",
    "previous_hash": "sha256:...",
    "current_hash": "sha256:...",
    "added_tables": ["public.new_events"],
    "removed_tables": ["public.legacy_orders"],
    "modified_columns": [
      { "table": "public.sales", "column": "amount", "change": "type:numeric->text" }
    ]
  }
}
```

Consumers: saved-query re-validator, dashboard alert.

### `querypilot.v1.saved_query.published`

```json
{
  "type": "querypilot.v1.saved_query.published",
  "data": {
    "saved_query_id": "0190a3b4-...",
    "name": "Monthly Sales by Region",
    "datasource_id": "0190a3b4-...",
    "revision_id": "0190a3b4-...",
    "revision_number": 1,
    "owner_user_id": "0190a3b4-...",
    "parameter_count": 1
  }
}
```

### `querypilot.v1.saved_query.revision_added`

Same shape as `saved_query.published` plus `"revision_number": N`.

### `querypilot.v1.policy.changed`

Emitted on create/update/delete of any `AccessPolicy`.

```json
{
  "type": "querypilot.v1.policy.changed",
  "data": {
    "policy_id": "0190a3b4-...",
    "datasource_id": "0190a3b4-...",
    "change": "created",        // "created" | "updated" | "deleted"
    "actor_user_id": "0190a3b4-...",
    "policy_snapshot": { /* AccessPolicy fields */ }
  }
}
```

## Ordering

| Event | Ordering key |
|---|---|
| `query.*` | `(tenant_id, query_request_id)` |
| `datasource.*` | `(tenant_id, datasource_id)` |
| `saved_query.*` | `(tenant_id, saved_query_id)` |
| `policy.*` | `(tenant_id, datasource_id)` |

Receivers MUST handle duplicates (idempotent processing keyed by
`CloudEvents.id`).

## Schema registry

JSON Schemas for `data` are published to
`https://schemas.querypilot.example/v1/<event>.json`. The schemas are
generated from the protobuf definitions in `contracts/agent.md` and
`contracts/api.md` and are validated in CI.
