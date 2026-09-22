---
knowledgeType: standard
topics: bootstrap, startup loading, application routing, scene ownership, failure recovery
scope: bootstrap through scene initialization and application route handoff
claimState: approved
confidence: high
verifiedAt: 2026-09-23
evidence: current source review plus the dated focused route, startup, and scene evidence recorded below
freshness: source-bound
invalidatedBy: changed bootstrap, GameFlow, scene, transition, loading, or application-routing ownership
---

# Startup loading and scene ownership boundary

## Context

This project supports startup with or without a branded Splash. Bootstrap owns
the transition overlay and the services required to load the first Addressable
scene. Persistent owns long-lived game services. Loading owns the visible
progress surface while startup work continues.

## Verified project facts

- The transition starts covered and survives all startup scene changes.
- Loading can initialize and show without Persistent services.
- Persistent publishes Save, Settings, scheduling, network,
  localization, pooling, and audio through a shared scene service scope.
- Persistent owns an application UI scope for cross-route notification
  surfaces. The scope is initialized by the shared scene-service lifetime and
  does not participate in active-route exit.
- Settings load depends on Persistent having published Save and Settings.
- The configured initial application route is loaded inactive and prepared
  before it becomes the active scene. Menu is the current project choice, not
  a Bootstrap invariant.

## Reusable startup rule

Prepare and enter the Loading scene before starting long work that does not
need to block Loading itself.

1. Keep a valid visual owner while the first display scene loads.
2. Prepare Loading.
3. Cover the outgoing owner, activate and show Loading, then reveal it.
4. Run Persistent services, settings, remote configuration, authentication,
   content warmup, and initial-route preparation inside the Loading scope.
5. Wait for both the work and minimum display duration.
6. Cover Loading, commit the ready initial route, unload Loading, and reveal.

This ordering prevents an optional Splash from turning into a long blank cover:
when Splash is disabled, only Loading preparation happens behind the initial
cover.

## Scene ownership rule

- Bootstrap contains only services required before the first flow scene:
  application composition, scene loading, GameFlow, Splash/Loading flow hosts,
  transition ownership, and optional diagnostics.
- Persistent contains long-lived services that can initialize after Loading is
  visible. Installer dependencies, not hierarchy order, determine composition.
- Application-level UI that must outlive routes belongs to Persistent and uses
  its own UI scope. Route screens, route popups, HUD, and chat remain owned by
  the active route or feature.
- Transient scenes own their views, presenters, and local scene services.
- After startup, the application route navigator owns the same visual handoff
  invariant. A feature contributes route-scoped content through a lease; it
  does not duplicate scene, transition, loading, or input-suspension flow.
- UI Navigation is nested inside the active route. Persistent Application UI
  is outside route lifetime; retained routes are explicit policy, not an
  implicit special case for Menu or Gameplay.
- Do not create an empty scene solely to mirror an architectural label. Add a
  dedicated shared presentation scene only when real presentation-scoped
  services need an independent lifetime.

## Failure containment rule

- An Addressables load handle remains owned by the scene loader until it is
  transferred into a scene operation. A failed uncommitted handle is released;
  a successful inactive scene is activated and unloaded so it cannot block
  Unity's scene queue.
- Switching the active scene is one transaction: exit the previous scene,
  activate and enter the target, then commit the active-scene identity. Any
  failure after exit begins must attempt to re-enter the previous scene and
  preserve both the primary and rollback failures when recovery also fails.
- A route handoff may unload Navigation Loading or reveal the transition only
  after either the target route commits or the source route is confirmed active
  again. If neither route can own presentation, keep the protective owner or
  cover active, clear the claimed current route, and return an actionable
  aggregate failure.
- Cancellation and shutdown do not turn cleanup into cancelable work. Cleanup
  uses its own non-cancelable token and remains idempotent so ownership is
  released exactly once.

## Folder rule

Do not move Unity assets for cosmetic consistency alone. Preserve an established
scene root when Build Settings and Addressables references are valid. When a
move improves a real boundary, move the asset with its `.meta` file and verify
GUID uniqueness, catalog addresses, Addressables entries, and build-scene
paths afterward. Keep a module's config beside that module unless a distinct
subfolder contains multiple related config types. While the Unity Editor is
open, make the asset and `.meta` relocation atomic from AssetDatabase's point
of view. Do not copy a new asset with the old GUID while the original path is
still visible; Unity can detect both owners and replace the copied GUID. After
the move, confirm the expected GUIDs from disk and from a fresh manifest.

## Validation evidence

The current source adds failure containment for failed uncommitted Addressables
handles, source-scene exit rollback, and unrecoverable route restoration. Unity
Test Runner request `ca8d9c9dc2a34338a1874c31679eddd8` passed the source-exit
rollback and protective-route-owner cases; its only failure was the superseded
failed-handle assertion. After replacing that assertion with an exact release
ownership seam, request `d21074ed6ac64de7a4b087b951a8eee7` passed the current
failed-handle case at source hash
`c1450a6c26333effc10501e40fbe2b8ff37a673b76164888532fb88984fbd51b`.
Both requests compiled their required assemblies with zero errors or warnings.
These are focused Edit Mode lifecycle results, not visual, Play Mode, or device
performance evidence.

The pipeline resolves every referenced step and scope and records five ordered
Loading Work steps with explicit progress weights. The current imported source
enters Loading before Persistent initialization, then initializes the
Persistent-owned Application UI scope while Loading remains the valid visual
owner. GameFlow now loads, prepares, and enters the configured initial route;
later route handoffs use the same Loading/transition ownership invariant
through the application route navigator. Unity imported source hash
`d124a36a3609ad2075ea37223bd26e84ebe1df06e7c7c4c0f1c5045b900aa836`
with zero compiler errors and warnings and passed 24/24 focused route and
consumer Edit Mode tests (request `cfc37333b0fc4da5ae8ebe775e0d3d3e`).
Fresh exact NUnit results also passed the startup lifecycle 1/1 and the
pointer-driven Menu -> Gameplay -> Menu route round trip 1/1. The imported
Persistent scene owns one Application UI composition and the shared EventSystem. SceneCatalog
addresses exactly match the Addressables scene group, Bootstrap is the only
build scene, and all project source/editor assemblies compile with zero errors.
Play Mode and device timing validation remain deferred.

Moving the Scene authoring scripts through an intermediate copy produced a
verified duplicate-GUID import and Unity reassigned all four copied GUIDs.
Removing the old paths, restoring the original GUIDs, reimporting the child and
parent assembly definitions, and regenerating the manifest preserved the
references and established the intended Editor assembly owner.
