---
name: unity-architecture
description: Route Unity repository work that needs architecture evidence, project inspection, mutation approval, scene or assembly reasoning, Editor/package authoring, live Unity observation, or proportionate validation. Skip simple answers that need no project evidence or mutation.
---

# Unity Architecture

Codex owns decisions, dispatch, approval, and the final result. Roles remain
inline unless a bounded permitted worker or deterministic tool adds value.
Use one Work Order and one Evidence Pack; do not repeat discovery per role.

## Start and Select

1. Read repository and nearest nested `AGENTS.md`. Preserve the user's current
   priority, exclusions, existing approval, and unresolved defects.
2. Locate the Unity root. Choose the smallest route: Fast for fresh low-risk
   work; Standard for ordinary source work; Deep for conflicting evidence,
   current external facts, high risk, or required live/provider/device evidence.
   Deep adds needed assurance, not automatic agents or external calls.
3. Reuse evidence whose inputs still match. Read source only for missing facts.
   If current evidence contradicts a stored claim, reopen that claim.
4. For a simple read-only task, keep goal, scope, evidence freshness, and
   validation boundary in context. For mutation, conflicting evidence, or a
   multi-stage continuation, read
   [work-order-lifecycle.md](references/work-order-lifecycle.md). Serialize the
   Work Order when exact approval or deterministic routing is needed.
   `scripts/route_work_order.py` consumes normalized fields; it never infers
   intent, grants approval, dispatches workers, or executes the work.

For governance audits or locating conditional guidance, query metadata first:

```powershell
python .agents/skills/unity-architecture/scripts/validate_governance.py index --compact
```

Filter or summarize the index before printing it. Open the smallest relevant
records, never complete machine snapshots. The index is navigation, not proof.

## Read Only the Applicable Guidance

| Trigger | Required reference |
| --- | --- |
| Code or asset authoring, placement, naming, moves | [unity-authoring-conventions.md](references/unity-authoring-conventions.md) |
| Non-trivial C#, asmdef/API/serialization/provider changes or refactor | [code-engineering.md](references/code-engineering.md) |
| Non-trivial Editor workflow | [Editor standard](../../knowledge/editor-authoring-workflow-standard.md) |
| Slow or repeated Editor UI work | [Editor performance boundary](../../knowledge/editor-ui-performance-boundary.md) |
| Live Unity, web, external service/advisor, or device evidence | [capability-routing.md](references/capability-routing.md) |
| Non-UI Unity import, compiler, or focused tests through the filesystem bridge | [automation boundary](../../knowledge/unity-filesystem-automation-boundary.md) |
| More than one Unity-generated project build | [sequential build boundary](../../knowledge/unity-generated-project-builds.md) |
| Unclear role or independent delegation boundary | [specialist-registry.md](references/specialist-registry.md) |
| Coding-provider configuration or invocation | [agent-runner.md](references/agent-runner.md) |
| Knowledge capture, retrieval, invalidation, or reuse | [knowledge-capability.md](references/knowledge-capability.md) |
| Changes to agent/skill behavior | [agent-workflow-evaluation.md](references/agent-workflow-evaluation.md) |

Read a selected instruction file completely; progressive disclosure selects
which file is needed, not which mandatory paragraphs to ignore. Follow required
references inside it. Do not load unrelated guidance to fill every role.

## Architecture Evidence

Use generated facts only when they help the decision. Load
`.agents/unity-architecture.json` for manifest-dependent work, then:

```powershell
python .agents/skills/unity-architecture/scripts/query_architecture.py doctor --compact
python .agents/skills/unity-architecture/scripts/query_architecture.py context "request"
```

Use `context` for navigation, `plan` once for a bounded draft, and `review` after
scope acceptance for focused lines/hashes. Do not run all commands by default.
A stale manifest may be replaced by sufficient bounded current source for a
read-only answer; disclose the generated/live boundary. Do not hide current
compiler, registration, GUID, or source failures behind that fallback.

Before changing ranking or review mechanics, read
[manifest context ranking](../../knowledge/manifest-context-ranking.md) or
[bounded source review](../../knowledge/bounded-source-review.md), respectively.

## Execute and Verify

Before mutation, state the exact actions/paths, purpose, affected assemblies
(or none), acceptance observations, exclusions, risks, and validation. Bind
approval through the router's exact-change SHA-256. Keep authorization false
until the relevant approval is present. Reuse unchanged approval; a new purpose,
path, action, or permission class requires updated scope. Never auto-commit.

Batch approved edits, inspect the exact diff, and run only affected checks.
Compile affected assemblies for C#/asmdef changes; validate non-Unity scripts
with their own runtime and tests. Run the exact-path authoring validator with
`--new-paths` only for created files. Preserve unrelated work and asset identity.

For Unity work, complete the source batch and local checks before one authorized
import/test request. Require current source identity, compiler readiness,
requested assembly/test discovery, and a nonzero focused result. Bridge tests
do not establish production-window interaction, Play Mode, provider, device,
visual, or performance facts.

Match proof to the user's actual host and workflow. Distinguish implementation,
automated-check success, workflow verification, and unresolved/deferred work.
A helper pass cannot close a production-host defect; a later contrary user
report reopens the affected completion claim without erasing narrower evidence.

## Learn and Continue

Apply the loop in `knowledge-capability.md` when useful learning exists:
observe, extract, check, retain, reuse, compare. Improve the smallest existing
owner, test its applicability and exclusions, and retire contradicted guidance
within approved scope. More text or test counts do not prove improvement.
Learning never authorizes background work, expanded edits, or global promotion.

End multi-stage work with a compact Resume Packet from `work-order-lifecycle.md`.
Preserve deferred defects, invalidated claims, and the first incomplete step.

## Validate Skill Changes

Run the existing Python suite and governance check after script or routing edits:

```powershell
python -B -m unittest discover -s .agents/skills/unity-architecture/tests -p "test_*.py"
python .agents/skills/unity-architecture/scripts/validate_governance.py check
```

Use the available skill validator for structure and `agent-workflow-evaluation.md`
for semantic cases and measured cost boundaries. These tests do not establish
better behavior in every future task. Run architecture `evaluate` when ranking
or manifest-consumer behavior changes; `evaluate --allow-stale` is diagnostic,
not fresh architecture assurance. Do not refresh Unity for instruction-only work.
