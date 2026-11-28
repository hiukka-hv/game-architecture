# Architecture

## Status and Authority

Approved target decision: 2026-09-23. This document records the user-approved
architecture and migration direction, not a claim that every rule is already
implemented or verified. The decision followed the full repository review and
focused source verification of lifecycle, composition, GameFlow and IAP.

Use current source and source-bound test evidence to establish implementation
status. The [Foundation checkpoint](.agents/knowledge/foundation-module-verification-checkpoint.md)
and [public API ledger](.agents/knowledge/module-public-api-coverage-ledger.md)
remain the owners of campaign progress and behavioral evidence. This document
does not advance those gates or authorize code changes, Unity work or commits.

Revisit this decision when product requirements, platform constraints, ownership
contracts or consumer evidence materially change. Resolve conflicts explicitly;
do not silently maintain competing architecture rules.

## Decision and Drivers

Evolve the existing modular Unity application. Preserve useful boundaries and
replace inconsistent ownership semantics; do not rewrite the framework.

The real drivers are reusable modules, replaceable Game features, Unity and SDK
lifecycle constraints, maintainable authoring, development speed, testability,
and an Android/iPhone target of 60 FPS. Device performance remains unverified
until representative Development Build measurements support it.

Choose moderate contract and boundary improvements through small migrations.
Isolated fixes alone leave cross-layer failure semantics inconsistent; a deep
assembly/framework restructuring adds migration cost without demonstrated need.
Do not introduce ECS, messaging infrastructure, generic repositories or another
DI framework by default. Multiplayer and distributed-system requirements are
not assumed. Genre packages remain consumer-driven, not mandatory new layers.

## Responsibilities

These are responsibility boundaries, not instructions to create more assemblies.

- **Core:** composition, engine-independent contracts and application lifetime.
  Owns the application service scope, not Unity objects or product rules.
- **Reusable modules:** independent capability contracts and behavior. Save owns
  persistence mechanics, Scene owns scene operations, Resource owns asset handles,
  and IAP owns purchase processing mechanics rather than product rewards.
- **Unity/provider adapters:** Unity objects, SDK callbacks, provider operations
  and resource handles behind the owning capability contracts.
- **GameFlow:** startup phases, step execution, progress and failure policy.
  Step prerequisites and service scopes must be explicit.
- **Game:** final composition, application routes, feature state, product policy,
  presentation and content. Scene mechanics must not absorb product route policy.
- **Editor:** authoring interaction, draft state and Undo-aware workflows. Keep
  workflow logic with its capability owner rather than accumulating it in windows.
- **Tools:** deterministic source, asset, package and evidence validation.
  Inventory and test-reference discovery are not behavioral proof.

Keep existing capability boundaries such as Audio, Input, Localization, Privacy,
Analytics, Advertising, RemoteConfig, LocalNotifications and Presentation. Do not
merge them into a generic manager or create a replacement service for every class.

## Dependencies

In this diagram arrows mean consumer references dependency:

```text
Game composition -> Game features / application shell / GameFlow
Game composition -> selected modules and provider implementations
Game features    -> declared capability APIs and narrow Game-owned contracts
Unity adapters   -> owning domain contracts -> Core
Unity adapters   -> Unity / Addressables / provider SDK
Editor           -> owning authoring model and validation
```

- Core must not reference Unity, provider SDKs or Game.
- Domain modules must not reference Unity, provider SDKs or Game.
- Adapters depend on the contracts they implement; reusable code never depends
  on Game. Runtime must not depend on Editor.
- Module-to-module dependencies must use declared API edges, not implementation
  internals. Assembly and feature dependency graphs must remain acyclic.
- Composition may select implementations. Features may use declared contracts,
  not another feature's mutable state or internal implementation.
- Keep existing Game assemblies until isolation, packaging, platform or test
  requirements justify a split. Enforce feature boundaries semantically first.

The low-to-high ordering in AGENTS.md describes layering; it does not authorize
lower layers to reference higher ones. Optional genre ownership and consumer
proof follow the [genre decision](.agents/knowledge/genre-template-extension-architecture.md).

