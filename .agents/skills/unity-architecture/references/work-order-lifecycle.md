# Work Order Lifecycle

Use this reference for multi-stage work, mutation requests, handoffs, or tasks
that must resume without repeating discovery. Codex owns every state transition.

## Work Order

Create one bounded Work Order before broad investigation. Keep it in the task
context unless a durable or machine-consumed artifact is genuinely needed.

```json
{
  "request": "User request in its original meaning",
  "taskKind": "implementation",
  "risk": "medium",
  "knowledge": {
    "state": "fresh",
    "scope": "project"
  },
  "requires": {
    "architecture": true,
    "authoringRules": true,
    "code": true,
    "liveUnity": false,
    "currentExternalFacts": false,
    "externalService": false,
    "externalPlanningOpinion": false,
    "formatting": true,
    "deviceValidation": false
  },
  "requestedActions": {
    "unityObservation": false,
    "localMutation": true,
    "unityMutation": false,
    "externalWrite": false,
    "installOrConnect": false,
    "externalAdvisory": false
  },
  "invariants": [],
  "excludedAreas": [],
  "exactChanges": [],
  "validationObligations": [],
  "approvals": {
    "exactChangeListFingerprint": null,
    "unityObservation": false,
    "localMutation": false,
    "unityMutation": false,
    "externalWrite": false,
    "installOrConnect": false,
    "externalAdvisory": false
  },
  "knowledgeCandidate": false,
  "validationEvidence": false
}
```

Also record, in prose when useful:

- desired outcome and completion conditions;
- protected invariants and excluded areas;
- evidence already available and freshness or source hashes;
- exact paths proposed for inspection and later mutation;
- unresolved decisions, validation obligations, and manual boundaries.

For a behavioral fix, record the affected host, failing action sequence,
observable expected result, and the evidence required to close it. Attach checks
to those outcomes, not merely to the helper or assembly being edited. The same
compact acceptance contract is reused during implementation and handoff.

Codex performs semantic classification. Do not use keyword matching as the
decision authority. Use `route_work_order.py` only after Codex has normalized
the fields; the helper makes routing and approval consequences deterministic.

## Route Selection

Choose the smallest route that satisfies the evidence and risk requirements.

### Fast

Use for low-risk discussion, explanation, documentation, or a narrow change
with fresh evidence and no live or external dependency. Codex executes all
logical roles inline. Skip web, Unity MCP, external advisors, broad manifest
queries, and unrelated validation unless a concrete trigger appears.

For a read-only Fast task, the Work Order may remain implicit in the task
context: goal, scope, exclusions, evidence freshness, and validation boundary.
Serialize and route the full schema only when mutation, live/external access,
multi-stage continuation, stale/conflicting evidence, or a deterministic
permission consequence requires it.

### Standard

Use for ordinary diagnosis, architecture, authoring, implementation, review,
or bounded research. Build a focused Evidence Pack, produce the exact approval
proposal when mutation is requested, implement only after approval, and run
focused validation.

### Deep

Use when risk is high, evidence conflicts, current external facts are needed,
live Unity state is required, an
external account or provider is involved, device behavior matters, or Codex
has justified an external planning opinion. Deep means adding required
capabilities, not multiplying agents or rescanning the repository.

A requested route may escalate but must not downgrade the minimum route derived
from risk and capability triggers.

## State Machine

Move through these stages. Skip a stage only when its output is unnecessary and
record the reason in the Work Order.

1. **Intake** — preserve user intent, exclusions, permissions, and definition
   of done.
2. **Classify** — set task kind, risk, knowledge state, required capabilities,
   requested actions, and route.
3. **Evidence** — collect the smallest authoritative Evidence Pack; separate
   project facts, reusable patterns, external claims, and hypotheses.
4. **Plan** — state each action, purpose, expected result, dependency, and
   validation. Produce an exact change list before requesting mutation.
5. **Rule check** — reconcile architecture, authoring, naming, formatting,
   Editor, package, and permission rules. Resolve conflicts by authority and
   proximity.
6. **Approval** — bind approval to exact targets. Keep observation active while
   mutation remains blocked.
7. **Implement** — apply only approved operations, preserve unrelated changes,
   and stop when scope must expand.
