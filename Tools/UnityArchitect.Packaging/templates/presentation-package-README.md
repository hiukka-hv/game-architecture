# {{DISPLAY_NAME}}

{{DESCRIPTION}}

## Requirements

- Unity {{UNITY_VERSION}} or a compatible release.
- `com.unityarchitect.core@0.1.0-beta.15`.

This base package does not depend on UGUI, UI Navigation, Localization, MVP,
Audio, Haptics, or a game assembly.

## Adoption

Use `IActionButtonView`, `ISliderView`, and `IToggleView` from
presentation-independent presenters. Slider and Toggle programmatic writes do
not raise their semantic user-change events. Place one `UnityUIScope` on each
Screen, Popup, or other independently owned UI root.
Components below that root implement `IUiScopeParticipant` to join automatic
ordered initialization, enter, reverse exit, rollback, and disposal. Nested
scopes retain their own participants and require no serialized registration
list.

Use `IUiTextContent` when a control needs to mutate literal copy without
knowing whether the concrete text is plain, localized, or rendered by another
UI technology. Localization-key ownership remains in an optional integration.

Install a technology adapter separately. The current production adapter is
`com.unityarchitect.presentation.ugui`; future adapters can implement the same
contracts without changing lifecycle ownership or consumers.

## Ownership boundary

Foundation owns the lifecycle coordinator and extension contracts. A concrete
adapter owns rendering and input bridging. Localization owns content, sensory
providers own audio or haptics, UI Navigation owns route and target lifetime,
and the consuming game owns final composition and visual identity.

`IUiSensoryFeedbackService` accepts semantic cues only. Inline messages,
toasts, banners, dialogs, audio references, and haptic patterns remain outside
the base package.

## Validation boundary

Compilation validates contract and assembly compatibility. Validate concrete
rendering, input, animation, cancellation, allocation, and device frame-time
behavior in the selected adapter and consuming project.

## Version

`{{VERSION}}` targets Unity {{UNITY_VERSION}}.