## Communication, State and Data

Prefer direct calls for operations that need a result. Events describe committed
facts for independent observers; subscriber order must not determine correctness.
Subscriptions have an owner and a teardown path. Provider adapters contain late
callbacks and turn them into explicit operation results or state changes.

Each mutable state and resource has one authoritative owner. Expose snapshots and
operations rather than mutable implementation state. Do not introduce global
service locators or mutable business singletons. Configuration assets are
authoring data, not implicit runtime state. Scriptable runtime variables retain
session isolation and do not become authoritative economy or entitlement storage.

Features own their save schema, migration and data meaning; Save owns storage and
integrity mechanics. Paid production entitlements require verified store/backend
proof under an explicit product policy. Local persistence supports cache/recovery
and is not payment proof. Fulfillment is idempotent and processor-owned, never a
UI callback. Verification failure must not silently become verified fulfillment.
Backend implementation and existing-entitlement migration require separate scope.

## PlayerProgress Ownership Refinement — 2026-09-30

Approved ownership direction: ordinary client-owned player progress
uses one profile-scoped runtime owner and typed section registration, not one
handwritten binding per DTO or independently cached feature repository. Features
retain schemas, validation/migration and business rules; the common owner provides
transactions, revisions and coherent snapshot replacement. A persisted checkpoint
is historical state, not a second live owner. Never expose mutable owned data.

Gameplay, save/load and Diagnostics use the same mutation boundary. Keep device
settings, remote config, Unity objects, SDK state and verified/server-owned
entitlements under their existing authorities. Bespoke adapters are exceptions for
real external state, not the default data-extension mechanism. Avoid a global
singleton or a progress manager containing every feature's behavior.

