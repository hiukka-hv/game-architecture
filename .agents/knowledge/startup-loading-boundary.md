# Startup loading and scene ownership boundary

## Context

This project supports startup with or without a branded Splash. Bootstrap owns
the transition overlay and the services required to load the first Addressable
scene. Persistent owns long-lived game services. Loading owns the visible
progress surface while startup work continues.

## Verified project facts

- The transition starts covered and survives all startup scene changes.
- Loading can initialize and show without Persistent services.
- Persistent publishes Save, Settings, feature flags, scheduling, network,
  localization, pooling, and audio through a shared scene service scope.
- Settings load depends on Persistent having published Save and Settings.
- Menu is loaded inactive and prepared before it becomes the active scene.

## Reusable startup rule

Prepare and enter the Loading scene before starting long work that does not
need to block Loading itself.

1. Keep a valid visual owner while the first display scene loads.
2. Prepare Loading.
3. Cover the outgoing owner, activate and show Loading, then reveal it.
4. Run Persistent services, settings, remote configuration, authentication,
   content warmup, and destination preparation inside the Loading scope.
5. Wait for both the work and minimum display duration.
6. Cover Loading, commit the ready destination, unload Loading, and reveal.

This ordering prevents an optional Splash from turning into a long blank cover:
when Splash is disabled, only Loading preparation happens behind the initial
cover.

## Scene ownership rule

- Bootstrap contains only services required before the first flow scene:
  application composition, scene loading, GameFlow, Splash/Loading flow hosts,
  transition ownership, and optional diagnostics.
- Persistent contains long-lived services that can initialize after Loading is
  visible. Installer dependencies, not hierarchy order, determine composition.
- Transient scenes own their views, presenters, and local scene services.
- Do not create an empty scene solely to mirror an architectural label. Add a
  dedicated shared presentation scene only when real presentation-scoped
  services need an independent lifetime.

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

The updated pipeline resolves every referenced step and scope and records five
ordered Loading Work steps with explicit progress weights. SceneCatalog
addresses exactly match the Addressables scene group, Bootstrap is the only
build scene, and all project source/editor assemblies compile with zero errors.
Play Mode and device timing validation remain deferred.

Moving the Scene authoring scripts through an intermediate copy produced a
verified duplicate-GUID import and Unity reassigned all four copied GUIDs.
Removing the old paths, restoring the original GUIDs, reimporting the child and
parent assembly definitions, and regenerating the manifest preserved the
references and established the intended Editor assembly owner.
