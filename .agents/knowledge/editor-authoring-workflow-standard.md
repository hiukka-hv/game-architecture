# Editor Authoring Workflow Standard

## Problem and context

Reusable modules became harder to adopt when their Editor surfaces exposed raw
serialized arrays, scattered creation actions across Inspectors, or required a
user to know that an abstract configuration field needed a project-owned
subclass. Other tools repeated project discovery during repaint and became
slow as the project grew. A tool can compile and still leave first-time setup
unclear, unsafe, or unnecessarily manual.

## Invariants

- Add an Editor tool only when it shortens a real, recurring authoring or
  diagnostic workflow.
- Organize the UI by domain ownership and the shortest correct adoption path,
  not by the order of serialized fields.
- Never imply that generated project logic is production-ready. Generated
  adapters that can grant, verify, publish, delete, or otherwise commit state
  must fail closed until the project implements them.
- Keep rendering bounded and snapshot-driven. Apply the separate
  [Editor UI Performance Boundary](editor-ui-performance-boundary.md) whenever
  discovery, type lookup, validation, or project state is involved.
- Preserve an explicit extension point. Editor convenience must not couple a
  reusable package to a specific Game class, scene hierarchy, provider, or
  content folder.

## Design procedure

1. Classify the module as zero-configuration infrastructure, configured
   system, content-authoring workflow, or provider/platform adapter. Do not
   build a Manager for a few self-explanatory fields.
2. Write down the minimum successful setup sequence and every remaining manual
   external step before choosing controls. Make the primary Editor surface
   follow that sequence.
3. Prefer one discoverable entry point. For a non-trivial module Manager, use
   `Tools > Unity Architect > <Module> > <Module> Manager` unless an established
   module convention is more specific. A related asset Inspector may provide
   an **Open Manager** shortcut, but it must not become a second workflow.
4. Structure a Manager in this order when the concepts exist:
   configuration selection and creation, setup summary, primary authored
   content, required runtime ownership, optional integrations, collapsed
   advanced settings, then inline validation.
5. Present collections as compact, identifiable rows. Put full editing in a
   selected-item detail area, add search when the list can grow, and expose
   reorder/remove actions only when ordering or deletion is meaningful. Avoid
   expanding every serialized entry by default.
6. Use labels that explain the action and current state. Distinguish
   **Create**, **Replace**, **Repair**, **Refresh**, and **Open**; do not leave a
   generic button whose side effect is unclear. Show a concise summary of
   assigned assets and missing required ownership near the top.
7. For asset creation:
   - create a concrete `ScriptableObject` asset directly;
   - never try to instantiate an abstract contract;
   - discover concrete project implementations lazily with cached `TypeCache`
     results when the user opens the creation action;
   - when no implementation exists, offer generation only if a safe editable
     project script can be produced;
   - after successful compilation, create and assign the generated asset when
     that removes a repeated manual step;
   - start file selection from the owning configuration or script directory,
     detect duplicates, and never silently overwrite an existing asset.
8. Generated project scripts must identify the unfinished responsibility and
   use a safe default. Purchase fulfillment and server verification, for
   example, return `Deferred`; they never return a successful grant or verified
   result before project code performs the real work. Never generate secrets,
   credentials, or a fake claim that provider-console setup is complete.
9. Use `SerializedObject`, `SerializedProperty`, and Undo for authoring changes.
   Disable mutations during Play Mode when they can race runtime state. Make
   create, register, repair, and synchronization operations safe to rerun and
   able to detect existing state.
10. Show validation next to the affected workflow. Identify the asset, ID,
    address, provider, or dependency that needs attention and offer a repair
    action only when the repair is deterministic and safe. Reserve modal
    dialogs for confirmation or an operation result that requires attention.
11. Keep `OnGUI`, `OnInspectorGUI`, and property drawers limited to cached
    state, serialized drawing, and bounded local checks. Refresh discovery on
    enable, an explicit action, or the narrowest authoritative event; debounce
    broad event bursts and unsubscribe window-owned callbacks symmetrically.
12. Validate the complete workflow in proportion to risk: compile every
    affected Editor and test assembly, test non-obvious creation and safety
    invariants, inspect the current console, and perform a manual visual and
    interaction pass. Compilation alone does not prove that layout, wording,
    focus, scrolling, or responsiveness is acceptable.

## Review questions

- Can a first-time consumer identify the next required action without reading
  the implementation?
- Does every visible field affect behavior, validation, or an intentional
  advanced path?
- Can existing project-owned implementations be selected and newly required
  ones be created without fake success?
- Are missing dependencies, registrations, and cross-asset conflicts reported
  where the user can act on them?
- Does repaint perform only bounded work, and can every cache be invalidated by
  the state that owns it?
- Are unrelated project content and provider credentials left untouched?

## Failure modes and boundaries

- A polished Manager is still unnecessary overhead for zero-configuration
  infrastructure or a one-time composition call.
- Automatic asset generation is unsafe when the tool cannot know the owning
  game behavior or choose a fail-closed default.
- A **Repair** button must not guess between materially different project
  policies or modify external provider settings it cannot verify.
- Hiding advanced fields is useful only when their defaults are safe and their
  effect remains discoverable.
- Editor authoring does not replace Runtime Debug for recurring device-only
  state, nor does an Editor simulator prove native SDK or target-device
  behavior.

## Validation evidence

The IAP Manager applies this workflow with a compact product list, setup
summary, inline validation, debounced project discovery, concrete-type asset
creation, and generated purchase/verifier adapters that default to `Deferred`.
The affected Unity Editor and test assemblies compiled, and all 18 focused IAP
EditMode tests passed, including five tests that lock the generated-script
safety behavior and class-name handling.

The separate Editor performance audit covers repeated repaint failures across
Privacy, Audio, Scene, Settings, UI Navigation, Localization, Package Setup,
and Advertising. Those findings remain the source of truth for discovery and
cache performance rules.

On 2026-09-05, after that run, the user again reported that the production IAP
and Localization fields still could not be clicked normally and explicitly
deferred the repair. The production-host completion claim is invalidated; the
112 passing tests remain only their recorded fixture evidence. Do not infer
that the one-shot focus rule fixes those hosts, or claim a new cause from this
report. Reproduce the exact production-window interaction before resuming the
repair and retain it as an unresolved, user-deferred defect until then.

## Project-specific assumptions

This repository uses the `Tools > Unity Architect` menu root and keeps reusable
module authoring under module-owned Editor assemblies. Other projects may use a
different menu root, but should retain one clear entry point, the same ownership
boundaries, and fail-closed generation behavior.
