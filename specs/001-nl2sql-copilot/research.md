# Research: NL-to-SQL Copilot

**Feature**: 001-nl2sql-copilot
**Date**: 2026-07-03
**Status**: Complete

## Purpose

Resolve remaining technical unknowns for the implementation plan by capturing
concrete, best-practice decisions for the architecture, data layer, AI/agent
plumbing, governance, and operations of the NL-to-SQL Copilot. All decisions
are anchored to the QueryPilot Constitution (v1.0.0).

---

## 1. Runtime & Language Split

**Decision**: Polyglot microservices — .NET 10 (C# 14) for the API/UI/gateway
tier and Python 3.12 for the AI/NL-to-SQL service.

**Rationale**:
- Constitution I/II/IV explicitly call out .NET 10 + Python 3.12 as the
  primary stack. The .NET tier handles request routing, query execution,
  RBAC, audit, persistence, and signalR/UI; the Python tier hosts the
  LangChain/LangGraph agents, retrieval, and chart-selection logic where the
  AI ecosystem is densest.
- Aligns with the "AI Amplifies Engineering" principle (III): model adapters
  live in a polyglot-friendly ACL so the .NET tier never imports vendor SDKs
  directly.

**Alternatives considered**:
- All .NET (e.g., Semantic Kernel + SK Agents): possible, but the NL-to-SQL
  evaluation harnesses (BIRD-SQL, Spider 2.0, ML-Bench) and tooling (LangSmith,
  vLLM, Ollama bridges) are Python-first. Rejected to avoid rewriting the AI
  eval ecosystem in C#.
- All Python (FastAPI + React/Next.js): viable, but loses the .NET
  enterprise-grade observability, EF Core, MassTransit, and ArchUnitNET
  governance tooling the Constitution prescribes.

---

## 2. NL-to-SQL Pipeline (RAG + Agent)

**Decision**: Hybrid retrieval + agentic generation.
- Schema retrieval: BM25 over table/column comments + dense embeddings via
  pgvector; results are re-ranked and deduped before being injected as
  context.
- Generation: LangGraph ReAct agent with the following tools:
  `list_schemas`, `get_table_ddl`, `sample_rows`, `validate_sql`, `dry_run`,
  `execute_sql` (last tool gated by an RBAC check).
- The agent emits a structured `GeneratedQuery` with the SQL, explanation,
  confidence, and citations.

**Rationale**:
- The Constitution requires grounding + citations (III) and grounding
  citations are a first-class field in `GeneratedQuery` (spec FR-012).
- Tool-based execution lets us inject the same governance hooks
  (validation, dry-run, audit) that the rest of the system needs, and lets
  us test the agent with a mock tool harness.

**Alternatives considered**:
- Single-shot prompting without retrieval: rejected — fails on >100-table
  schemas (Spec Edge Case 1) and is below the SC-002 85% accuracy target.
- Pure agent with no schema retrieval: rejected — the model hallucinates
  tables/columns on Postgres/Snowflake/BigQuery dialects and cannot satisfy
  the spec's `GeneratedQuery.groundingCitations` field.

---

## 3. Disambiguation UX

**Decision**: When the agent's confidence drops below a calibrated threshold
(default 0.7) **or** the LLM emits an explicit `needs_clarification` action,
the API returns HTTP 200 with a `DisambiguationPrompt` payload containing
`question`, `options[]`, and `candidate_interpretations[]`. The UI renders a
single-select card; on submit, the system re-enters the agent with the
selected interpretation appended to the conversation state.

**Rationale**:
- Honors the clarification answer (interactive disambiguation) recorded in
  the 2026-07-03 session.
- Keeps the agent loop idempotent — clarifications are conversation
  continuations, not new sessions, so audit + cost tracking remain intact.

**Alternatives considered**:
- Best-guess with low-confidence badge: rejected by user clarification.
- Hard reject and force a new question: rejected — wastes a turn and
  reduces completion rate on ambiguous-but-recoverable questions.

---

## 4. Datasource Connectivity & Query Execution

**Decision**:
- Each `Datasource` is associated with a tenant-scoped credential reference.
  Connection strings are stored encrypted under a customer-managed key
  (CMK) in the tenant's secret store; the application never persists raw
  credentials in the SQL store.
- Query execution is **direct** — the Query Execution Service (QES) opens a
  short-lived connection per request using the retrieved secret, applies the
  tenant's `AccessPolicy` as a SQL wrapper (row/column predicates injected
  via a policy-aware query builder), executes with a per-tenant timeout,
  and returns a typed result set.
- QES is the only component that can open a connection to a registered
  datasource. All other components must call QES.

**Rationale**:
- Honors the 2026-07-03 clarification: direct execution by the service.
- Honors FR-017 (vault-backed credentials) and FR-005/FR-015
  (tenant-isolated, row/column-level policy enforcement).
- Eliminates a class of SSRF/lateral-movement risks by funneling every
  query through one hardened gateway.

