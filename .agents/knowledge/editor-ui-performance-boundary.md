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
2. Cache results by the stable identity actually queried, normally asset path,
   GUID, provider type, or a project-state generation.
3. Invalidate the cache before scheduling synchronization so the next snapshot
   observes the changed project.
4. Keep `OnGUI` and nested custom inspectors limited to cached reads,
   `SerializedObject` drawing, and bounded validation.
5. Refresh a selected-type lookup only when that selection changes instead of
   calling `AssetDatabase.FindAssets` on every GUI event.
6. Subscribe and unsubscribe window-owned editor events symmetrically in
   `OnEnable` and `OnDisable`.
7. Add a focused test proving repeated reads reuse the cache and explicit
   invalidation causes exactly one new discovery pass.

## Failure modes and boundaries

- A cache without invalidation hides newly created, removed, or re-referenced
  assets.
- Invalidating after synchronization can apply stale provider state once.
- Caching mutable arrays or objects requires callers to treat snapshots as
  read-only or receive defensive copies.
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
