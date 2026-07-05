# QueryPilot — Client Presentation

**Format:** 16 slides · ~25–30 minutes + 10 minutes Q&A
**Audience:** Client stakeholders, IT leadership, data & analytics, security
**Goal:** secure a design-partner commitment and align on the first 90-day scope

> **Note for the presenter:** the source of truth is the slide outline below;
> when the deck is built, each slide has a one-sentence *key message* (top of
> slide), a *visual* (described), a *script* (what to say), and a *back-up*
> (what to expect from the audience and how to respond).

---

## Slide 0 — Cover

**Visual:** dark slate background, single accent rule, QueryPilot wordmark, project tagline, presenter name & date.
**Key message:** *QueryPilot — turn questions into governed answers.*

**Script:**
> "Thank you for the time. Today I'm going to walk you through QueryPilot: a governed, AI-powered copilot that turns plain-English questions into safe, audit-ready answers — in under six seconds. I'll cover the problem, the design, the security posture, the numbers, and what the first 90 days look like together."

---

## Slide 1 — The moment

**Visual:** split-screen photo, frustrated analyst on the left (sticky notes, five open tickets), confident business user on the right looking at a screen.
**Key message:** *The data team is the bottleneck. Compliance is the brake. The user is the one who pays the wait.*

**Script:**
> "Before we talk about the product, I want to name the moment. On the left, a data analyst with five open tickets, a Notion page of unanswered questions, and a Slack tab open. On the right, a business user who needs an answer by Friday to brief the leadership team. The analyst is the bottleneck. The user is the one who pays. And if they go around — copy data into a spreadsheet, paste it into ChatGPT — you've got a compliance story to tell your CISO."

**Back-up (Q&A):**
- *“Is this just a chatbot?”* → No. A chatbot has no execution boundary. QueryPilot runs every query through a hardened gateway that enforces your policies.

---

## Slide 2 — The three forces

**Visual:** three horizontal bars labelled *Demand*, *Supply*, *Risk*, with arrows pointing inward. The intersection is a glowing dot labelled *Backlog*.
**Key message:** *Demand is exploding. Supply is flat. Risk is unbounded. The intersection is the backlog.*

**Script:**
> "Three forces. Demand for data is exploding — every team, every quarter. The supply of data analysts is roughly flat. And every shortcut a user takes to bypass the queue — every export, every paste — expands the risk surface. The intersection of those three forces is the backlog. QueryPilot is designed to widen the supply side and collapse the risk side, by moving the analyst's *authoring* work from "every dashboard" to "every policy, once"."

---

## Slide 3 — The insight

**Visual:** a circle-and-arrow diagram. Outer ring: *Policy*. Inner ring: *Question*. Arrow from question to policy with label *“governed”*.
**Key message:** *Stop authoring dashboards. Start authoring policy.*

**Script:**
> "The insight is small and old. The thing that's repeatable is not the question — it's the *rule about the question*. So QueryPilot inverts the loop. The data team doesn't build dashboards; it builds policy. The user asks the question; the system applies the policy. Every time. And the policy is the same policy that protects your data warehouse today."

---

## Slide 4 — What QueryPilot does

**Visual:** a single, clean wireframe of the QueryPilot UI: question field at top, generated SQL + explanation + confidence + citations in the middle, result table + chart + summary at the bottom.
**Key message:** *Ask. Review. Execute. Save.*

**Script:**
> "Here's the product. The analyst types a question. QueryPilot retrieves the live schema, generates grounded SQL with citations, shows the explanation and the confidence. If it's ambiguous, it asks a clarifying question. The analyst reviews, validates against the policy, and executes. The result comes back typed, summarized in plain English, with an auto-selected chart. One click saves it as a team asset, parameterized for next time."

**Back-up:**
- *“What if the model is wrong?”* → The confidence score and the citations are right there. The model is not the source of truth — your data is.

---

## Slide 5 — How it works (architecture)

**Visual:** the system diagram from `docs/README.md` §4, with a one-line caption under each box. Clean, monochrome, with one accent color for the "user".
**Key message:** *One hardened execution path. No exceptions.*

