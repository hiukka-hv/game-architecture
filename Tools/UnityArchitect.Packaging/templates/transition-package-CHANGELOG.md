# Changelog

## 0.1.0-beta.9

- `TransitionConfig.OverlayColor` colors the cover: the Fade visual paints its Overlay graphic with it.
- `UnityTransitionSetup.Configure(builder, root, config)` takes a config in place of the setup's own.

## 0.1.0-beta.7

- Declares the Logging dependency required by the Transition assembly.

## Foundation distribution correction

- Declare the shared Editor UI dependency required by exported authoring assemblies.

## 0.1.0-beta.5

- Restores the previous visual, input-blocking, and covered state after any
  transition exception or cancellation before releasing the operation gate.

## 0.1.0-beta.4

- Replaces the opaque UniTask commit SHA with the immutable, human-readable
  `2.5.11` release tag.

## 0.1.0-beta.3

- Adds an explicit Repair Presentation workflow for imported Canvas state and
  verifies scale again after Unity's delayed Canvas update.
- Warns when Transition Setup remains a scene root and documents the required
  project-owned composition call without adding a Bootstrap dependency.

## 0.1.0-beta.2

- Separates transition lifecycle, visual rendering, and input blocking.
- Adds the public `UnityTransitionVisual` extension point and ships the
  CanvasGroup Fade driver without Animator or Spine dependencies.
- Repairs beta.1 Canvas scale during setup upgrade and validates active input
  blocking against a finite, non-zero effective Canvas scale.
- Gives newly created configs useful 0.25/0.35-second cover/reveal defaults.

## 0.1.0-beta.1

- Exports the persistent Transition runtime and focused Setup Inspector as
  one adoption unit.
- Adds a Bootstrap-independent composition setup and idempotent creation for the
  config, Canvas, CanvasGroup, raycaster, and blocking overlay.
- Adds config-duration API overloads while preserving explicit duration calls.
- Resolves the transition service during composition, defaults new configs to
  covered, and validates that a covered overlay can block input.
