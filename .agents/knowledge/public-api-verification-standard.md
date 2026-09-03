---
knowledgeType: standard
topics: public api, verification, module completion, evidence
scope: unity architect modules and game application shell
claimState: approved
confidence: high
verifiedAt: 2026-09-03
evidence: repository module-completion policy and the canonical coverage ledger workflow
freshness: policy-bound
invalidatedBy: an approved public api evidence or module-completion policy change
---

# Public API Verification Standard

## Purpose

Use this standard to decide whether a reusable Unity Architect module is
actually verified. It protects the boundary between an API that merely exists
and an API whose behavior, failure modes, lifecycle, and adoption path are
supported by evidence.

## Scope

Inventory project-authored public members in Foundation, reusable modules,
GameFlow, genre packages, and the Game application shell. Include intentional
protected extension points and Unity-facing public callbacks that consumers
invoke. Exclude generated code, vendor SDK surfaces, compiler-generated
members, and inherited framework APIs that the project does not own.

Identify an API entry by assembly, fully qualified type, and stable member
signature. When overloads have different behavior or ownership, record them as
separate entries. A passive property or immutable data member still needs an
evidence classification, but it may be covered through the contract that owns
the snapshot or value object instead of a trivial one-assertion test.

## Progressive Verification and Delivery

Public-API verification is a module-completion gate, not a prerequisite for
using the module in a real Game-owned feature. A bounded readiness audit may
declare a module eligible for integration after checking its responsibility and
API naming, ownership, dependency direction, lifecycle blockers, minimum setup,
and compilation. This eligibility does not change the module's ledger status.

Build evidence progressively from real consumer flows. Map existing evidence
first, then add the smallest missing test when a feature exercises a meaningful
contract, exposes a defect, changes a public signature, or crosses a lifecycle,
cancellation, resource-ownership, provider, or integration boundary. Do not
delay useful feature work to create isolated tests for trivial accessors,
registration presence, or implementation branches that carry no independent
behavioral risk.

A module remains `Inventory Pending` or `Evidence Mapping` until its owned
surface is reconciled. It becomes `Runtime Verified` only after every applicable
local evidence obligation below is satisfied. Tests are the safety net for the
product and reusable contracts; they are not the product itself.

## Evidence Classes

Map every inventoried API to at least one proportionate evidence class:

- **Contract** -- engine-independent behavior, validation, result semantics,
  and deterministic state transitions.
- **Lifecycle** -- initialization, repeated initialization, cancellation,
  failure cleanup, shutdown, repeated shutdown, and disposal.
- **Unity integration** -- MonoBehaviour, scene, Unity object, main-thread,
  serialization, Addressables, input, rendering, or timing behavior.
- **Editor authoring** -- asset creation, discovery, validation, Undo,
  idempotence, and Play Mode safety.
- **Provider simulation** -- the Unity Architect adapter against a fake,
  disabled, or sandbox provider boundary.
- **Device or external checkpoint** -- store, advertising, notification,
  privacy, network, platform, or SDK behavior that local automation cannot
  establish.
- **Owning-contract evidence** -- passive immutable data or simple accessors
  observed through the tested behavior that creates and consumes them.

Compilation is compatibility evidence only. Registration or discovery proves
availability only. Line and branch coverage percentages are supplemental and
never replace the member-to-evidence mapping.

## Required Paths

For each behavioral API, cover the applicable paths rather than only the happy
path:

- valid input and invalid input before observable mutation;
- first and repeated initialization;
- cancellation before and after ownership changes;
- expected operational failure, exceptional failure, and retry;
- shutdown, repeated shutdown, and repeated disposal;
- missing optional configuration and missing required configuration;
- resource or Addressable release exactly once;
- thread ownership and Unity main-thread boundaries;
- fresh-project minimum setup and actionable first-use failure messages.

One test may cover several related members when it proves one cohesive
contract. Do not create tests that only mirror implementation statements to
inflate a metric.

## Status Rules

Use these statuses in the coverage ledger:

- **Inventory Pending** -- the module's owned public surface has not been
  reconciled member by member.
- **Evidence Mapping** -- the surface is inventoried, but one or more required
  evidence paths are missing or still running.
- **Runtime Verified** -- all locally verifiable public contracts and required
  lifecycle/integration paths pass, with no external checkpoint outstanding.
- **Integration Complete / Device Pending** -- local contracts and adapter
  boundaries pass, but an explicitly listed sandbox, external-console, or
  target-device checkpoint remains.
- **Not Covered** -- a known API has no acceptable evidence. Record the gap and
  do not call the module complete.

Never promote a module based on a stale test result. Link evidence to the test
fixture, validation artifact, or dated manual checkpoint that established it.

## Working Procedure

For each bounded module slice:

1. Identify the real consumer flow or module-completion decision being made.
2. Inventory the owned public surface touched by that decision and any changed
   intentional extension points.
3. Classify passive members and behavioral contracts.
4. Map existing consumer, contract, lifecycle, Unity, Editor, and provider
   evidence before creating tests.
5. Add the smallest missing evidence required by the current risk; defer
   unrelated member reconciliation without promoting the module's status.
6. Compile every affected assembly and run focused tests against the current
   imported source.
7. Run Play Mode or device validation only where static or Edit Mode evidence
   is insufficient.
8. Update the module row in the canonical coverage ledger with verified scope,
   remaining limits, and evidence paths.
9. When a public signature is added, removed, or changed, reconcile the ledger
   in the same approved slice or leave the module explicitly incomplete.

## Bounded Snapshot Queries

Do not load the complete inventory or evidence-candidate snapshots into model
context. Query their owning deterministic tool with at least one selector:

```powershell
dotnet run --project Tools/UnityArchitect.PublicApi -- --query --owner Audio
dotnet run --project Tools/UnityArchitect.PublicApi -- `
  --query --assembly UnityArchitect.Systems.Audio --member Initialize --limit 10
```

Use `--id` for one stable API identity; otherwise filter by `--owner`,
`--assembly`, `--type`, `--member`, or `--readiness`. Keep the smallest useful
limit. Query output is navigation evidence: reconcile the returned candidates
with current source and the canonical ledger before changing a verification
status.

## Bounded Coverage Ledger Queries

Do not load the complete coverage ledger when selecting or resuming one module.
Start with aggregate metadata or a selector-bounded module list:

```powershell
python .agents/skills/unity-architecture/scripts/query_coverage_ledger.py `
  summary --compact
python .agents/skills/unity-architecture/scripts/query_coverage_ledger.py `
  list --module Presentation --compact
```

The list result returns status, section, line boundaries, and evidence-topic
labels without embedding the evidence body. Request one exact module and one
item selector only after those labels identify the required detail:

```powershell
python .agents/skills/unity-architecture/scripts/query_coverage_ledger.py `
  detail --module Presentation --item Gap --limit 3 --compact
```

The query is read-only, includes the ledger SHA-256 fingerprint, and enforces
hard result and character limits. Treat its output as bounded navigation and
verification context. Edit the canonical ledger only through an approved
module-reconciliation slice, never through the query tool.

## Boundaries

This process verifies Unity Architect APIs, not every member of a third-party
SDK. Provider modules verify their own adapter contract locally and list the
external SDK or device checkpoint separately. Performance remains a target or
hypothesis until a Development Build on a target device supplies measurements.
