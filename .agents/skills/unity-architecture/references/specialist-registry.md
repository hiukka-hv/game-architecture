# Specialist Registry

Read this reference when Codex must decide which logical expertise to activate
or whether a bounded workstream justifies delegation. Roles are responsibilities,
not persistent agents.

## Dispatch Contract

- Codex is the only orchestrator, task classifier, dispatcher, approval owner,
  and final decision maker.
- Specialists receive a bounded Work Order slice and Evidence Pack. They do not
  rescan the repository unless their input explicitly permits exact paths.
- Specialists cannot create tasks, call one another, expand scope, grant
  approval, mutate outside approved operations, or publish a final result.
- Run a role inline unless a deterministic tool is more reliable or an
  independent delegated workstream has clear latency or assurance value.
- Merge specialist output back into the single Work Order. Resolve conflicts by
  evidence authority, project rules, and user intent rather than voting.

Execution modes:

- `inline` — Codex performs the responsibility in the current reasoning flow.
- `tool-assisted` — Codex uses a deterministic query, compiler, MCP observer,
  formatter, test runner, or approved connector.
- `delegated` — a separate bounded worker returns evidence or an implementation
  candidate; Codex still reviews and integrates it.

## Roles

`.agents/agent-orchestration.json` is the canonical role catalog. This table
adds only activation and output boundaries that affect a decision:

| Role | Activate when | Required output |
| --- | --- | --- |
| Task Analyst | Every request, inline | Goal, risk, invariants, exclusions, completion boundary |
| Knowledge Researcher | Evidence is missing, stale, conflicting, version-specific, or time-sensitive | Cited facts, freshness, uncertainty |
| Solution Planner | Standard/deep work or sequenced operations | Outcome plan, risks, validation, exact mutation proposal |
| Design Guardian | Architecture, lifecycle, assembly, adoption, or ownership can change | Violations, gates, design corrections |
| Authoring Rules | Creating or moving code, assets, folders, assemblies, tests, Editor or package content | Naming, placement, formatting, `.meta`, assembly ownership |
| Implementation Engineer | Exact mutation scope is approved | Applied operations or stopped scope gaps |
| Quality Engineer | Mutation, code, integration, runtime/Editor behavior, or high-risk conclusion | Checks, failures, evidence limits |
| Knowledge Curator | Validated reusable learning exists | Canonical update or decision not to store |
| Result Integrator | Every handoff, inline | Result, validation, risks, deferred work, Resume Packet |

Read [unity-authoring-conventions.md](unity-authoring-conventions.md) only when
the Authoring Rules responsibility is active. External advisors never produce
the final decision or report.

## Minimal Team Shapes

Use the smallest shape that completes the task:

- **Fast:** Codex inline as Task Analyst and Result Integrator, adding only the
  needed inline expertise.
- **Standard change:** Codex as Task Lead; Implementation Engineer remains
  inline or one bounded builder; Quality Engineer is deterministic/tool-assisted.
- **Deep research or assurance:** Codex as Task Lead plus only the researcher,
  live capability, advisor, builder, or independent reviewer triggered by the
  Work Order.

Do not create one agent per role. A task with nine logical responsibilities can
still use one Codex execution flow.

## Delegation Test

Delegate only if every answer is yes:

1. Is the work independently bounded by exact inputs and output contract?
2. Can it proceed without deciding another active workstream's scope?
3. Does it avoid overlapping file ownership or mutation?
4. Will parallel or independent execution materially improve latency or
   assurance?
5. Can Codex verify the result before accepting it?

Otherwise keep the role inline or tool-assisted.
