# Feature Specification: NL-to-SQL Copilot

**Feature Branch**: `001-nl2sql-copilot`

**Created**: 2026-07-01

**Status**: Draft

**Input**: PRD at `/Users/rcrock1978/Documents/PROJECTS/Portfolio_023/22-querypilot.md`

## Clarifications

### Session 2026-07-03

- Q: How should the system handle query execution against the registered datasource? → A: Direct execution by service — the system runs SQL on the user's behalf through a governed execution path and returns results.
- Q: How should datasource credentials and secrets be stored? → A: Vault-backed (KeyVault/KMS) — credentials are encrypted with a KEK in a managed external secret store and retrieved at query time; never stored in the application database.
- Q: How should the system behave when the generated SQL has low confidence or an ambiguous intent? → A: Interactive disambiguation — the system returns a clarifying question with up to N candidate interpretations; the user picks one and the query is regenerated.
- Q: What is the scope of the multi-tenant isolation model for datasources and queries? → A: Tenant-isolated — each tenant has its own datasources, policies, saved queries, and audit log; users cannot see across tenants.
- Q: Should saved queries support versioning and/or parameterization? → A: Versioned + parameterized — saved queries are versioned (immutable revisions) and can declare typed parameters bound at run time.

## User Scenarios & Testing

### User Story 1 - Schema-Aware Query Generation (Priority: P1)

A data analyst connects their database, asks a question in plain English, and
receives a correct, governed SQL query they can review and execute.

**Why this priority**: Core value proposition — without this, the product does
nothing. All downstream features depend on the NL-to-SQL pipeline.

**Independent Test**: Analyst registers a datasource, asks "show me total sales
by region for last quarter", receives a valid SQL query that runs against their
schema and returns correct results.

**Acceptance Scenarios**:

1. **Given** a registered datasource with known schema, **When** the user asks
   a natural-language question referencing its tables and columns, **Then** the
   system returns a valid SQL query that references the correct schema elements.
2. **Given** a natural-language question that is ambiguous, **When** the system
   processes it, **Then** it returns a clarifying question with up to N
   candidate interpretations; the user picks one and the system regenerates
   the SQL against the selected interpretation.
3. **Given** a generated SQL query, **When** the user views it, **Then** they
   see the query text, a plain-English explanation, and any grounding citations.

---

### User Story 2 - Governed Query Execution (Priority: P1)

A business user runs a generated query and sees results, with row/column-level
security enforced so they only see data they are authorized to view.

**Why this priority**: Safety and trust are non-negotiable for self-serve
analytics. Without governance, the product cannot be deployed in regulated
environments.

**Independent Test**: Business user with restricted access runs a query that
would return sensitive rows; the result set is automatically filtered to their
authorized scope.

**Acceptance Scenarios**:

1. **Given** a user with limited row-level permissions, **When** they execute a
   query, **Then** results exclude rows they are not authorized to see.
2. **Given** a user with limited column-level permissions, **When** they execute
   a query, **Then** restricted columns are omitted or redacted.
3. **Given** any query execution, **When** it completes, **Then** an audit log
   entry records who ran what query against which datasource and when.
4. **Given** an authorized user, **When** they submit a generated query for
   execution, **Then** the service executes it on the user's behalf through a
   governed execution path and returns the result set directly to the user.

---

### User Story 3 - Query Validation & Dry Run (Priority: P2)

A user validates a generated query against governance rules and previews its
impact before execution.

**Why this priority**: Prevents accidental data exposure or expensive queries
from reaching the database. Builds user confidence in the system.

**Independent Test**: User submits a generated query for validation; the system
reports whether it passes governance rules, estimates row count and cost, and
shows a dry-run preview.

**Acceptance Scenarios**:

1. **Given** a generated query, **When** the user requests validation, **Then**
   the system checks it against access policies and returns a pass/fail result
   with reasons.
2. **Given** a query that passes validation, **When** the user requests a dry
   run, **Then** the system returns estimated row count and execution cost
   without materializing results.
3. **Given** a query that violates a governance rule, **When** validation runs,
   **Then** the user sees which rule was violated and a suggestion to fix it.

---

### User Story 4 - Saved Queries & Semantic Layer (Priority: P2)

A user saves a useful query with a business-friendly name and description, so
the team can reuse it without rewriting.

**Why this priority**: Builds organizational knowledge over time and reduces
repetitive querying. Turns ad-hoc questions into team assets.

**Independent Test**: User saves a query as "Monthly Sales by Region", then
another team member finds it by name and runs it against fresh data.

**Acceptance Scenarios**:

1. **Given** a generated or manually written query, **When** the user saves it
   with a name and description, **Then** it appears in the shared query library.
2. **Given** a saved query in the library, **When** another authorized user
   opens it, **Then** they see the query, description, declared parameters,
   and can execute it against current data by binding parameter values.
3. **Given** a saved query, **When** the underlying schema changes, **Then** the
   system flags the query for review.

---

### User Story 5 - Result Explanation & Visualization (Priority: P3)

A user sees query results explained in plain language alongside a chart, making
the data immediately understandable without manual analysis.

**Why this priority**: Differentiator — turns query results into actionable
insights. Important for non-analyst users.

**Independent Test**: User runs a query that returns sales by region; the system
shows "Sales are highest in the West region at $1.2M, 30% above the next
region" and a bar chart.

