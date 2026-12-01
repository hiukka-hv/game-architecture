# GameFlow

GameFlow is a configured application-startup system. It executes phases in
order, with steps within each phase running sequentially or in parallel. It
supports conditions, scopes, cancellation, retries, timeouts, progress,
diagnostics, and failure policy. Scene steps delegate
ownership to the Scene package instead of loading Unity scenes directly.

## Adoption

Import Core, Bootstrap, Scene, and then GameFlow. Resolve the pinned UniTask
requirement through **Tools > Unity Architect > Package Setup**.

1. Create a pipeline with **Assets > Create > Unity Architect > Game Flow >
   Pipeline Config**.
2. Add **Unity Architect > Game Flow > Game Flow Installer** under the
   `UnityApplicationBootstrap` hierarchy and assign the pipeline. This is the
   packaged `UnityGameFlowInstaller` component; it requires and adds the
   `GameFlowRunner` component.
3. Use the pipeline inspector to add phases and create, clone, select, reorder,
   or remove step assets. Choose the project folder used for created steps.
4. Add project-specific `GameFlowStep`, `GameFlowCondition`, or
   `GameFlowPhaseScope` assets as needed.

The reusable installer registers only the pipeline and `GameFlowModule`.
Project-specific failure handlers and feature services remain in project
composition. Do not export
`Assets/Game/Runtime/Bootstrap/Installers/GameFlowFeatureInstaller.cs`.

## Lifecycle

Bootstrap initializes `GameFlowRunner` as the single application startup owner
and awaits the pipeline result. The first runner call owns the execution token
and waits for the actual run result, including cooperative cancellation cleanup.
Later calls observe the same published task; cancelling an observer's wait does
not cancel execution. Start and observe the runner from the Unity main thread.
A startup callback must not await its own startup task.
Resolve `IUnityApplicationLifetime` when a
game-owned quit or restart flow must await startup readiness and deterministic
application cleanup. Destroying the host remains an emergency best-effort
fallback; it cannot guarantee that asynchronous cleanup finishes before Unity
removes the host or process. Scene load, activation, entry, exit, and unload
remain explicit steps so a valid visual owner can stay active until the next
screen commits.

## Failure, timeouts and cancellation

- Each step chooses `Abort`, `Continue`, `RetryThenAbort` or
  `RetryThenContinue`. Every `IGameFlowFailureHandler` is notified of each
  failed attempt; a terminal failure throws `GameFlowStepException`.
- `timeoutSeconds` bounds one attempt. On timeout the attempt is cancelled and
  given a 2-second grace period to stop, so cleanup finishes before a retry. An
  attempt that ignores cancellation past the grace period is abandoned: the
  `GameFlowStepTimeoutException` has `AttemptAbandoned` set, the step is not
  retried (two attempts must never run at once), and its late result is only
  logged.
- A step with timeout `0` records why in `untimedReason`: it completes
  immediately, is a local operation, waits for the player, or is bounded
  internally. The pipeline inspector warns when neither is set. The value is
  documentation and does not change runtime behavior.
- The cancellation token a step receives belongs to the current run and stops
  working when the run ends. A step that starts work which outlives it (for
  example deferred services) must give that work its own lifetime.
- `IGameFlowDiagnostics` exposes per-step attempts, durations and outcomes, plus
  frame and GC samples in Editor and Development builds; `IGameFlowProgress`
  exposes weighted progress for a loading screen.

The Editor inspector validates pipeline structure and disables mutations in
Play Mode. A newly created pipeline may be inspected before Unity has assigned
its final asset path; the authoring view tolerates that transient state and
selects its default step folder after the asset is available. Compilation
verifies API and dependency compatibility, but startup
timing, visible transitions, allocations, and target-device frame budgets still
require Play Mode and Development Build validation.
