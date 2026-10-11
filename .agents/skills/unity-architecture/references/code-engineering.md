# C# Engineering Gate

Read this reference for non-trivial C# implementation, assembly-definition
changes, public or protected API changes, serialized migrations, provider or
platform adapters, and refactoring or cleanup. Skip it for documentation,
configuration-only work, and isolated mechanical edits whose behavior and
ownership are already established.

This gate specializes the existing Work Order. It does not create a second
architecture owner, expand an approved change list, or turn compilation into
behavioral proof.

## Classify the Change

Identify every applicable shape before authoring:

- **Internal implementation** — behavior changes without a consumer-visible
  contract or serialization change.
- **Public contract** — a public or protected type, member, result, event,
  extension point, or externally consumed identifier changes.
- **Serialization** — a serialized field, asset schema, runtime identifier,
  GUID-backed reference, or persisted value changes.
- **Assembly or package** — an `.asmdef`, assembly reference, package
  dependency, define constraint, or conditional compilation boundary changes.
- **Provider or platform** — an SDK adapter, native boundary, main-thread rule,
  Android/iOS behavior, or external configuration changes.
- **Refactor or cleanup** — a type, member, file, registration, compatibility
  path, or dependency is moved, replaced, or removed.
- **Runtime hot path** — per-frame, repeated UI, pooling, allocation-sensitive,
  loading, or visibly timed behavior changes.

If a discovered change has another shape, stop and expand the Work Order before
mutation. Do not hide an API, migration, platform, or performance change inside
an internal implementation label.

## Decide Before Authoring

Use current source, direct consumers, the nearest assembly boundary, and the
canonical authoring conventions to establish:

- the owning layer, module, namespace, and assembly;
- the smallest required API surface and whether an interface or extension point
  represents a real ownership or replacement boundary;
- initialization, repeated initialization, cancellation, failure cleanup,
  shutdown, repeated shutdown, and disposal responsibilities;
- thread ownership and every Unity-object access boundary;
- compatibility obligations for consumers, serialized assets, persistent data,
  runtime identifiers, and provider configuration;
- which evidence can be static, which needs focused tests, and which must remain
  a Unity, provider, performance, or device checkpoint.

Prefer a small complete change with one clear owner. Do not add abstractions,
fallbacks, global lookups, configuration fields, Editor tools, or compatibility
layers without a demonstrated consumer or migration need.

## Apply Proportionate Evidence

Always inspect the exact diff and compile every affected assembly. Add the
following obligations only when their change shape applies:

- **Internal implementation:** existing contract and regression tests for
  changed observable behavior.
- **Public contract:** current consumers, public API inventory, coverage
  ledger, compatibility decision, and contract evidence.
- **Serialization:** existing asset and scene consumers, supported rename or
  migration path, identifier compatibility, and import evidence.
- **Assembly or package:** dependency-direction review, affected dependents,
  sequential compilation, and platform or define compatibility.
- **Provider or platform:** stable provider contract, local simulation,
  explicit external setup, and retained device checkpoint.
- **Refactor or cleanup:** bounded symbol, registration, asset, and reflection
  lookup; replacement proof; compilation of consumers.
- **Runtime hot path:** allocation and frame-budget hypothesis until
  target-device profiling verifies the claim.

Use `rg` for bounded symbol and registration discovery. Search serialized and
reflection-driven consumers through the appropriate asset, manifest, catalog,
or architecture evidence instead of assuming a text search proves absence.

Tests prove observable contracts, failure boundaries, and lifecycle. Do not add
tests that merely reproduce implementation statements or exercise passive
accessors without independent risk. Run only affected fixtures during the
slice; retain Play Mode and device work for behavior static or Edit Mode
evidence cannot establish.

## Review the Result

Before completion, confirm that:

- dependency direction and assembly ownership remain valid;
- the change does not rely on hierarchy, Inspector, registration, or callback
  order unless that order is an explicit contract;
- hard-coded values are classified under the authoring standard's Configuration
  Values and References rules; policy values have an owner and technical constants
  are not exposed as arbitrary settings;
- references to existing config/catalog entries use scoped selectors where possible;
  missing/duplicate IDs, parent changes and provider/platform extension do not rely
  on duplicated lists, silent fallback or manual retyping;
- invalid input is rejected before observable mutation;
- cancellation and failure cannot leak or double-release ownership;
- optional configuration preserves a useful compatible default where safe;
- public and serialized compatibility is either preserved or covered by the
  approved migration;
- deleted or replaced code has bounded consumer and registration evidence;
- warnings, failed tests, stale imports, missing metadata, and unresolved
  checkpoints remain visible rather than being reported as success.

Static analysis, formatting, compilation, coverage, and generated manifests are
supporting evidence. Codex retains semantic review, and runtime, provider,
performance, or device claims require their owning validation boundary.
