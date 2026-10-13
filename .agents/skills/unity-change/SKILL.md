---
name: unity-change
description: Fix, tune, extend or refactor existing Unity behavior; preserve contracts and verify the affected workflow.
---

# Unity Change

Modify an existing capability within the user's requested scope. Read repository
and applicable nested AGENTS instructions. A diagnosis-only request belongs to
[review](../unity-review/SKILL.md); it does not authorize implementing a fix.

## Establish the change and acceptance

Reuse existing evidence and approvals when their purpose, paths and inputs still
match. Inspect the affected owner and consumers, not the whole repository by
default. For a bug, define the failing host, action sequence, expected result
and evidence supporting the cause. For a requested refinement, define the
observable difference and behavior that must remain unchanged.

Do not repeat an unsuccessful repair merely because helper tests passed. A new
user failure reopens the host claim; compare the real input/lifecycle path before
adding cosmetic workarounds or another speculative abstraction. If the cause is
uncertain, state it and use bounded diagnosis rather than claiming a fix.

## Protect compatibility and ownership

Read the shared [authoring standard](../unity-architecture/references/unity-authoring-conventions.md)
and [Work Order lifecycle](../unity-architecture/references/work-order-lifecycle.md).
For non-trivial C#, public API, serialization, provider or refactor work, read the
[engineering gate](../unity-architecture/references/code-engineering.md).
Use [ARCHITECTURE.md](../../../ARCHITECTURE.md) when dependencies or ownership
change; a small UI adjustment need not become an architecture redesign.

Trace affected runtime callers, serialized references, registrations and data
identities. Preserve IDs, GUIDs, save formats, compatible APIs and unrelated
formatting unless an explicit migration includes them. Do not treat a text
search's absence as proof that serialized/reflection consumers do not exist.

State the exact change list and acceptance checks before mutation; keep its
fingerprint approval valid. A new path, purpose or permission class requires
updated scope. Implement the smallest complete change, not a temporary wrapper
with no removal plan. Group edits, then inspect the exact diff.

For Editor changes read the
[Editor standard](../../knowledge/editor-authoring-workflow-standard.md).
For slow/repeated Editor drawing add the
[performance boundary](../../knowledge/editor-ui-performance-boundary.md).
Keep native interaction, Undo and serialized behavior intact. Performance work
uses measured evidence and available performance guidance; do not label an
unmeasured refactor optimized or smooth.

## Validate the requested outcome

Use [verification](../unity-verify/SKILL.md) with the same acceptance observation.
Add focused regression coverage where it captures a real failure boundary,
not merely to increase test counts. Respect user-owned manual Editor checks.
If the production workflow remains untested or failing, say so even when the
implementation and helper checks pass.

Update the owning guide when behavior changed and authorization includes it.
Handoff separates implementation, automated checks, workflow verification and
deferred issues. Continue an approved unchanged slice without restarting intake;
do not auto-commit, rewrite unrelated code or widen the task through cleanup.
