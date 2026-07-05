<!--
  Sync Impact Report — v0.0.0 → v1.0.0

  Version change: 0.0.0 (template) → 1.0.0 (initial fill)
  Modified principles:
    - [PRINCIPLE_1_NAME] → I. Spec-Driven Development
    - [PRINCIPLE_2_NAME] → II. Clean Architecture & DDD
    - [PRINCIPLE_3_NAME] → III. AI Amplifies Engineering
    - [PRINCIPLE_4_NAME] → IV. Test-First & Eval-Gated
    - [PRINCIPLE_5_NAME] → V. Security & Governance by Design
  Added sections:
    - Added 6th principle: VI. Observability & Reliability
    - Added "Technology & Infrastructure Standards"
    - Added "Development Workflow & Quality Gates"
  Removed sections: none
  Templates requiring updates:
    - .specify/templates/plan-template.md — ✅ compatible as-is
    - .specify/templates/spec-template.md — ✅ compatible as-is
    - .specify/templates/tasks-template.md — ✅ compatible as-is
  Follow-up TODOs: none
-->

# QueryPilot Constitution

## Core Principles

### I. Spec-Driven Development (NON-NEGOTIABLE)

The spec is the executable source of truth. Every feature MUST start with a
specification (`spec.md`) that defines intent, scope, personas, business rules,
and acceptance criteria. Tests, code, and docs are generated from and validated
against the spec.

- Every requirement MUST have a traceability ID (`REQ-<PID>-<n>`) referenced
  by tasks, tests, and code.
- No implementation code SHALL be written before its corresponding spec and
  acceptance criteria exist.
- The spec MUST be kept in sync as the system evolves; drift between spec and
  implementation is a defect.

### II. Clean Architecture & DDD

Dependencies point inward: Domain → Application → Infrastructure → Presentation.
Bounded contexts map to service/module boundaries.

- Bounded contexts MUST have explicit context maps documenting upstream /
  downstream relationships.
- Anti-corruption layers MUST protect domains from external model drift.
- Ubiquitous language MUST be consistent across spec, code, tests, and docs.
- Architecture-enforcement tests (ArchUnitNET or equivalent) MUST validate
  dependency rules in CI.

### III. AI Amplifies Engineering

AI is a tool that amplifies software engineering — it does not replace it.
Better context beats bigger models.

- Every AI-generated output MUST include grounding and citations before it is
  surfaced to the user.
- AI evaluation thresholds (relevance, faithfulness, task success) MUST gate
  every AI change in CI.
- Guardrails (prompt-injection defense, PII redaction, output moderation) are
  NON-NEGOTIABLE and MUST pass before any AI response is delivered.
- Model providers MUST be behind an adapter/ACL so routing, failover, and
  cost controls are implementation-agnostic.

### IV. Test-First & Eval-Gated

Acceptance criteria are executable specs.

- Tests MUST be written and shown to fail before implementation code is written
  (Red-Green-Refactor).
- AI eval suites MUST be run in CI; no AI change ships without passing
  established thresholds.
- Contract tests MUST validate every public API and event schema.
- Tenant-isolation tests MUST pass on every change.

### V. Security & Governance by Design

Security is designed in from day one, not bolted on after delivery.

- Multi-tenant isolation MUST be enforced at the database row level, with a
  tenant key on every table.
- All state-changing operations MUST be logged to an append-only audit log.
- AuthN/AuthZ MUST use OIDC/OAuth2 with RBAC/ABAC; every API call is
  authenticated and authorized.
- Prompt-injection, jailbreak, and output-safety defenses MUST be applied to
  every LLM interaction.
- Secrets MUST never appear in code, images, or logs; vault-backed access only.

### VI. Observability & Reliability

Every service MUST emit structured logs, metrics, and traces.

- Structured logging with correlation IDs MUST be present in every service
  (Serilog in .NET; daily rotating JSON files at `logs/yyyy-MM-dd.json`).
- Performance budgets: API reads p95 < 200ms, writes p95 < 400ms, AI first
  token < 1.5s, grounded answer < 6s.
- Resilience patterns (retries with jitter, circuit breakers, timeouts,
  bulkheads) MUST wrap all external and AI dependencies.
- Distributed tracing MUST cross gateway → services → data → AI service →
  model/tool calls.

## Technology & Infrastructure Standards

- **Primary stack**: .NET 10 (C# 14) + Python 3.12 (AI services)
- **Storage**: PostgreSQL + pgvector + warehouse connectors via EF Core
- **Caching**: Redis
- **Messaging**: Azure Service Bus / RabbitMQ (MassTransit) + transactional
  outbox
- **Containers**: Docker, multi-stage distroless images, non-root user
- **Orchestration**: Kubernetes (AKS), Helm/Kustomize, HPA, KEDA
- **Infrastructure as Code**: Terraform or Bicep
- **CI/CD**: GitHub Actions with SAST/SCA/secret-scan, signed images (cosign),
  SBOM, progressive rollout
- **Cloud**: Azure-first; design portability to AWS/GCP documented

## Development Workflow & Quality Gates

1. **Define intent** — capture business problem and outcomes in the spec.
2. **Remove ambiguity** — encode business rules and NFRs as testable statements.
3. **Plan with constraints** — architecture, DDD boundaries, NFRs, and contracts
   are documented before implementation.
4. **Implement with agents under oversight** — generate code and tests against
   the task list; human reviews gates.
5. **Validate against the spec** — acceptance tests + AI evals gate every change
   in CI.

**Quality gates (MUST pass before merge)**:
- All acceptance criteria pass
- Security checks (SAST/SCA/secret-scan) pass
- Tenant-isolation tests pass
- Performance budgets met under load test
- AI eval thresholds met
- Observability dashboards and alerts live

## Governance

The constitution supersedes all other practices. Amendments require documented
rationale, approval, and a migration plan.

- **Versioning**:
  - MAJOR: backward-incompatible governance or principle removal/redefinition
  - MINOR: new principle or materially expanded guidance
  - PATCH: clarifications, wording, typo fixes
- **Compliance**: All code reviews MUST verify constitution compliance.
  Complexity MUST be justified against the principles above.
- **Runtime guidance**: See `AGENTS.md` for day-to-day development guidance.

**Version**: 1.0.0 | **Ratified**: 2026-06-24 | **Last Amended**: 2026-07-01