**Script:**
> "The architecture is deliberately boring — and that is the security feature. There is one way to execute a query, and that way goes through the Query Execution Service. The gateway handles auth, PII redaction, rate limiting. The AI service handles the model. The QES opens a short-lived connection, applies your policy wrapper, runs the query, and writes the audit log. The model never sees raw rows. The model never sees raw credentials. The model never executes anything."

---

## Slide 6 — Security & compliance

**Visual:** a single shield icon with eight labeled quadrants: OIDC, RBAC, ABAC, RLS, Audit, PII, Vault, Signing.
**Key message:** *Every principle from your security review is a feature, not a bolt-on.*

**Script:**
> "Let me walk the security review checklist. OIDC for identity, RBAC and ABAC for authorization, row-level security at the database as defense-in-depth, an append-only audit log — no UPDATE, no DELETE grants — PII redacted before the LLM, secrets in a customer-managed-key vault, every image signed and SBOM'd. These aren't aspirations. They are in the architecture, in the schema, in the CI pipeline. Your CISO can audit the threat model; it's published."

**Back-up:**
- *“Is the LLM a black box?”* → The LLM is an adapter. We can swap it. The governance layer is the same.

---

## Slide 7 — Tech stack

**Visual:** a four-column table: *Edge* (React/Vite), *API* (.NET 10), *AI* (Python 3.12), *Platform* (Postgres + pgvector, Redis, Service Bus, AKS).
**Key message:** *Polyglot by necessity, polyglot by design.*

**Script:**
> "The polyglot choice is intentional. The .NET tier gives you enterprise observability, EF Core, MassTransit, and ArchUnitNET — every dependency direction is test-enforced. The Python tier hosts LangGraph, where the AI ecosystem is densest. pgvector means one system of record for transactional and vector data. The blast radius of a misconfiguration is one tier, not the whole product."

---

## Slide 8 — The numbers

**Visual:** four large stat cards: **85%** accuracy on BIRD-SQL, **100%** injection-block rate, **< 6s** p95 grounded answer, **5+** concurrent users per tenant.
**Key message:** *Measurable, not aspirational.*

**Script:**
> "These four numbers are the ones we hold ourselves to. Eighty-five percent semantic accuracy on the BIRD-SQL benchmark, which is the standard test for NL-to-SQL. One hundred percent prompt-injection block rate, enforced by the classifier in CI. Under six seconds p95 for a grounded answer — that's the budget the Constitution sets and the eval suite enforces. Five concurrent users per tenant minimum, with headroom to twenty-five. These are not promises. They are CI gates."

---

## Slide 9 — Demo (live or recorded)

**Visual:** screen recording of the live UI: "show me total sales by region for last quarter" → generated SQL → execute → bar chart → "save as Monthly Sales by Region".
**Key message:** *Six seconds. End-to-end.*

**Script:**
> "Let me show you. *(demo)*. Notice what didn't happen: I didn't write any SQL. I didn't ask an analyst. I didn't export a CSV. I didn't open a ticket. Six seconds, end-to-end, with a citation for every column and a confidence score on the generated query. *(click save)*. Now it's a team asset."

**Back-up:**
- *“What if the answer is wrong?”* → The user sees the SQL, the explanation, the citations. If the SQL is wrong, the user can edit and save a new revision. Wrong answers get caught, fixed, and propagated.

---

## Slide 10 — What you get

**Visual:** three layers: *Outcomes* (top), *Capabilities* (middle), *Foundations* (bottom). Bullet lists, three items each.
**Key message:** *Outcomes. Capabilities. Foundations.*

**Script:**
> "Outcomes: faster time-to-insight, lower analyst load, no shadow analytics. Capabilities: NL-to-SQL with citations, governed execution, policy authoring, audit log, saved queries, explanations and charts. Foundations: OIDC, RBAC, ABAC, multi-tenant isolation, append-only audit, PII redaction, vault-backed secrets, signed images, threat model."

---

## Slide 11 — What we are not

