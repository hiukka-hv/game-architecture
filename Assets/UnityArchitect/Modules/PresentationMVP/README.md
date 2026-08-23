# Presentation MVP

Presentation MVP is the optional lifecycle adapter between `UnityUIScope` and
MVP `ViewRoot`. It keeps both base packages independently adoptable.

## Ownership

Add one `UnityMvpUiScopeParticipant` beside the `ViewRoot` owned by a Screen,
Popup, or view root. The nearest `UnityUIScope` discovers it automatically and
drives presenter initialization, activation, deactivation, and disposal. Do
not also register that `ViewRoot` with another lifecycle owner.

The adapter uses order 100: localization participants enter first, presenters
enter next, and sensory-feedback participants enter afterward. Nested
`UnityUIScope` components retain nearest-root ownership.

## Adoption

The default Inspector is sufficient because the adapter owns one colocated
`ViewRoot`; `RequireComponent` and runtime validation make missing or foreign
ownership actionable. UI Navigation's optional MVP popup authoring path adds
and assigns the adapter automatically when this package is installed.

MVP remains usable without Presentation through its Core lifecycle contract.
Presentation has no MVP reference, and UI Navigation runtime has no dependency
on either MVP or this integration package.
