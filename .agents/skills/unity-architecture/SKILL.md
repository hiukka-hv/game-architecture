---
name: unity-architecture
description: Select Unity task workflows and manage shared scope, approval and evidence; skip context-free answers.
---

# Unity Architecture

Codex owns decisions, dispatch, approval, and the final result. Roles remain
inline unless a bounded permitted worker or deterministic tool adds value.
Use one Work Order and one Evidence Pack; do not repeat discovery per role.

## Select the Requested Outcome

Read only the skill needed for the requested outcome, reusing the same evidence:

| Request | Workflow owner |
| --- | --- |
| Locate/understand existing owners or recover continuation context | [Project context](../unity-project-context/SKILL.md) |
| Evaluate correctness, diagnose a defect or assess readiness | [Review](../unity-review/SKILL.md) |
| Choose a new design, architecture improvement or migration | [Design](../unity-design/SKILL.md) |
| Build a new module, feature, provider or tool | [Create](../unity-create/SKILL.md) |
| Fix, refine, extend or refactor existing behavior | [Change](../unity-change/SKILL.md) |
| Verify changes or a workflow | [Verify](../unity-verify/SKILL.md) |
| Reconcile documentation, checkpoints or lessons | [Knowledge maintenance](../project-knowledge-maintenance/SKILL.md) |

This is not a mandatory context-review-design sequence. A known small fix needs
neither a new architecture design nor a full review. Combined requests may use
more than one workflow without repeating discovery or changing permissions.
Do not recursively reload this entry point from a focused skill. Scripts and
references stay here as shared resources; no extra workers are implied.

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

Evidence discovery belongs to [project context](../unity-project-context/SKILL.md).
Load it only for missing context, not when the approved task already has usable
evidence. Existing query tools and their permissions remain unchanged. A focused
skill's read-only boundary cannot authorize the next implementation stage.

Before changing ranking or review mechanics, read
[manifest context ranking](../../knowledge/manifest-context-ranking.md) or
[bounded source review](../../knowledge/bounded-source-review.md), respectively.

## Execute and Verify

Use Create or Change for the requested implementation and Verify for its
acceptance evidence. They share the existing Work Order, exact approval and
authoring standards; selection does not authorize a new path, purpose or
permission class. Reuse unchanged approval and preserve unrelated work.
Do not auto-commit. Keep implemented, checked, workflow-verified and deferred
outcomes distinct; a failed production workflow cannot be closed by a helper pass.

## Learn and Continue

Use [knowledge maintenance](../project-knowledge-maintenance/SKILL.md) when a
useful lesson or documentation reconciliation is needed. It owns that workflow;
the shared knowledge reference retains the detailed procedure. Routine unchanged
work needs no new record, and learning never expands permissions.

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
