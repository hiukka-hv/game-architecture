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
- The host exposes four stable workflow groups: Overview, Modules, Data, and
  Logs. Providers opt into a group through `IDebugPageGroupProvider`; an
  existing provider that implements only `IDebugPageProvider` remains valid
  and belongs to Modules.
- Group membership, sort order, and group ranges are resolved once by the
  registry. Switching groups or searching a group does not construct inactive
  pages; page construction remains lazy and cached.

## Reusable rules

- Route every read of a live diagnostic value through the same fault boundary.
  Cache an actionable error string for the refresh interval instead of letting
  one provider break the complete debug UI.
- When runtime diagnostics are disabled, do not create the host, pages,
  provider instances, cancellation source, or refresh loop.
- Treat page controls as an immutable snapshot and reject null controls during
  page construction.
- Keep group membership optional and backward compatible. Reject unknown group
  values during registry construction instead of letting navigation fail
  later.
- Keep the host independent of module-specific runtime APIs. A module that
  needs live state or test controls supplies a Game-owned provider or adapter;
  the generic host and Core diagnostic contracts know only pages, controls,
  groups, and their lifecycle.
- Keep the top-level group count fixed and small. Add a page to an existing
  workflow group before proposing another top-level destination.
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
- Empty groups remain visible but disabled until a provider exists. Data and
  Logs are extension destinations, not claims that mutable data or log tooling
  already exists.
- The group bar adapts from four columns to two and then one while preserving
  the 56-logical-pixel touch target. Geometry tests prove the calculation, not
  visible rendering, safe-area behavior, keyboard behavior, or physical touch.
- UI layout and touch behavior still require Play Mode or device validation.

## Validation evidence

At source hash
`17ebdb22e2fceab92b4530f8144ce01cbbde5e43f202abe0421e2aa209e6253a`,
Unity compiled the current Core contract, Diagnostics host, Game providers,
and Game tests with zero errors and warnings. Focused NUnit contract request
`4b378ed0c3cf4abeb62fa3716e3e708e` passed 13/13 registry, grouping,
navigation, layout, lifecycle, and failure-containment cases. Refreshed
architecture manifest hash
`54bc7d54316dbfc8172fca81674492f133b541c78de55f37f771f57894547765`
passed Architecture Doctor 9/9 and evaluation 6/6. Visible Play Mode and
Android/iPhone device validation remain deferred.
