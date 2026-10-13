---
name: unity-design
description: Choose Unity module or architecture designs and migration plans; not a code review or implementation.
---

# Unity Design

Make the requested design decision, not another generic review. Reuse context
and prior findings; verify only important assumptions whose current evidence is
missing or contradicted. Use [project context](../unity-project-context/SKILL.md)
when discovery is genuinely needed, not as a mandatory preliminary report.

## Establish the constraints

Read repository and applicable nested AGENTS instructions and
[ARCHITECTURE.md](../../../ARCHITECTURE.md). Inspect affected composition,
contracts, configuration and consumers before proposing new ownership.
Distinguish real requirements from possible future work. Existing architecture
is neither automatically correct nor automatically replaceable.

Name the user workflow, invariant, expected growth, runtime/platform constraints
and migration risk that drive this decision. Ask only when a missing choice
materially changes the outcome; otherwise state a bounded assumption. Preserve
deferred gameplay, provider/device gates and other user exclusions.

For module/API design use the shared
[engineering reference](../unity-architecture/references/code-engineering.md).
For genre/template or consumer extension design read the
[genre decision](../../knowledge/genre-template-extension-architecture.md).
For technology replacement read the
[adoption policy](../../knowledge/unity-technology-adoption-policy.md).
These are conditional references, not a checklist to load for every design.

## Choose the smallest justified change

Compare preserving the current structure with meaningful changes when there
is a real choice. Weigh simplicity, correctness, ownership, testability,
developer effort, runtime cost and migration risk. Do not invent three options
for a trivial change or automatically select Clean Architecture, ECS, a new DI
container, an event bus or generic repositories.

For each materially changed owner specify purpose, responsibilities, owned
state/resources, public contract and allowed/forbidden dependencies. Explain
why every new layer, module, service or interface is needed. Prefer direct calls
for explicit result-bearing dependencies; events need independent observers,
clear subscription ownership and no correctness dependency on subscriber order.

Cover relevant lifecycle, cancellation, commit/rollback, errors, configuration
and data compatibility. Keep stable IDs, serialized references and existing
consumers safe. Choose extension points with an actual consumer, not speculative
generality. For broader decisions classify major areas as preserve, improve,
replace or remove; small changes need not produce a full architecture document.

## Deliver a decision and migration boundary

State the chosen approach, rejected trade-offs, affected owners, incremental
steps, acceptance observations and unresolved questions. Include enforceable
dependency/API/config checks where they solve demonstrated risks. A device or
provider gate remains pending until its own evidence exists.

Design approval is not implementation or verification. Do not mutate code,
assets, dependencies, plans or ARCHITECTURE.md merely because a design was
requested. Saving a decision or implementing it follows the shared
[Work Order lifecycle](../unity-architecture/references/work-order-lifecycle.md)
and exact approval rules. If an implementation is already approved and evidence
still holds, apply that decision rather than redesigning it on continuation.
