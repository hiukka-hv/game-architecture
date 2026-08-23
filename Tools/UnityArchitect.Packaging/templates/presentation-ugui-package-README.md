# {{DISPLAY_NAME}}

{{DESCRIPTION}}

## Requirements

- Unity {{UNITY_VERSION}} or a compatible release.
- `com.unityarchitect.core@0.1.0-beta.15`.
- `com.unityarchitect.presentation@0.1.0-beta.3`.
- `com.unity.ugui@2.0.0`.

Unity Package Manager resolves Presentation and Unity UI from this package's
manifest. `package-requirements.json` records the same Unity UI requirement for
Unity Architect Package Setup validation.

## Adoption

Create project-owned UGUI prefabs and place them below a `UnityUIScope` from
the base Presentation package. `UGuiActionButtonView` uses a native Unity
`Button` as its input and state bridge while exposing the technology-neutral
`IActionButtonView` contract. Pair it with `UGuiActionButtonMotion`; keep the
Button transition set to `None` so the motion component remains the sole visual
state owner. Add `UGuiTextContent` beside a plain TMP label when controls should
delegate literal copy through `IUiTextContent`. ActionButton discovers that
contract automatically and retains its direct TMP fallback for older prefabs.

`UGuiButtonSensoryFeedback` joins the nearest scope automatically. Register an
`IUiSensoryFeedbackService` in the consuming composition only when sensory
feedback is enabled. Audio catalogs, haptic providers, localization, loading
policy, notification presentation, and visual styling remain optional
consumer-owned capabilities.

`UGuiLoadingSpinner` is an optional busy indicator. `UGuiSafeAreaFitter` and
`UGuiSafeAreaUtility` provide safe-area adaptation without making safe-area or
loading behavior part of the ActionButton contract.

`UGuiSliderView` and `UGuiToggleView` adapt native Unity controls. Presenter
writes use Unity's no-notify APIs, while native user changes are forwarded once
through the Presentation contracts. The native controls own range/state and
their normal visual transitions; no manual UI-scope registration is required.

## Prefab ownership

The package provides reusable components, not a game visual identity. Shared
text, button, Slider, and Toggle prefabs remain project-owned or belong to a
separate content package. Slider and Toggle atoms may stay unlabeled; labeled
composites should reference the shared text prefab as a nested prefab instance
so typography, localization, and visual variants can evolve without forking
this adapter.

## Validation boundary

The included Editor tests cover contracts, scope lifecycle, ActionButton state
and motion, sensory cancellation, loading, and safe-area calculations. Validate
Canvas rebuilds, real input, animation feel, allocations, and target-device
frame time in Play Mode and a Development Build.

## Version

`{{VERSION}}` targets Unity {{UNITY_VERSION}}.