8. **Validate** — check diff hygiene and the affected assemblies, tests, live
   state, external boundary, or device behavior in proportion to risk.
9. **Learn** — promote only validated, reusable knowledge into its existing
   canonical source. Do not save a hypothesis as a rule.
10. **Integrate** — report changes, evidence, validation, remaining risks,
    manual work, and a compact resume packet.

## Evidence Pack

Pass one Evidence Pack between roles instead of allowing repeated discovery.
It should normally contain:

- request, route, scope, invariants, exclusions, and permission state;
- relevant AGENTS and knowledge decisions, without copying whole manuals;
- exact inspected paths with hashes when mutation planning depends on them;
- manifest facts or focused source excerpts, clearly labelled;
- unresolved questions and the evidence needed to answer them;
- proposed operations, affected assemblies, and validation obligations.

Cache evidence only for the current project state. Invalidate an item when its
source hash, manifest freshness, package version, external timestamp, or live
Editor state no longer supports it.

Reuse already-read instructions and inspected evidence within a task when their
identity is unchanged and the active instructions permit it. A continuation
checks the bounded changed inputs, not the entire repository. Track the question
each call answers; stop gathering when the acceptance decision has sufficient
evidence. Truncated output is incomplete: retrieve the missing part or issue a
narrower query. Do not repeatedly print the same full output with the same limit.

## Architecture Evidence

Use architecture queries only when architecture facts materially reduce the
work. A trivial text or isolated script change does not require the entire
query pipeline.

For manifest-dependent work:

```powershell
python .agents/skills/unity-architecture/scripts/query_architecture.py doctor --compact
python .agents/skills/unity-architecture/scripts/query_architecture.py summary --compact
python .agents/skills/unity-architecture/scripts/query_architecture.py context "request"
python .agents/skills/unity-architecture/scripts/query_architecture.py plan "request"
python .agents/skills/unity-architecture/scripts/query_architecture.py review "request"
```

- Use `context` when only bounded navigation is needed.
- Use `plan` once for an evidence-bounded draft; it does not authorize mutation.
- Use `review` after a draft scope is accepted to collect bounded, line-numbered
  evidence and hashes.
- Open only focused paths returned by the query or justified by direct source
  dependencies.
- Treat manifest facts as generated evidence and lexical candidates only as
  navigation suggestions.

Prefer a fresh manifest. If evidence is stale and the owning user or Editor
must perform the refresh, do not block a read-only discussion that can be
bounded with direct source and asset evidence. Label the stale boundary,
exclude conclusions that require live/generated proof, and make refresh a
validation obligation. Never hide an actual compiler, registration, GUID, or
current-source failure behind this fallback.

Useful advanced commands:

```powershell
python .agents/skills/unity-architecture/scripts/query_architecture.py flow "Loading Work"
python .agents/skills/unity-architecture/scripts/query_architecture.py scene menu
python .agents/skills/unity-architecture/scripts/query_architecture.py module Save
python .agents/skills/unity-architecture/scripts/query_architecture.py type GameFlowStep
python .agents/skills/unity-architecture/scripts/query_architecture.py validation
python .agents/skills/unity-architecture/scripts/query_architecture.py search RemoteConfig
python .agents/skills/unity-architecture/scripts/query_architecture.py scaffold-proposal "request"
python .agents/skills/unity-architecture/scripts/query_architecture.py design-proposal "request"
python .agents/skills/unity-architecture/scripts/query_architecture.py validate-proposal path.json
```

Exit codes are `0` success, `2` discovery or input failure, `3` usable but stale
evidence, `4` invalid mutation proposal, `6` failed evaluation, `7` invalid
provider response, `8` terminal post-apply verification failure, and `9`
successful apply with Unity verification still pending. Inspect the full JSON
before deciding whether work can continue.

## Approval and Execution

Observation never authorizes mutation. For every requested action, Codex must
bind the user's approval to the exact target class:

- local files;
- live Unity observation;
- Unity Editor state or assets;
- external service writes;
- connection or installation;
- external advisory data sharing;
- manual device work.

