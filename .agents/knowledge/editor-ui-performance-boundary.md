# Editor UI Performance Boundary

## Problem and evidence

Unity IMGUI methods such as `OnGUI` and `OnInspectorGUI` can run repeatedly for
layout, repaint, mouse, and editor events. A Privacy Manager regression placed
`AssetDatabase.FindAssets` and full-scene `AssetDatabase.GetDependencies`
queries behind several drawing sections. One visible repaint could therefore
scan every project scene multiple times, producing sustained memory growth,
frequent Asset GC, and an editor window that felt frozen even though no
exception was logged.

## Invariant

Editor rendering must consume an already-computed snapshot. Do not perform a
project-wide asset search, dependency walk, file-system scan, package query, or
other unbounded discovery operation from a repaint path.

## Reusable procedure

1. Discover expensive project state when the window opens, after an explicit
   Refresh action, or after a relevant Unity event such as
   `EditorApplication.projectChanged`.
2. Prefer the narrowest authoritative invalidation event. For Addressables,
   use `AddressableAssetSettings.OnModificationGlobal`; for package state, use
   `Events.registeredPackages`. Reserve `projectChanged` for state that has no
   narrower owner and debounce event bursts through one `delayCall`.
3. Cache results by the stable identity actually queried, normally asset path,
   GUID, provider type, or a project-state generation.
4. Cache a resolved `null` result explicitly when an absent asset is a valid
   lookup result. Otherwise the Editor repeats the same failed search on every
   repaint.
5. Invalidate the cache before scheduling synchronization so the next snapshot
   observes the changed project.
6. Keep `OnGUI` and nested custom inspectors limited to cached reads,
   `SerializedObject` drawing, and bounded validation.
7. Refresh a selected-type lookup only when that selection changes instead of
   calling `AssetDatabase.FindAssets` on every GUI event.
8. Cache immutable type discovery such as `TypeCache` results, but continue to
   evaluate virtual or instance-dependent capability methods against the
   selected provider. Do not turn an instance policy into a type-wide fact.
9. Recompute deep dirty-state comparisons only after a real GUI mutation or an
   explicit operation, not after Layout and Repaint events.
10. Subscribe and unsubscribe window-owned editor events symmetrically in
   `OnEnable` and `OnDisable`.
11. Include Undo, hierarchy, play-mode, or provider-selection invalidation when
   those paths can change the cached answer without changing project assets.
12. Add a focused test proving repeated reads reuse the cache and explicit
   invalidation causes exactly one new discovery pass.

## Failure modes and boundaries

- A cache without invalidation hides newly created, removed, or re-referenced
  assets.
- Invalidating after synchronization can apply stale provider state once.
- Caching mutable arrays or objects requires callers to treat snapshots as
  read-only or receive defensive copies.
- `projectChanged` is too broad for package refresh and may be too late for an
  Addressables Inspector edit. A generic event should not replace a more
  authoritative owner event merely because it is convenient.
- Debouncing must coalesce work, not drop it. Remove a pending `delayCall` when
  the owning window closes and perform the final refresh once when it runs.
- Lightweight validation may remain in repaint paths only when it does not
  search the project, touch external services, or allocate in proportion to
  project size.
- Compilation proves API correctness, not a responsive window. Reopen and
  interact with the affected editor UI while observing CPU, memory, and log GC
  behavior before declaring the regression resolved.

## Project-specific assumptions

The current Privacy workflow treats scene references as the source of truth
for the Primary CMP, so scene dependency discovery remains necessary. The
general rule is to make such discovery event-driven and cached; other projects
may use a registry asset and avoid scene scanning entirely.

An audit of Audio, Scene, Settings, UI Navigation, Localization, Package Setup,
and Advertising removed project scans, package lists, deep comparisons, and
type discovery from repaint paths. The affected Editor assemblies compiled in
Unity with no C# errors. Interactive responsiveness still requires a manual UI
pass because compilation does not measure repaint cost.

The Audio address drawer now reads only an event-refreshed catalog snapshot
from `OnGUI` and `GetPropertyHeight`. Opening the picker is the explicit action
that may synchronously refresh a missing snapshot; search then filters the
captured entries without further Addressables discovery. Project and
Addressables modification events coalesce refresh through `delayCall`.
Focused Edit Mode evidence verifies repeated reads reuse one discovery result
and explicit invalidation produces exactly one new discovery pass. Visual
focus, scrolling, and large-catalog interaction remain a manual Editor check.
