# Agent Contract: NL-to-SQL Agent Loop (v1)

**Feature**: 001-nl2sql-copilot
**Version**: 1.0.0
**Date**: 2026-07-03
**Audience**: AI Service (Python) implementer, .NET API gateway implementer

## Purpose

Defines the **in-process** contract between the .NET API gateway and the
Python AI service that hosts the LangGraph ReAct agent. This contract
governs how a `QueryRequest` becomes a `GeneratedQuery` (and optionally a
`DisambiguationPrompt`).

The contract is **internal** to QueryPilot and is not part of the
public API. It is published here so the AI service and the .NET gateway
teams can implement against a single, versioned spec.

## Transport

- **Protocol**: gRPC over mTLS (preferred) or HTTP/2 + protobuf (fallback)
- **Serialization**: protobuf 3
- **Auth**: OIDC client-credentials; the AI service presents a token
  signed by Entra ID with audience `api://querypilot-ai`.
- **Timeouts**:
  - `Generate`: 8s end-to-end (p95). 12s absolute deadline.
  - `Clarify`: 4s.
  - `Validate`: 2s.
  - `Execute`: 30s (the gateway then forwards to the Query Execution
    Service, which is responsible for datasource timeouts).
- **Retries**: the gateway retries on `UNAVAILABLE` and `DEADLINE_EXCEEDED`
  with exponential backoff + jitter (max 3 attempts).
- **Idempotency**: `Generate` requests must carry an `Idempotency-Key`
  (uuid v4) and the agent must dedupe within a 10-minute window.

## Tools exposed by the gateway (called by the agent)

| Tool name | Purpose | Auth check |
|---|---|---|
| `list_schemas` | list datasources in tenant | tenant + Reader |
| `get_table_ddl` | fetch DDL for a table | tenant + Reader |
| `sample_rows` | bounded sample of a table | tenant + Reader, max 100 rows |
| `validate_sql` | run policy + cost check | tenant + Analyst |
| `dry_run` | `EXPLAIN` only | tenant + Analyst |
| `execute_sql` | direct execution via QES | tenant + Analyst + policy |

The agent runtime **enforces a tool allowlist per role**. A user with
`Reader` cannot invoke `execute_sql`; the runtime denies the call
regardless of what the model emits.

## Wire-level messages

The full protobuf lives at
`src/AI/QueryPilot.Agent/proto/agent.proto` and is generated from this
contract. The normative types are:

```protobuf
service Agent {
  rpc Generate (GenerateRequest) returns (GenerateResponse);
  rpc Clarify  (ClarifyRequest)  returns (GenerateResponse);
  rpc Validate (ValidateRequest) returns (ValidateResponse);
  rpc Explain  (ExplainRequest)  returns (ExplainResponse);
}

message GenerateRequest {
  string tenant_id = 1;
  string user_id = 2;
  string datasource_id = 3;
  string question = 4;            // already PII-redacted by the gateway
  string conversation_id = 5;
  string idempotency_key = 6;
  string correlation_id = 7;
  repeated ClarificationAnswer prior_clarifications = 8;
}

message ClarificationAnswer {
  string disambiguation_id = 1;
  string selected_option_key = 2;
}

message GenerateResponse {
  oneof result {
    Generated generated = 1;
    Clarifying clarifying = 2;
    Failed failed = 3;
  }
}

message Generated {
  string sql_text = 1;
  string explanation = 2;
  double confidence = 3;          // [0,1]
  repeated Citation citations = 4;
  string validation_status = 5;  // "passed" | "skipped" (skipped if validate not run)
  repeated string validation_reasons = 6;
}

message Clarifying {
  string question = 1;
  repeated Option options = 2;
  repeated Interpretation candidate_interpretations = 3;
}

message Failed {
  string code = 1;                // stable error code (see Error codes)
  string message = 2;
}

message Citation {
  string table = 1;
  string column = 2;
  string row_id = 3;              // optional, when grounded to a sample row
}

message Option {
  string key = 1;
  string label = 2;
  string rationale = 3;
}

message Interpretation {
  string key = 1;
  string sql_preview = 2;
  double confidence = 3;
}

message ValidateRequest {
  string tenant_id = 1;
  string datasource_id = 2;
  string sql_text = 3;
}

message ValidateResponse {
  string status = 1;              // "passed" | "failed"
  repeated string reasons = 2;
  int32 estimated_row_count = 3;
  double estimated_cost_usd = 4;
  string dry_run_explain_plan = 5;
}

message ExplainRequest {
  string tenant_id = 1;
  repeated string columns = 2;
  repeated google.protobuf.Struct rows = 3;   // result rows (typed)
  string chart_hint_json = 4;
}

message ExplainResponse {
  string summary = 1;
  repeated Citation citations = 2;
  string chart_hint_json = 3;     // { "type": "bar", "x": "...", "y": "..." }
}
```

