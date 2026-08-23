# Presentation

Presentation provides engine-independent interaction contracts and a UGUI
adapter without owning a game's visual identity, content, audio keys, or haptic
policy.

## Engine-independent contracts

`AsyncInteractionGate` allows one asynchronous interaction to own an operation
at a time. Its disposable lease releases ownership exactly once, including
during repeated disposal and owner shutdown.

`IActionButtonView` exposes label, visibility, interactability, busy state,
and click notification without Unity UI or TMP types. Presenters can therefore
use a future UI Toolkit adapter without changing application behavior.

`IUiFeedbackService` accepts a semantic `UiFeedbackCue`. The consuming game
maps those cues to audio, haptics, accessibility behavior, or a no-op policy.

`IUiScopeParticipant` is the automatic lifecycle extension point for UI
objects. Its declared order controls cross-category initialization and enter;
participants sharing an order must remain independent.

## Unity UI lifecycle

`UnityUIScope` is the single lifecycle coordinator exposed to a Screen, Popup,
or other UI root. It discovers `IUiScopeParticipant` components below the
nearest scope, including inactive objects, and initializes and enters them in
declared order. Exit, rollback, and disposal run in reverse order. Nested scopes
retain their own participants, so consumers never maintain a serialized
participant list.

## UGUI adapter

The `UnityArchitect.Platforms.Unity.UGUI.Presentation` assembly is the current
production adapter:

- `UGuiActionButtonView` adapts a Unity `Button`, TMP label, optional busy
  indicator, and motion component to `IActionButtonView`.
- `UGuiActionButtonMotion` is the sole visual state owner. Keep the Unity
  Button transition set to `None`. It handles pointer, selection, submit,
  pressed, release-overshoot, disabled, and busy states with unscaled time.
- `UGuiActionButtonMotionConfig` keeps project-owned motion tuning outside
  reusable code.
- `UGuiLoadingSpinner` is an optional unscaled busy indicator for project-owned
  prefab variants; the base ActionButton does not require it.
- `UGuiButtonFeedback` is an `IUiScopeParticipant`. Placing it below a
  `UnityUIScope` is sufficient for listeners and in-flight feedback to be
  entered, cancelled, and released with that scope.
- `UGuiSafeAreaFitter` and `UGuiSafeAreaUtility` own safe-area adaptation.

Typography is intentionally not centralized in a Presentation theme. A prefab
or project-owned variant owns its font size, material, color, layout, and other
visual choices. Localization owns content and may route locale-specific fonts
through its own authoring/runtime boundary.

## Adoption

This is a configured presentation adapter. Install Unity UI as declared in
`package-requirements.json`, reference the UGUI assembly, and create
project-owned prefabs/config assets. The default Inspector is sufficient for
the reusable components.

A consuming game must register one `IUiFeedbackService` implementation when
button feedback is enabled. The implementation may require project audio,
haptics, Addressables, or platform configuration; those dependencies do not
belong in this module.

No UI Toolkit adapter is implemented yet. Add one only after a real screen-level
consumer proof implements `IActionButtonView` without changing presenters or
Foundation lifecycle ownership.
