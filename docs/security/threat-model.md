# Threat Model: QueryPilot

**Status**: Living document
**Scope**: NL-to-SQL Copilot (001-nl2sql-copilot)
**Audience**: Security reviewers, SREs, on-call engineers

## Trust boundaries

1. **User → API gateway** (HTTPS, OIDC bearer)
2. **API gateway → AI service** (gRPC, mTLS, internal network)
3. **QES → Datasource** (per-tenant short-lived connection)
4. **AI service → LLM provider** (HTTPS, vendor network)
5. **Audit log writer → Postgres** (privileged role, append-only)

## Assets

- Generated SQL and query results (per-tenant)
- Schema metadata
- Audit log (immutable)
- Datasource credentials (in vault)
- LLM prompt / response payloads (in flight)

## Threats (STRIDE)

### Spoofing

| Threat | Mitigation |
|---|---|
| Token replay | OIDC short-lived tokens + audience check |
| Cross-tenant access via forged claims | Tenant id from token, validated against RLS |
| Impersonation of agent by attacker | mTLS + workload identity between gateway and agent |

### Tampering

| Threat | Mitigation |
|---|---|
| SQL injection in user question | PII redaction; SQL safety linter rejects non-SELECT |
| Policy predicate injection | `PolicyQueryBuilder` validates identifiers |
| Audit log tampering | Append-only role, RLS write role, no UPDATE/DELETE grants |
| Outbox event tampering | Events signed by Service Bus topic SAS; payload schema validated |

### Repudiation

| Threat | Mitigation |
|---|---|
| Denied actions not logged | `query.validate` writes `denied` outcome |
| PII in logs | Structured logger + PII redaction; raw question never in details |

### Information disclosure

| Threat | Mitigation |
|---|---|
| PII leak to LLM | PII redaction before prompt; tokens re-bound on render |
| Cross-tenant schema fetch | RLS + tenant filter on every query |
| Credentials leak in logs | Vault client never logs secret values; structured logger redacts |
| Result explanation leaks row data | Output classifier + citations scoped to caller |
| LLM prompt leak | System prompt never includes user row data; only column metadata |

### Denial of service

| Threat | Mitigation |
|---|---|
| Agent flood | Rate limiter (10 rpm LLM-backed paths) |
| Datasource abuse | Per-tenant QES circuit breaker, per-tenant timeout |
| LLM cost spike | Idempotency cache + circuit breaker |

### Elevation of privilege

| Threat | Mitigation |
|---|---|
| RBAC bypass | OIDC role claim → RBAC policy; ABAC predicates enforced at QES |
| Tool allowlist bypass | Per-role `ToolAllowlist` enforced at runtime regardless of model output |
| Cross-tenant write | DbContext guards + RLS |
| Datasource escape (SQL with side effects) | SqlSafetyLinter + QES READ ONLY enforcement |

## Residual risks

- The LLM can still produce a query that touches unexpected columns. Mitigated by column-level policies + the safety linter. Future work: column-level redaction by default for `Reader`/`Analyst`.
- The PII redactor is heuristic + Presidio. Future work: tenant-supplied PII dictionaries.

## Review cadence

Quarterly. The threat model is updated after every incident or after
any change to the trust boundaries (e.g., adding a new datasource
engine).
