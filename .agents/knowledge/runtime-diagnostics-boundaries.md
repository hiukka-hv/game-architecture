---
knowledgeType: project-fact
topics: runtime diagnostics, dev qa workflows, save inspection, remote config overrides, logs
scope: project runtime diagnostics composition and controls
claimState: mixed
confidence: medium
verifiedAt: 2026-09-24
evidence: current-source Unity request 5e62e018f1c54d3a8309ec8e1dd51c0f passed 27 focused tests; device workflows remain pending
freshness: source-bound
invalidatedBy: changed providers, host controls, service ownership, or contrary device workflow evidence
---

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
- Empty groups remain visible but disabled until a provider exists. The current
  Dev/QA slice registers Data and Logs providers; registration does not
  establish successful interaction on a device.
- The group bar adapts from four columns to two and then one while preserving
  the 56-logical-pixel touch target. Geometry tests prove the calculation, not
  visible rendering, safe-area behavior, keyboard behavior, or physical touch.
- UI layout and touch behavior still require Play Mode or device validation.

## Validation evidence

### Dev/QA source and automated gate (2026-09-24)

The user approved useful Data/Logs workflows and removal of redundant module
controls. Source now supplies save-key inspection, owner-mediated settings
field edits, session Remote Config overrides, and bounded startup log capture.
Settings and Localization providers remain on disk but are no longer composed.
Time uses button presets; Scene and Audio are read-only. Unknown save schemas
and purchase entitlements remain read-only rather than bypassing their owners.

CLI compilation of Game tests (including their runtime dependency graph) and
Remote Config tests succeeded with zero errors/warnings. A temporary external
MSBuild include target was needed because generated project files omitted
three new source files: IRemoteConfigOverrides, ISaveInspection, and
RemoteConfigDebugPageProvider. This is source compatibility evidence only,
not successful Unity import or executed tests. No generated project was edited.

Unity requests through `f2f73925a8944f2399271c2a054549bb` failed with two
missing-interface compiler diagnostics and zero executed tests. Its response
files omitted the new interface files despite targeted source/assembly import.
The reason that import omitted them remains unresolved. The user handled
Editor recovery and then reported it ready. All three new files subsequently
appeared in their owning generated projects without editing those projects.
Do not generalize an unverified cause or repeat the earlier unchanged imports.

Fresh Unity request `5e62e018f1c54d3a8309ec8e1dd51c0f` bound source hash
`56943e86163dcf4359affb8d4bcb0ebb1b6e282d846e31ab931132187cfc8ac2`,
compiled with zero errors/warnings, and passed 27/27 focused NUnit contract
cases with no skipped or inconclusive cases. The two fixtures are
`Game.Debugging.Tests.UnityRuntimeDebugHostTests` and
`UnityArchitect.Systems.RemoteConfig.Tests.RemoteConfigServiceTests`.
New cases cover bounded/redacted logs, immutable action rows, valid/corrupt
envelope previews, override persistence across fetch without cache pollution,
clear-to-base behavior, and invalid/canceled override rejection.

Refreshed architecture manifest SHA-256
`7287a8397fb6156f4bb8e804288c5d9f8544cae4196bf0f3e175ecb146a35938`
passed Doctor 9/9 and evaluation 6/6. Automation request/active files and
architecture request/import markers were absent after completion.

The implementation/automated phase can be committed; the full Diagnostics
module is not declared complete. Next gate: user-visible Data/Logs interaction,
settings Apply/autosave/reload, Remote Config runtime-consumer behavior, startup
capture, and phone keyboard/touch/performance evidence. Storage enumeration and
owner-mediated Save edits have compilation/source review but no dedicated
end-to-end runtime fixture in this slice.

Diff hygiene and all nine new meta/GUID checks passed. The bounded authoring
validator still reports the existing `DebugPage.cs` primary-type mismatch and
legacy multi-type files (`DebugPage.cs`, `IGameSettingsPersistence.cs`, and
`RemoteConfigServiceTests.cs`); no new-file naming or formatting issue remains.
Those existing structures were retained rather than expanding this slice into
a file-layout migration. Preserve unrelated user/Editor changes, including
Addressable settings, during eventual staging.

## Hypotheses

- The revised layout should be easier to use on a phone. It still needs visible
  touch, text selection, keyboard, narrow safe-area, and scrolling checks.
- Refresh-bounded snapshots should reduce rendering work. No Android/iPhone
  frame-time or allocation measurement has been taken for this slice.

## Historical grouping gate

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