An ordinary new section must not require source changes in save/sync/Diagnostics
infrastructure. Prove this with two independent test consumers and a real migrated
feature before accepting the extension model. The inactive mission binding's
passing tests do not establish this architecture. The scoped decision, migration
sequence and enforcement gates live in
[PlayerProgressPlan](Documentation/History/PlayerProgressPlan.md#21-ownership-and-extensibility-correction-2026-09-30).

The original September 30 implementation-pending label is historical. Use the
[plan's current reading guide](Documentation/History/PlayerProgressPlan.md) and the
module's operational README for implementation/setup status, and the API ledger
for verified scope. This decision does not declare all migration, cloud/provider,
consumer or device gates complete. Documentation reconciliation on 2026-10-14
does not add runtime evidence or change the ownership rules above.

## Lifecycle, Async and Ownership

Validate composition before execution. Application registration is immutable
after build. Initialize by dependency and stop in reverse dependency order, not
incidental resolution or Inspector order. Publish scene services only when their
scope is ready. Roll back only work actually acquired or initialized.

Distinguish three cleanup outcomes:

1. Completed: the owned resource has been released.
2. Pending and retry-safe: retain ownership and retry only the operation whose
   contract permits it.
3. Terminal failure: record the failure without blindly repeating disposal.

Do not clear pending ownership after logging an error. Do not retry an entire
shutdown merely to retry one release. Final synchronous disposal must not replace
async shutdown or run while owned operations are active. Scene-unloaded success
must remain distinguishable from participant-cleanup failure.

Caller cancellation controls a request or wait; owner cancellation controls its
lifetime. After ownership commits, caller cancellation must not abandon cleanup.
A timeout requests cancellation; it cannot forcibly terminate a provider. Prevent
invalid late commits, observe remaining cleanup, and do not overlap a retry with
an attempt whose safety is unresolved. Keep Task in domain and UniTask in Unity
code where appropriate; do not migrate async types solely for visual uniformity.

Unity object access stays on the main thread. Do not synchronously wait on it.
Maintain a valid visual owner until the next screen is ready and handoff commits.
Persist critical data at its business commit point; OS termination does not
guarantee shutdown or OnApplicationQuit will run.

## Errors and Configuration

Use explicit outcomes for expected failures and exceptions for invalid state.
Preserve cancellation semantics. Aggregate cleanup errors without hiding pending
ownership. Never log a failure and silently claim complete success. Do not add a
universal Result wrapper where existing capability outcomes are sufficient.

Classify startup capabilities as required before entry, optional/degradable or
deferred. Provider initialization does not automatically belong on the critical
path. Optional failure must remain visible as unavailable or deferred behavior.

Keep framework defaults, product configuration, environment/provider settings and
runtime state distinct. Validate static config during authoring/build and dynamic
prerequisites before side effects. Replace implicit shared-service fallback with
explicit scope resolution. Remote values must be validated before publication.
Fallbacks must be deliberate and safe. Keep server secrets out of client assets.

## Abstraction and Feature Policy

Keep existing DI at composition boundaries. Service lookup is limited to
composition, Unity binders and flow boundaries with declared prerequisites.
Ordinary logic receives narrow dependencies directly.

Add an interface, module, service or wrapper only for a demonstrated ownership,
provider, platform, consumer, variation or test boundary. Prefer local concrete
code when no such boundary exists. Do not add a generic event bus or workflow
dependency engine. A folder alone does not justify an assembly or interface.

Features declare ownership, consumers, dependency edges and lifecycle contracts.
Use Configure, Replace, ordered Add or Decorate only where the extension is needed.
Keep product rules in Game. Promote reusable genre behavior only with consumer
proof; do not move gameplay into Foundation in anticipation of future games.

## Validation and Enforcement Targets

The following are required enforcement targets, not a claim that all gates exist:

- Semantic checks for forbidden layer references, feature-internal access and
  service lookup outside approved composition boundaries.
- Fresh assembly/feature cycle checks, config validation, Unity GUID/reference
  checks and evidence freshness checks.
- Rules against blocking Unity-thread waits and unowned async work; event/Unity
  bridges must contain and report failures.
- Contract and integration tests for failed cleanup, retry-safe release, late
  callbacks, cancellation after commit and repeated lifecycle operations.
- Production build validation for provider mode and purchase-verification policy.
- Fresh consumer proof for package reuse and representative device measurements
  for performance. Compilation does not prove interaction or 60 FPS.

Use existing tooling first. Baseline known violations explicitly and prevent new
ones; do not hide them behind blanket suppressions. Run fast architecture/compile/
focused-test gates on changes, broader lifecycle/consumer gates during integration,
and store/platform/device gates for release. An unavailable gate remains pending.
Keep Editor caret, selection, Undo and layout checks on the actual interaction
host; helper tests cannot replace those observations.

## Incremental Migration and Deprecation

No phase is marked complete by this document. Start with P0; each slice requires
its own exact approved changes and acceptance evidence.

| Phase | Scope | Acceptance boundary |
| --- | --- | --- |
| P0 | Ownership, cleanup, Addressables and purchase verification | Cross-owner fault tests; no leaks/double release |
| P1 | Owner/API boundaries and startup prerequisite classification | Missing prerequisites fail before side effects |
| P2 | Remove scope fallback and harmful dependency edges | Semantic checks prevent recurrence |
| P3 | Consolidate duplication and separate Editor workflows | Workflow and actual interaction checks |
| P4 | Normalize remaining lifecycle/cancellation/public API contracts | Contract evidence reconciled with API ledger |
| P5 | Complete CI, analyzers, config and evidence enforcement | Deliberate violations are rejected by gates |
| P6 | Optional assembly splits, genres and measured optimizations | Concrete consumer or performance benefit |

Add regression protection in every phase; do not wait for P5 to begin checking.
Do not combine P0 with mass folder, namespace or assembly changes. Preserve Unity
GUIDs, serialized references and save compatibility. Runtime, provider, device and
gameplay work are not authorized by approval of this document.

Every deprecated API or compatibility shim needs known consumers, a replacement
and a removal milestone. Do not add new features to shims. Remove them after
consumer migration and validation; do not retain permanent migration wrappers.
Update canonical rules with approved implementation changes rather than creating
parallel, conflicting guidance.
