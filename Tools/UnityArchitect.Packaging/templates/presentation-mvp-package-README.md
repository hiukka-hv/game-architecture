# {{DISPLAY_NAME}}

{{DESCRIPTION}}

## Requirements

- Unity {{UNITY_VERSION}} or a compatible release.
- `com.unityarchitect.core@0.1.0-beta.15`.
- `com.unityarchitect.mvp@0.1.0-beta.3`.
- `com.unityarchitect.presentation@0.1.0-beta.2`.

This package is an optional integration boundary. MVP remains usable without
Presentation, and Presentation remains usable without MVP.

## Adoption

Place one `UnityUIScope` on the owning screen, popup, or UI root. Add a
`ViewRoot` and `UnityMvpUiScopeParticipant` to the same MVP object, then assign
the binders owned by that `ViewRoot`. No participant list or global registry is
required; the nearest UI scope discovers the adapter automatically, including
on inactive children.

The adapter initializes and enters presenters at order `100`. Localization may
run earlier at order `0`, while sensory feedback may run later at order `200`.
Exit and disposal reverse that order. A configured `ViewRoot` from another
object is rejected so nested UI ownership cannot be crossed accidentally.

UI Navigation's MVP popup authoring mode adds this adapter automatically when
the integration package is installed. Navigation Only and Custom Target modes
do not require MVP or this integration.

## Tooling decision

The default Inspector is sufficient because setup is one colocated reference
and discovery is automatic. A custom Editor window or Runtime Debug page would
add surface without improving a recurring workflow.

## Validation boundary

Edit Mode tests validate discovery, ordering, nested-scope ownership,
idempotence, rollback, and disposal. Validate final visuals, input, animation,
and frame behavior in the consuming UI on target devices.

## Version

`{{VERSION}}` targets Unity {{UNITY_VERSION}}.
