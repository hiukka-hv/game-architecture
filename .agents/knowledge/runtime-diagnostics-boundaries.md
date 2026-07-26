# Runtime diagnostics boundaries

## Context

The runtime debug hub is an optional, mobile-facing diagnostic surface. Its
values are supplied by live delegates and can fail when a scoped service is
missing, disposed, or temporarily unavailable.

## Verified project facts

- Search, rendering, and snapshot copy can all evaluate live debug values.
- Debug providers are registered in application composition, while the
  `UnityRuntimeDebugHost` owns the on-device UI and refresh loop.
- Release builds can disable the runtime debug surface through
  `RuntimeDebugConfig`.

## Reusable rules

- Route every read of a live diagnostic value through the same fault boundary.
  Cache an actionable error string for the refresh interval instead of letting
  one provider break the complete debug UI.
- When runtime diagnostics are disabled, do not create the host, pages,
  provider instances, cancellation source, or refresh loop.
- Treat page controls as an immutable snapshot and reject null controls during
  page construction.
- Prefer one aggregate status per architectural layer over one row per
  registered service. Include a short list of failures and cap its length for
  phone layouts.
- Diagnostics may observe failure, but they must not become required for normal
  application startup.

## Boundaries

- Resolving a service through a general `IServiceProvider` can instantiate a
  lazy singleton. A health page should only probe services that application
  composition already expects to exist.
- Error text is diagnostic data and may change between refreshes; it is not a
  stable machine-readable health contract.
- UI layout and touch behavior still require Play Mode or device validation.

## Validation evidence

The Core diagnostics contract, Unity runtime host, and Game health provider
compiled with all dependent assemblies through `UnityArchitect.Game` and zero
errors. Play Mode and device validation remain deferred.