## Disambiguation flow

1. Gateway receives `POST /v1/queries`.
2. Gateway redacts PII (Presidio), then calls `Agent.Generate`.
3. Agent may return:
   - `Generated` → gateway persists and returns 200.
   - `Clarifying` → gateway persists a `DisambiguationPrompt`, returns
     200 to the client.
   - `Failed` → gateway persists `failed` and returns 200 with error
     (the request itself succeeded; the AI could not satisfy it).
4. Client calls `POST /v1/queries/{id}/clarify` with a chosen key.
5. Gateway calls `Agent.Clarify` with the prior `ClarificationAnswer`
   appended. The conversation_id is preserved.

## Validation flow

`POST /v1/queries/{id}/validate` invokes `Agent.Validate` directly. The
agent calls `validate_sql` + `dry_run` tools and returns the result.
The gateway persists it on the `GeneratedQuery` row.

## Explanation flow

After `POST /v1/queries/{id}/execute`, the gateway calls `Agent.Explain`
with the typed result set. The agent returns a summary, citations, and
chart hint. The gateway attaches the explanation to the
`execution_result` and returns it to the client.

## Error codes

Stable codes returned in `Failed.code` and in `ValidateResponse.reasons`
(when status=failed):

| Code | Meaning | Retryable |
|---|---|---|
| `schema_not_ingested` | datasource has no schema yet | no |
| `schema_drift_detected` | saved query references missing columns | no |
| `low_confidence_after_clarify` | even after disambiguation, confidence below threshold | no |
| `policy_violation` | generated SQL would violate an access policy | no |
| `unsafe_sql` | DDL/DML detected; only SELECT allowed in v1 | no |
| `llm_timeout` | upstream model did not respond in time | yes |
| `llm_unavailable` | model provider error | yes |
| `context_overflow` | retrieved schema context exceeded model window | no |
| `unsupported_engine` | engine not in the v1 set | no |
| `internal_error` | unclassified; safe to retry once with idempotency key | yes |

## Observability

- Every request emits one OTel span: `agent.generate`,
  `agent.clarify`, `agent.validate`, `agent.explain`.
- Span attributes include: `tenant.id`, `user.id`, `datasource.id`,
  `agent.tool_calls` (counter), `agent.confidence` (final), and
  `correlation.id`.
- The agent runtime emits metrics:
  `agent_requests_total{status,model}`,
  `agent_latency_seconds{op,model}` (histogram),
  `agent_tool_calls_total{tool,outcome}`,
  `agent_clarifications_total{outcome}`.
- Structured logs include the full tool-call trace (tool name, args
  summary, latency, outcome) but never raw SQL or raw question text
  beyond the redacted form.

## Guardrails (Constitution III)

The agent runtime MUST apply the following before and after every model
call:

- **Pre-prompt**:
  - Re-run PII redaction if any tool argument contains user text.
  - Run the prompt-injection classifier on the user message; if
    `injection_detected=true`, strip the offending fragment, log it,
    and continue. After 2 detections in a single conversation, abort
    and return `Failed{code: "injection_detected"}`.
- **Post-prompt**:
  - Run the output-safety classifier on the model's text. Block
    unsafe outputs.
  - Tool calls are restricted to the per-role allowlist above.
  - The `validate_sql` tool is mandatory before any `execute_sql` tool
    call in the same loop.

## Versioning

- The wire contract is versioned by the protobuf package
  `querypilot.agent.v1`.
- Breaking changes ship under `querypilot.agent.v2`. Both versions
  are served for 90 days.
