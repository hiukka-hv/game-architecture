---
knowledgeType: standard
topics: technology adoption, unity, consumer proof
scope: Unity technology selection and migration
claimState: approved
confidence: high
verifiedAt: 2026-10-14
evidence: existing repository policy referenced by AGENTS; policy classification only, no new technology validation
freshness: policy-bound
invalidatedBy: changed owning source, contracts, versions or contrary observations; reconcile before reuse
---

# Unity Technology Adoption Policy

## Record authority

Metadata classified on 2026-10-14 from the existing repository policy.
Approval of this standard is not evidence that a candidate technology has been
implemented, benchmarked or validated on a device. The bounds below remain
subject to current-source reconciliation when selecting an adapter.

## Purpose

Keep the reusable base current without coupling it prematurely to every new
Unity technology. A technology candidate is adopted only when it improves a
real consumer workflow and its migration boundary is proven.

## Decision

Treat UI Toolkit, DOTS/Entities, Jobs/Burst, rendering-stack changes, Input
System changes, and Addressables upgrades as explicit adoption tracks. Do not
replace a stable adapter merely because a newer Unity option exists.

Foundation owns engine-independent contracts and lifecycle invariants. Each
Unity technology is an adapter behind those contracts. A game chooses the
adapter during composition and keeps its content, styling, policies, and
provider-specific configuration project-owned.

## Adoption Gate

Before adopting or replacing a Unity technology:

1. Name the consumer problem and the measurable benefit.
2. Identify affected packages, assemblies, serialized assets, platform
   settings, and minimum Unity version.
3. Keep dependency direction intact and define a rollback or coexistence
   boundary.
4. Build a consumer proof that customizes or replaces the adapter without
   editing Foundation source.
5. Compile every affected assembly and run focused lifecycle and contract
   tests.
6. For runtime-visible or performance claims, verify a Development Build on a
   target device against a declared frame and allocation budget.
7. Document migration, fresh-project adoption, remaining manual setup, and
   unsupported cases.

Until all relevant evidence exists, record the candidate as a hypothesis or
future adapter rather than an implemented capability.

## Current Boundaries

- **UI:** UGUI is the production adapter. Presentation contracts must not
  expose `UnityEngine.UI` or TMP types. A future UI Toolkit adapter should
  implement the same narrow view and feedback contracts; coexistence is
  preferred until complete screen-level consumer proof exists.
- **DOTS/Entities:** adopt for data-oriented workloads with measured scale,
  not as a blanket replacement for GameObject authoring or application
  lifecycle composition.
- **Jobs/Burst:** use for pure computation with explicit data ownership. Unity
  object access remains on the main thread, and scheduling overhead must be
  measured.
- **Rendering:** isolate render-pipeline assets, shaders, and quality policy
  from engine-independent systems. Migration requires representative device
  and content validation.
- **Input:** keep gameplay intent contracts independent of device/control
  implementations. New Input System maps and generated wrappers remain in the
  Unity adapter or Game content layer.
- **Addressables:** preserve handle ownership, cancellation, and exactly-once
  release semantics across package upgrades. Catalog and profile migration
  must be validated in a fresh-project adoption proof.

## Upgrade Review

Review candidates when upgrading Unity or packages and when a real game
reveals a limitation in the current adapter. Record verified limits after each
module slice. Remove an old adapter only after serialized-content migration,
consumer replacement, runtime behavior, and rollback evidence are complete.
