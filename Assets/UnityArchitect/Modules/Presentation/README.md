# Presentation

Presentation supplies engine-independent contracts shared by reusable UI
components without owning a game's visual identity or content.

## Async interaction ownership

`AsyncInteractionGate` allows one interaction to own an asynchronous operation
at a time. `TryEnter` returns a disposable lease when it succeeds. Disposing
that lease releases the gate exactly once, including after repeated disposal.
Disposing the gate releases its active state and permanently rejects new
entries, making owner shutdown deterministic.

Use the gate for operations such as starting gameplay, loading a screen,
claiming a reward, or submitting a purchase. The gate prevents re-entry; the
owning operation remains responsible for cancellation, error handling, and
observable UI state.

## Semantic feedback

`IUiFeedbackService` accepts a `UiFeedbackCue` instead of an audio key, haptic
pattern, or game asset. Reusable presentation code can request selection,
confirmation, cancellation, destructive, success, warning, or error feedback.
Each game owns the adapter that maps those meanings to its audio, haptics,
animation, accessibility, or no-op policy.

## Adoption

This is zero-configuration infrastructure with no external package, scene,
asset, installer, Addressable, provider, or platform-setting requirement. A
consumer can use `AsyncInteractionGate` directly. Register one project-owned
`IUiFeedbackService` implementation only when semantic feedback is needed.

No custom Editor is needed because this contract batch has no authored asset
or repeated setup workflow. Unity components, theme assets, prefab variants,
and their authoring validation belong to later Presentation batches.
