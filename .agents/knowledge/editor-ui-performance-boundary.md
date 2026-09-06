---
knowledgeType: standard
topics: unity editor, imgui, repaint, caching, allocations, responsiveness
scope: unity architect module-owned editor surfaces
claimState: approved
confidence: high
verifiedAt: 2026-09-04
evidence: repository repaint-path audit, shared Editor UI contract, and focused cache fixtures
freshness: policy-bound
invalidatedBy: an approved Editor performance policy or Unity IMGUI lifecycle change
---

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
other unbounded discovery operation from a repaint path. After warmup, a stable
repaint or list scroll must not allocate from project-owned per-row styles,
contents, layout-option arrays, sorting, filtering, or validation.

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
13. Cache immutable `GUIStyle`, reusable `GUIContent`, and fixed
    `GUILayoutOption` instances. Do not construct a style or compose an
    avoidable display string once per visible row and repaint. Content that can
    change retains one mutable, owner-scoped buffer or is rebuilt only with its
    snapshot.
14. Keep search results behind source identity, source version, and normalized
    query identity. Repeated reads of the same tuple reuse one filtered index
    snapshot; a changed or explicitly invalidated tuple rebuilds exactly once.
15. Keep responsive geometry pure and allocation-free. Exercise shared list
    and property layouts at `240`, `280`, `320`, `480`, `680`, and `780`
    pixels so a performance fix cannot trade discovery cost for overlapping or
    unreachable UI.
16. Cache validation reports whose inputs span a collection. Do not run a full
    pipeline analysis for every displayed element or compute an element's usage
    by rescanning the same collection once per row.
17. Treat delayed and asynchronous Editor results as owned snapshots. Capture
    the operation generation plus every semantic input that can change the
    answer (asset/config identity, document revision, selected ID, source
    locale/value, and credential identity where relevant). Apply the result
    only when all captured inputs still match. A stale callback must not clear
    the pending marker owned by a newer generation.

## Responsiveness acceptance

Run source-level contract tests first: geometry stays within bounds without
overlap, stable search identities do not rebuild, invalidation rebuilds once,
and warmed pure geometry allocates zero managed bytes. These tests protect the
shared mechanism but do not establish that Unity's complete IMGUI event loop is
smooth.

Before reporting an affected window as responsive, reopen it with a
representative large catalog and interact at the shared width matrix. Observe
Layout, Repaint, scrolling, selection, search, and foldout activity in the
Unity Profiler. Confirm that project code performs no discovery in those
events, emits no steady-state per-row managed allocations after warmup, and
does not produce a visible input or repaint stall. Report Unity/IMGUI framework
cost separately from project-owned work; compilation is not performance
evidence.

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
- A cached filter over a mutable collection still needs an explicit version or
  invalidation when contents change without replacing the collection object.
- Zero allocation in a pure geometry fixture does not prove that a caller is
  allocation-free; callers may still allocate labels, tooltips, summaries, or
  serialized snapshots before invoking the shared helper.
- Compilation proves API correctness, not a responsive window. Reopen and
  interact with the affected editor UI while observing CPU, memory, and log GC
  behavior before declaring the regression resolved.

## Project-specific assumptions

The current Privacy workflow treats scene references as the source of truth
for the Primary CMP, so scene dependency discovery remains necessary. The
general rule is to make such discovery event-driven and cached; other projects
may use a registry asset and avoid scene scanning entirely.

The repository audit tracks Audio, Scene, Settings, UI Navigation,
Localization, Package Setup, Privacy, and Advertising repaint paths. A surface
is not considered repaired merely because another surface in the same module
uses the shared cache. Current-source verification must show that each claimed
window no longer performs project scans, package parsing, collection-wide
validation, or per-row type discovery from Layout/Repaint. Interactive
responsiveness still requires a manual Profiler pass because compilation does
not measure repaint cost.

The Audio address drawer now reads only an event-refreshed catalog snapshot
from `OnGUI` and `GetPropertyHeight`. Opening the picker is the explicit action
that may synchronously refresh a missing snapshot; search then filters the
captured entries without further Addressables discovery. Project and
Addressables modification events coalesce refresh through `delayCall`.
Focused Edit Mode evidence verifies repeated reads reuse one discovery result
and explicit invalidation produces exactly one new discovery pass. Visual
focus, scrolling, and large-catalog interaction remain a manual Editor check.