Local, Unity, external-write, and install/connect mutation additionally require
an exact change list. Each entry identifies `target`, `action`, exact `resource`,
and `destination` for a move or rename. Route the draft once to obtain its
canonical SHA-256 `exactChangeFingerprint`; after the user approves that list,
store the same value in `approvals.exactChangeListFingerprint`. Mutation remains
blocked when the fingerprint is absent or different. If implementation
discovers a new file, operation, assembly edge, provider write, or Unity
mutation, update the list and request approval for its new fingerprint rather
than silently widening scope.

`requires.liveUnity` automatically requests `unityObservation`. This approval
does not use an exact change list and never authorizes `unityMutation`.

An approved continuation, retry, or focused source fix within the same actions,
paths, purpose, and permission classes keeps its approval. Recheck changed
evidence without requesting that identical approval again. A matching path hash
does not authorize a materially different purpose or side effect. Authorization
summary flags are true only for requested and approved actions; a false flag on
an unrequested action is not a blocker for the requested task.

Provider automation remains optional. Before using `prepare-run`, `run-agent`,
or `apply-agent-response`, read [agent-runner.md](agent-runner.md). A provider
response hash or approval code proves response identity, not user approval.
Never auto-commit.

## Validation Matrix

Always check scope and diff hygiene. Add only relevant checks:

| Trigger | Required assurance |
| --- | --- |
| Local mutation | Exact-path and unrelated-change review |
| C# or asmdef | Compile every affected assembly; run focused tests when present |
| Unity asset or folder | Paired `.meta`, unique GUID, reference and import checks |
| Editor workflow | Read the Editor standard; verify idempotence, Undo, validation, and Play Mode safety |
| Live Unity claim | Observe console/state/tests through an authorized live capability |
| Runtime lifecycle | Focused tests, Play Mode, or device evidence as required |
| External provider | Verify local configuration plus explicit external/manual boundaries |
| Performance claim | Target-device measurement; otherwise label it a target or hypothesis |
| Knowledge promotion | Validation evidence and one canonical destination |

Compilation proves compatibility, not performance or complete lifecycle
behavior. Report verified, inferred, and deferred outcomes separately.

For each acceptance outcome, distinguish `implemented`, `automated-checks-pass`,
`workflow-verified`, and `unresolved/deferred`; they are report labels, not new
module-ledger statuses. Verify the production host and action sequence for input
or UI defects. A helper fixture cannot establish its consumers' interaction.
When the owning capability is unavailable or not authorized, retain that exact
checkpoint instead of substituting weaker evidence and reporting success.

A later user report or current-source failure invalidates the affected success
claim. Preserve valid lower-level tests and their narrower boundary; reconcile
the contradiction before closing the workflow or promoting its proposed fix.

## Learning and Resume

Use [knowledge-capability.md](knowledge-capability.md) for learning, invalidation,
and reuse. A `ready` learn stage means eligible for review, not permission to
write or proof of a useful lesson. `validationEvidence` must refer to the exact
claim and context; an unrelated passing test cannot satisfy it. Conflicting
evidence blocks promotion until reconciled. Recording an observed failure or
invalidating an older claim is distinct from promoting a new cause or solution.

For continuation across tasks, finish with a compact Resume Packet:

```text
Goal and current state
Approved exact scope and remaining permissions
Evidence paths/hashes and freshness boundary
Completed and pending stages
Validation completed and still required
Open decisions, risks, and next safe action
Deferred user-reported defects and invalidated completion claims
Applicable lesson used or a bounded improvement candidate, only when useful
```

The next Codex task should begin from this packet, verify changed evidence, and
resume at the first incomplete stage instead of repeating intake and discovery.

When the user changes priorities, retain deferred work without pursuing it.
Learning does not authorize background tasks, new file scope, or global skill
changes. Put an out-of-scope improvement in the handoff rather than silently
editing its owner.

## Evidence Boundaries

- Manifest absence does not prove architectural absence.
- Scene dependencies prove referenced assets or scripts, not hierarchy order,
  active state, exact component counts, or runtime readiness.
- Serialized configuration is an asset fact, not proof of service resolution or
  lifecycle order.
- Source snippets are incomplete evidence and require semantic interpretation.
- A proposal validator proves structural eligibility, never user approval.
- External documentation or AI output is not a project fact until reconciled
  with the project and validated.
