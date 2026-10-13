---
name: unity-verify
description: Verify Unity changes or workflows with proportionate checks and explicit source, host and evidence limits.
---

# Unity Verify

Establish whether the requested outcome is supported by current evidence. Read
repository and applicable nested AGENTS instructions. Reuse the task's acceptance
contract, exact scope and existing results; verification is not a new review or
permission to fix unrelated failures.

## Select the evidence boundary

Identify changed inputs, affected owners/assemblies, the target host and the
observable outcome. Check source identity and result freshness before reusing
evidence. Consult the shared
[validation matrix](../unity-architecture/references/work-order-lifecycle.md)
for permissions and applicable gates. Do not run every check for every task.

- Docs/skill/script changes use their own structure, link, runtime and affected
  tests; they do not require a Unity refresh merely because the repo is Unity.
- C#/assembly changes require affected compilation and relevant contract tests.
  Public API or module-complete claims also require the
  [API standard](../../knowledge/public-api-verification-standard.md) and ledger.
- Asset changes require metadata, identity/reference and appropriate import
  checks. Serialized appearance is not runtime composition proof.
- Input, UI, lifecycle, rendering, timing and platform outcomes need their real
  host when static/helper evidence cannot establish them. Keep device and
  provider gates explicit; compilation does not prove performance or 60 FPS.

Test creation and fixture repair are separate local mutations requiring approved
paths. A request to run existing tests does not authorize editing their expected
results or writing new production code to make them pass.

## Execute once at the owning boundary

For live Unity/external evidence, read the shared
[capability guidance](../unity-architecture/references/capability-routing.md)
and obtain applicable permissions. For the filesystem Unity bridge read its
[automation boundary](../../knowledge/unity-filesystem-automation-boundary.md).
For multiple generated-project builds read the
[sequential build boundary](../../knowledge/unity-generated-project-builds.md).

Finish the source batch and local checks before one authorized Unity import/test
group. Verify compiler readiness, requested assemblies, discovery, nonzero
execution and result identity. A timed-out outer call may have a valid exact
NUnit result; reconcile it before resubmitting. Zero discovered tests is not a
pass. Retain cleanup/restoration failures rather than hiding them behind test
success. Do not restart Unity or change scenes without the required authority.

For a failed gate, distinguish a product defect, fixture defect, stale source,
environment failure and unavailable evidence. Diagnose within scope, retain
useful passing evidence and rerun only affected checks after a change. Do not
weaken assertions, suppress errors or update a provenance stamp merely to pass.

## Report what is actually established

Separate implementation, automated-check success, workflow verification and
unresolved/deferred work. Record relevant source/result identity, host, failures
and next safe action without dumping transient logs or secrets into knowledge.
Do not call a phase complete with known compiler, metadata, registration or
partial-state failures. A later contrary observation reopens the affected claim.

Skill structure tests do not prove good model decisions. For agent/skill changes
use the [workflow evaluation procedure](../unity-architecture/references/agent-workflow-evaluation.md)
and label local walkthroughs separately from independent behavioral evidence.