**Acceptance Scenarios**:

1. **Given** query results, **When** they are returned, **Then** a plain-English
   summary highlights key patterns (totals, trends, outliers).
2. **Given** query results with a categorical dimension and a metric, **When**
   displayed, **Then** an appropriate chart type is automatically selected and
   rendered.
3. **Given** a result explanation, **When** the user inspects it, **Then** they
   can see the data sources and reasoning behind each cited statement.

### Edge Cases

- What happens when the database schema is very large (hundreds of tables)?
  Retrieval must be scoped to relevant tables only, with fallback to schema
  exploration if the user's question is too vague.
- How does the system handle ambiguous column names (e.g., two "amount"
  columns in different tables)? It should qualify column references with table
  names and ask for disambiguation when confidence is low.
- What happens when a natural-language question includes private or sensitive
  information? PII must be redacted before the prompt reaches the LLM, and
  the raw question must not appear in logs without sanitization.
- How does the system behave when the underlying datasource is unavailable?
  It should return a clear error message identifying the disconnected
  datasource and suggesting next steps.
- What happens when a saved query references a table or column that no longer
  exists? The system should detect schema drift and flag the query as needing
  review rather than failing silently at execution time.

## Requirements

### Functional Requirements

- **FR-001**: Users MUST be able to register a datasource by providing
  connection details and credentials.
- **FR-002**: The system MUST ingest and store schema metadata (tables,
  columns, types, relationships) from registered datasources.
- **FR-003**: Users MUST be able to ask natural-language questions and receive
  generated SQL queries.
- **FR-004**: Generated queries MUST be grounded in the registered schema via
  retrieval-augmented generation.
- **FR-005**: The system MUST support row-level and column-level access
  policies that are enforced on every query execution.
- **FR-006**: All query executions MUST be recorded in an append-only audit
  log with user identity, timestamp, query text, and datasource.
- **FR-007**: Users MUST be able to validate a query against governance rules
  before execution.
- **FR-008**: Users MUST be able to dry-run a query to see estimated row count
  and cost without materializing results.
- **FR-009**: Users MUST be able to save queries with a name and description
  to a shared library.
- **FR-010**: Users MUST be able to browse, search, and execute saved queries
  from the library.
- **FR-011**: The system MUST detect schema drift and flag saved queries that
  reference missing or changed schema elements.
- **FR-012**: Generated SQL queries MUST include a plain-English explanation
  of what the query does.
- **FR-013**: Query results MUST include a natural-language summary
  highlighting key patterns.
- **FR-014**: The system MUST automatically select and render appropriate
  chart types for query results.
- **FR-015**: The system MUST enforce tenant isolation: each tenant owns its
  own datasources, access policies, saved queries, and audit log; users MUST
  NOT be able to read, execute, or reference resources belonging to another
  tenant, and cross-tenant retrievals MUST be blocked at the data layer.
- **FR-016**: PII and sensitive information in user questions MUST be
  redacted before being sent to the LLM.
- **FR-017**: Datasource credentials MUST be stored encrypted under a
  customer-managed key in a managed external secret store, and retrieved at
  query-execution time; credentials MUST NOT be persisted in the application
  database or logs.

### Key Entities

- **Datasource**: A database connection with credentials, connection string,
  and ingested schema metadata (tables, columns, relationships).
- **QueryRequest**: A natural-language question submitted by a user, with
  metadata about the target datasource and requesting user.
- **GeneratedQuery**: A SQL query produced by the system, including the
  generated SQL, explanation, confidence score, and grounding citations.
- **AccessPolicy**: Row-level and column-level rules that define who can see
  what data, expressed as predicates or column allow/deny lists.
- **SavedQuery**: A tenant-scoped, versioned query with a name, description,
  and zero or more typed parameter declarations; each save creates an
  immutable revision and parameter values are bound at execution time.
- **AuditLogEntry**: An append-only record of query execution and
  administrative actions, with user, action, timestamp, and outcome.
- **Tenant**: An isolated organizational unit that owns datasources, users,
  policies, and saved queries.

## Success Criteria

### Measurable Outcomes

- **SC-001**: A user can register a datasource and generate a correct SQL
  query from a natural-language question in under 3 minutes (first-time
  setup).
- **SC-002**: Generated SQL queries are semantically correct (produce the
  intended results) for at least 85% of test questions drawn from real
  analyst workflows.
- **SC-003**: Users with restricted permissions never see data outside their
  authorized scope (verified by automated tenant-isolation tests).
- **SC-004**: A saved query can be discovered and executed by another team
  member in under 30 seconds.
- **SC-005**: Query validation catches 100% of policy-violating queries
  before execution (measured against a known-violation test suite).
- **SC-006**: The system supports at least 5 concurrent users per tenant
  without degradation in query generation latency.

## Assumptions

- Users have stable internet connectivity and a modern browser.
- Datasources are relational databases (Postgres, Snowflake, BigQuery, SQL
  Server); other types are out of scope for the initial release.
- The system is cloud-hosted; on-prem deployment is not supported at MVP.
- Natural-language input is in English; other languages are out of scope for
  the initial release.
- Users have basic familiarity with their database schema and can formulate
  questions that reference known tables and columns.
- The system will use third-party LLM APIs; model availability and cost are
  outside the system's control.
