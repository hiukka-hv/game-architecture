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

Use when risk is high, evidence conflicts, live Unity state is required, an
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

## Learning and Resume

Do not search the web again when verified knowledge is still fresh and adequate.
Search when knowledge is missing, stale, conflicting, time-sensitive, or the
task needs an authority not present locally. After validation, update the
existing canonical record rather than creating a duplicate.

For continuation across tasks, finish with a compact Resume Packet:

```text
Goal and current state
Approved exact scope and remaining permissions
Evidence paths/hashes and freshness boundary
Completed and pending stages
Validation completed and still required
Open decisions, risks, and next safe action
```

The next Codex task should begin from this packet, verify changed evidence, and
resume at the first incomplete stage instead of repeating intake and discovery.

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