**Alternatives considered**:
- Generate-only (user executes manually): rejected by user clarification.
- Per-user federated identity only (no service account): rejected — would
  force every user to maintain Snowflake/Postgres credentials in the UI
  and would break SC-004 ("discover and execute in <30s").
- Long-lived pooled connections: rejected — secrets rotation requires
  pool invalidation, and the policy wrapper makes per-tenant connection
  sharding impractical.

---

## 5. Persistence & Search

**Decision**:
- **PostgreSQL 16** as the system of record (tenants, users, datasources,
  saved queries, audit log, access policies).
- **pgvector** extension on the same Postgres cluster for schema
  embeddings, NL question embeddings, and result-summary embeddings.
- **Redis** for session/agent-state, rate-limit counters, and the
  short-lived disambiguation cache.
- **Azure Service Bus** (with MassTransit on .NET) for async work
  (schema ingestion, drift detection, eval-trigger events).
- **Transactional outbox** pattern for any side-effect that crosses
  Postgres → Service Bus to guarantee at-least-once delivery.

**Rationale**:
- Constitution II mandates pgvector; embedding without leaving Postgres
  removes an entire class of sync/ACL problems and is consistent with the
  "model providers behind an adapter" principle (III).

**Alternatives considered**:
- Pinecone/Qdrant for vectors: rejected — adds a second ACL surface, two
  failure modes, and an additional secret; the volume of NL2SQL embeddings
  fits in pgvector at the targeted scale (see §8).
- Kafka instead of Service Bus: viable, but MassTransit + Service Bus is
  the prescribed default and is sufficient at MVP scale.

---

## 6. Authentication, Authorization, Tenancy

**Decision**:
- **OIDC/OAuth2** at the gateway via Microsoft Entra ID (workforce) for
  human users; **OIDC client-credentials** for the Python AI service to
  call the .NET tier.
- **RBAC** roles: `Reader`, `Analyst`, `Author`, `Admin`, `TenantOwner`.
- **ABAC** predicates: row/column policy enforcement lives at the
  Query Execution Service and is keyed by `{tenantId, subject, action,
  resource}` — every query wrapper is generated from this tuple.
- **Tenant isolation**: every table has a `tenant_id` NOT NULL column,
  every query is wrapped with `tenant_id = current_setting('app.tenant_id')`,
  and ArchUnitNET tests enforce that no repository bypasses the
  `ITenantScopedDbContext` interface.

**Rationale**:
- Constitution V requires OIDC/OAuth2 with RBAC/ABAC, row-level tenant
  keys, and tenant-isolation tests in CI (IV).

**Alternatives considered**:
- API keys: rejected — Constitution V requires OIDC/OAuth2.
- Row-level security via Postgres RLS only: partially adopted; RLS is
  enabled as defense-in-depth, but the application still injects the
  `tenant_id` predicate so policy decisions are reviewable in code.

---

## 7. Observability & Reliability

**Decision**:
- **Structured logging** via Serilog (.NET) and structlog (Python) with
  correlation IDs propagated across the gateway → services → AI agent.
- **OpenTelemetry** traces emitted to Azure Monitor / Application
  Insights; metrics on `/v1/queries` latency (p95 < 6s grounded answer per
  Constitution VI), disambiguation rate, agent tool-call counts, audit
  log lag.
- **Resilience**: Polly + tenacity policies (retries with jitter,
  circuit breaker, bulkhead, timeout) on every outbound call to AI
  services, datasources, and the vault.
- **Health probes** for every service (liveness, readiness, startup).
- **Daily log rotation** to `logs/yyyy-MM-dd.json` per Constitution VI.

**Rationale**: Directly implements Constitution VI. Honors FR-006 (audit
log) and SC-005/SC-006 by making failure modes observable.

---

## 8. Scale & Performance Budgets

**Decision**:
- **API reads p95 < 200ms, writes p95 < 400ms, AI first token < 1.5s,
  grounded answer < 6s** (Constitution VI).
- **Concurrent users per tenant**: 5 minimum without degradation
  (SC-006); headroom to 25 via HPA on AKS.
- **Schema size budget**: 1,000 tables / 50,000 columns per datasource.
  Retrieval is scoped to ≤ 25 candidate tables per question; if the
  question is too vague, the agent falls back to schema exploration
  (Spec Edge Case 1).
- **Saved queries**: target 10k/tenant; versioned + parameterized per
  the 2026-07-03 clarification; pgvector index size remains under
  500MB at the scale target.

**Rationale**: Aligns with SC-001/SC-002/SC-006 and Constitution VI.
Prevents a 10k-table schema from making retrieval unusable by enforcing
candidate-table limits at the agent level.

**Alternatives considered**:
- Unbounded schema retrieval: rejected — would violate p95 < 6s on large
  schemas.

---

## 9. Deployment & CI/CD

**Decision**:
- **AKS** (Azure Kubernetes Service) as the orchestration target; Helm
  charts per service.
