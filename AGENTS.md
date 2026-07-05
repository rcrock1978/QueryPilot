<!-- SPECKIT START -->
For additional context about technologies to be used, project structure,
shell commands, and other important information, read the current plan
at /Users/rcrock1978/Documents/PROJECTS/Portfolio_023/QueryPilot/specs/001-nl2sql-copilot/plan.md
<!-- SPECKIT END -->

# QueryPilot

## Project state

This is a **Speckit-managed scaffold** — no application code exists yet. All features must follow the Speckit workflow. Do not write code outside that workflow.

## Workflow (in order)

- `/speckit.specify <description>` — create feature spec in `specs/<NNN>-<name>/spec.md`
- `/speckit.plan` — generate design artifacts (research.md, data-model.md, contracts/, quickstart.md)
- `/speckit.tasks` — break plan into executable tasks (tasks.md)
- `/speckit.implement` — execute tasks
- `/speckit.analyze` — cross-artifact consistency check (read-only)

## Speckit command separator

Commands use dot separator: `speckit.specify`, `speckit.plan`, etc. (configured in `.specify/integration.json`).

## Feature directory resolution

- `specs/<NNN>-<name>/` — auto-created by `speckit.specify`
- `.specify/feature.json` — persists the current feature directory for downstream commands
- To point at a different feature, update `.specify/feature.json` or set `SPECIFY_FEATURE_DIRECTORY` env var

## Key paths

| Path | Purpose |
|------|---------|
| `.specify/scripts/bash/` | Prerequisite checking (`check-prerequisites.sh --json`) |
| `.specify/templates/` | Spec, plan, tasks, checklist, constitution templates |
| `.specify/memory/constitution.md` | Project constitution (unfilled template) |
| `.opencode/commands/speckit.*.md` | Workflow command definitions |
| `.opencode/package.json` | OpenCode plugin (`@opencode-ai/plugin@1.15.13`) |

## Extension hooks

`.specify/extensions.yml` registers optional `agent-context` hooks after `specify` and `plan` commands. When prompted, run the hook or skip it.

## AGENTS.md markers

The `<!-- SPECKIT START -->` / `<!-- SPECKIT END -->` block above is updated by `speckit.plan` to reference the current plan. Do not remove or edit these markers manually.