**Visual:** a single panel with four "no" lines, each struck through with a red bar.
**Key message:** *Boundaries, by design.*

**Script:**
> "Four things we are not. We are not a BI tool — we are not a replacement for Tableau or Power BI; we are the layer in front of them. We are not a chatbot — the model never sees your data and never executes anything. We are not a multi-tenant SaaS — every customer is isolated by schema and policy. And we are not a research project — this is a production product, with a Constitution and a CI pipeline."

---

## Slide 12 — Pricing (placeholder)

**Visual:** three tiers — *Team*, *Business*, *Enterprise* — with three pricing axes (tenants, seats, LLM usage).
**Key message:** *Aligned to value. Auditable on the invoice.*

**Script:**
> "Pricing follows three axes: tenant count, analyst seats, and LLM usage. We'll share the detailed rate card in the follow-up. The promise is that the bill is auditable — every grounded answer has a cost, every seat has a name, every tenant is a number."

---

## Slide 13 — Roadmap

**Visual:** four-quarter timeline: Q3 '26 MVP, Q4 '26 saved queries + validation, Q1 '27 AWS portability, Q2 '27 connectors + on-prem.
**Key message:** *A 12-month plan, not a slide.*

**Script:**
> "This is a 12-month plan, not a slide. Q3 ships the MVP — registration, NL-to-SQL, governed execution, audit. Q4 adds saved queries, validation, and the team library. Q1 brings AWS portability — the design is cloud-agnostic from day one. Q2 adds no-code connectors and the on-prem option for regulated customers. Each quarter has a fixed demo and a fixed gate."

---

## Slide 14 — Engagement model (90 days)

**Visual:** a horizontal three-step arrow: *Days 0–14: Foundation* → *Days 15–45: First value* → *Days 46–90: Production*.
**Key message:** *Three milestones. Three gates. One decision.*

**Script:**
> "The first 90 days are three milestones. Days zero to fourteen: we stand up the platform in your tenant, we model your policy, we train your first three analysts. Days fifteen to forty-five: you go live on one real datasource, with the audit log turned on. Days forty-six to ninety: you go to production, with three datasources, ten saved queries, and a measurable reduction in backlog. At the end of ninety days we have a joint go/no-go on the full rollout."

**Back-up:**
- *“What does it cost us in time?”* → A named data steward for one day a week, an IT contact for one hour a week, three pilot analysts for two hours each.

---

## Slide 15 — Q&A / Open mic

**Visual:** a single large question mark, the QueryPilot wordmark, and the contact line.
**Key message:** *Your turn.*

**Script:**
> "I'll stop here. I'd love to hear what's hardest in your data org right now. What's the question you wish you could answer without filing a ticket?"

---

## Slide 16 — Thank you / Contact

**Visual:** contact card: name, email, repository link, design-partner CTA, calendar link.
**Key message:** *Let's build the first one together.*

**Script:**
> "Thank you. The repo is open to design partners under NDA. Grab a slot on my calendar before you leave, or email me directly. I'd rather show you the demo in your environment than pitch the deck in mine."

---

## Appendix slides (do not present unless asked)

- **A1 — Data model** (entities + relationships from `data-model.md`)
- **A2 — API contract** (REST surface from `contracts/api.md`)
- **A3 — Agent contract** (gRPC surface from `contracts/agent.md`)
- **A4 — Event contract** (CloudEvents from `contracts/events.md`)
- **A5 — Threat model** (STRIDE table from `docs/security/threat-model.md`)
- **A6 — AI eval harness** (BIRD-SQL, Spider 2.0, golden set, thresholds)
- **A7 — Cloud portability** (AWS/GCP equivalents from `docs/portability/aws-gcp-notes.md`)
- **A8 — Constitution** (six principles, governance, quality gates)

## Speaker notes (one-liners to memorize)

- *“One hardened execution path. No exceptions.”*
- *“The model is not the source of truth. Your data is.”*
- *“The LLM is an adapter. The governance is the same.”*
- *“Eighty-five. One hundred. Six seconds.”*
- *“Stop authoring dashboards. Start authoring policy.”*