- **Terraform** (preferred) for subscription- and tenant-scope
  infrastructure (Postgres Flexible Server, Service Bus, AKS, Key Vault,
  App Insights, Container Registry).
- **GitHub Actions** for CI with: SAST (CodeQL), SCA (Dependabot + Trivy),
  secret-scan (gitleaks), unit + contract + ArchUnitNET + tenant-isolation
  tests, image build (multi-stage distroless, non-root), cosign image
  signing, SBOM (syft), progressive rollout (canary → blue/green via
  Argo Rollouts).
- **.NET Aspire** for local dev so the polyglot stack boots with one
  command; **docker-compose** fallback when Aspire is unavailable.

**Rationale**: Directly implements Constitution "Technology & Infrastructure
Standards".

**Alternatives considered**:
- Bicep: viable, but the team already has Terraform modules; mixed-IaC is
  explicitly discouraged in the Constitution.
- App Service + Functions: rejected — the Python AI service and QES need
  long-lived connections and shared in-process state for the agent loop,
  which Container Apps/ACA and AKS provide more cleanly.

---

## 10. AI Guardrails

**Decision**:
- **PII redaction** via a Presidio-backed pipeline before any prompt hits
  the LLM (FR-016). Redaction is reversible: the redacted tokens are
  mapped back to original values only in the final result-rendering path,
  never in logs.
- **Prompt-injection defense**: an input classifier (small, fine-tuned
  classifier) runs on every user message; injected instructions are
  stripped and the request is logged with `injection_detected=true`.
- **Output moderation**: an output classifier runs on every assistant
  turn; unsafe outputs are blocked and replaced with a safe fallback.
- **Tool-call allowlist** enforced by the agent runtime — the model can
  only call the tools registered for its current role.
- **AI evaluation** in CI: BIRD-SQL + Spider 2.0 subsets + a tenant-curated
  golden set; gates on `exact_match ≥ 0.50`, `execution_accuracy ≥ 0.70`,
  `citation_recall ≥ 0.95`, and `injection_block_rate = 1.00` (Constitution
  III/IV).

**Rationale**: Implements Constitution III ("guardrails are NON-NEGOTIABLE")
and IV ("AI eval suites gate every change").

**Alternatives considered**:
- No input classifier (rely on system prompt only): rejected — fails the
  injection_block_rate=1.00 gate.

---

## 11. Frontend

**Decision**:
- **React 18 + TypeScript + Vite** SPA for the analyst console.
- **TanStack Query** for server state; **Zustand** for ephemeral UI state.
- **shadcn/ui + Radix** for accessible primitives; **Tailwind CSS** for
  styling.
- **react-aria** patterns for the disambiguation card and saved-query
  parameter binder (keyboard-navigable, screen-reader-friendly).
- Charting: **Visx + d3** for the auto-selected chart types (bar/line/
  scatter/area) — Visx's composability matches the "select chart type per
  result shape" requirement without locking us to a monolithic charting
  library.

**Rationale**: React + Vite + shadcn is the supported stack in the team's
existing skills. Visx gives the agent enough primitives to render the
auto-selected chart from FR-014 without sacrificing a11y.

**Alternatives considered**:
- Next.js: rejected for MVP — adds SSR/edge complexity that the data
  console does not need; can be added later if SEO/public marketing pages
  are required.
- Recharts/Chart.js: rejected — auto-select logic is cleaner with Visx
  primitives.

---

## 12. Open / Deferred Decisions

- **On-prem deployment** is out of scope (spec Assumptions). Revisit
  only if a regulated customer requires it.
- **Non-English NL input** is out of scope (spec Assumptions). Localization
  is deferred to v2.
- **No-code datasource connectors** (UI-driven schema import) are
  deferred — v1 uses a JSON/YAML connection descriptor ingested by an
  API.

---

## Summary of Locked Decisions

| Area | Decision |
|---|---|
| Runtime | .NET 10 (C# 14) + Python 3.12 |
| NL2SQL | LangGraph ReAct + pgvector retrieval + tool gating |
| Disambiguation | Interactive option list, confidence-threshold driven |
| Execution | Direct via Query Execution Service with policy wrapper |
| Persistence | PostgreSQL 16 + pgvector + Redis + Service Bus + outbox |
| AuthN/Z | OIDC/OAuth2 (Entra ID) + RBAC + ABAC + Postgres RLS |
| Observability | Serilog/structlog + OTel → App Insights |
| Scale | 1k tables / 50k columns / 5 concurrent users/tenant min |
| Deploy | AKS + Helm + Terraform + GitHub Actions (SAST/SCA/SBOM/cosign) |
| Guardrails | Presidio PII redaction + injection/output classifiers + tool allowlist |
| Frontend | React 18 + TS + Vite + shadcn/ui + Visx |

All NEEDS CLARIFICATION items from the spec have been resolved; no
unresolved blockers remain before task generation.
