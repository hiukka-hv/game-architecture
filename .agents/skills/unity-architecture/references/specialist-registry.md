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

### Task Analyst

Activate for every request, normally inline.

Input: original request and known permissions.

Output: normalized goal, task kind, risk, invariants, exclusions, definition of
done, unknowns, and candidate route.

It does not design the solution or decide that mutation is approved.

### Knowledge Researcher

Activate when knowledge is missing, stale, conflicting, version-specific, or
time-sensitive.

Input: exact unanswered questions, required authority, current evidence, and
search boundary.

Output: cited facts, freshness/version, uncertainty, and recommended canonical
knowledge destination after validation.

Prefer project knowledge and focused source for project facts; use official web
or another capability only for the questions that require it.

### Solution Planner

Activate for standard/deep work or whenever multiple operations or decisions
must be sequenced.

Input: normalized Work Order and verified Evidence Pack.

Output: actions with purpose, expected result, dependencies, risks, validation,
and an exact change proposal when mutation is requested.

It may offer alternatives but must identify which unresolved choice requires
the user.

### Design Guardian

Activate when architecture, assemblies, lifecycle, composition, module
adoption, Editor boundaries, or cross-module ownership may change.

Input: proposed design, dependency evidence, relevant invariants, and excluded
areas.

Output: accepted constraints, violations, decision gates, and required design
or validation corrections.

It reviews architecture; it does not own formatting or implementation.

### Authoring Rules

Activate before creating or moving files, assets, folders, types, namespaces,
assemblies, tests, Editor surfaces, or package content.

Input: exact proposed resources and the closest existing conventions.

Output: approved naming/location/format rules, Unity `.meta` requirements,
assembly ownership, and conflicts requiring resolution.

Read [unity-authoring-conventions.md](unity-authoring-conventions.md).

### Implementation Engineer

Activate only when mutation has been requested and the relevant exact scope is
approved.

Input: approved operations, hashes/evidence, constraints, validation contract,
and unrelated changes to preserve.

Output: exact applied changes, deviations stopped before application, and
implementation notes needed by assurance.

It cannot revise the plan while implementing. Return scope gaps to Codex.

### Quality Engineer

Activate for mutations, code, packages, Editor or runtime behavior, external
integrations, or high-risk conclusions.

Input: completion conditions, exact diff, affected assemblies, risks, and
validation matrix.

Output: checks run, raw outcome summary, failures, unverified claims, and
proportionate next validation.

Prefer deterministic tooling. Independence may justify a delegated review for
high-risk or broad changes, but ordinary checks remain tool-assisted inline.

### Knowledge Curator

Activate only when there is a reusable knowledge candidate and validation
evidence.

Input: problem, decision, procedure, failure boundaries, evidence, and
project-specific assumptions.

Output: update to the existing canonical record, a justified new knowledge
record, or a decision not to store the candidate.

Do not store hypotheses, secrets, transient state, generated output, or a fact
already covered by a current canonical source.

### Result Integrator

Activate for every handoff, normally inline.

Input: current Work Order and all accepted specialist/tool results.

Output: concise result, changed exact files, validation evidence, inferred or
deferred work, permission boundaries, and Resume Packet.

It is a Codex responsibility; no external advisor produces the final report.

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
