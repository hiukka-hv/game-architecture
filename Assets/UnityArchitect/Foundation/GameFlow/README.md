# GameFlow

GameFlow is a configured application-startup system. It executes phases in
order, with steps within each phase running sequentially or in parallel. It
supports conditions, scopes, cancellation, retries, timeouts, progress,
diagnostics, and failure policy. Scene steps delegate ownership to the Scene
package instead of loading Unity scenes directly.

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
composition. Do not export the project-specific
`Assets/Game/Runtime/Bootstrap/Installers/GameFlowFeatureInstaller.cs`.

## Lifecycle

Bootstrap initializes `GameFlowRunner` as the single application startup owner
and awaits the pipeline result. The first runner call owns the execution token
and waits for the actual run result, including cooperative cancellation cleanup.
Later calls observe the same published task; cancelling an observer's wait does
not cancel execution. Start and observe the runner from the Unity main thread.
A startup callback must not await its own startup task.
Resolve `IUnityApplicationLifetime` when a game-owned quit or restart flow
must await startup readiness and deterministic application cleanup. Destroying the host remains an emergency best-effort
fallback; it cannot guarantee that asynchronous cleanup finishes before Unity
removes the host or process. Scene load, activation, entry, exit, and unload
remain explicit steps so a valid visual owner can stay active until the next
screen commits.

## Pipeline references

A phase may omit its condition and scope, but every step reference is required.
Validation rejects destroyed Unity objects that retain a managed reference,
including configured conditions and scopes, rather than treating them as absent.
The runtime checks a configured condition before evaluation and a configured
scope before executing an admitted phase. A condition that returns false
still skips the phase without entering its scope. Steps are checked before
each attempt. A destroyed step fails the run even under a retry or continue
policy; a destroyed step in a skipped phase is not executed. A missing step
before its first attempt fails progress without fabricating an attempt record.
Keep referenced assets alive for the lifetime of the pipeline. Missing
serialized references that Unity deserializes as managed null cannot be
distinguished from unassigned optional references by runtime validation alone. The Editor validation report checks
serialized phase condition, scope and step references for unresolved object
identities. It reports missing references with zero-based phase and step
indices and reports unassigned required step slots. Optional unassigned
conditions and scopes are allowed. The check is read-only and detects missing
references only when Unity retains a non-zero serialized instance ID; it
cannot recover a reference whose metadata has been cleared. Custom asset
fields remain the responsibility of their own validators.

## Runtime configuration

GameFlow validates the authored pipeline before building its runtime plan
when the flow is resolved.
Phase order, execution mode, condition and scope references, step occurrences,
progress weights, failure modes, maximum attempts, retry delays and timeouts
are captured when the plan is built. Each step occurrence has its own progress
identity. Editing execution policy on the source asset afterwards does not
change the existing plan. Steps, conditions and scopes remain borrowed asset
references; their custom data is not cloned, and GameFlow does not own or
destroy them. Step names and condition diagnostic names are captured in the
plan; an unnamed step uses its type name for diagnostics. Failure handlers
receive the original managed step reference, which may refer to a destroyed
Unity object. Handlers must not access native asset properties without checking
that the asset is still alive. Internal diagnostics use the captured identity
and preserve the original attempt exception. If a handler destroys a step
after a retry or continue decision, the run fails without another attempt;
the recorded decision remains evidence of the earlier attempt.

Validation may run at installer, composition and plan-construction boundaries.
Custom validators must inspect configuration without changing business state
or starting services.

## Failure, timeouts and cancellation

- Each step chooses `Abort`, `Continue`, `RetryThenAbort` or
  `RetryThenContinue`. Failed attempts are offered to registered
  `IGameFlowFailureHandler` instances in order; cancellation may interrupt
  notification. A terminal attempt failure throws `GameFlowStepException`.
  A configuration failure before the first attempt fails the run without an
  attempt record or attempt-failure notification.
  Retry modes require `maxRetryCount` between 1 and `int.MaxValue - 1`
  inclusive, because the initial attempt plus retries must fit in an `int`.
  Non-retry modes ignore non-negative retry counts and execute one attempt.
- Retry delay and timeout are authored as seconds. Validation requires finite,
  non-negative values that can be converted to `TimeSpan`. Zero disables the
  corresponding delay or timeout; positive values must convert to a non-zero
  duration. Values outside the representable range are rejected rather than
  clamped. The runtime plan captures the converted durations before any step
  starts and passes them directly to UniTask. Actual timing remains subject
  to the Unity player loop and platform precision.
- `timeoutSeconds` bounds one attempt. On timeout the attempt is cancelled and
  given a 2-second grace period to stop, so cleanup finishes before a retry. An
  attempt that ignores cancellation past the grace period is abandoned: the
  `GameFlowStepTimeoutException` has `AttemptAbandoned` set, the step is not
  retried (two attempts must never run at once), and its late result is only
  logged.
- For a step with timeout `0`, record why in `untimedReason`: it completes
  immediately, is a local operation, waits for the player, or is bounded
  internally. The pipeline inspector warns if no reason is selected. A defined
  reason documents intent and does not change execution timing.
- The cancellation token a step receives belongs to the current run and stops
  working when the run ends. A step that starts work which outlives it (for
  example deferred services) must give that work its own lifetime.
- `IGameFlowDiagnostics` exposes per-step attempts, durations and outcomes, plus
  frame and GC samples in Editor and Development builds; `IGameFlowProgress`
  exposes weighted progress for a loading screen.

## Editor authoring and validation

The Editor inspector validates pipeline structure and disables mutations in
Play Mode. Progress weight totals and occurrence percentages use double
precision, matching the runtime accumulation range while keeping individual
serialized weights as floats. The all-zero weight warning applies only when
the inspected weights are valid and zero. Failure summaries show retry counts
only for retry failure modes. The Editor shares serialization field
identifiers through `GameFlowSerializedFields` and reads enum values by
their serialized integer values. Analysis uses one locally owned serialized
object per distinct step for the metadata snapshot and untimed warning. It
disposes those objects and does not cache them across reports. The untimed warning applies only to a
zero timeout with no untimed reason; invalid policy values are handled by
runtime validation.

A newly created pipeline may be inspected before Unity has assigned its final
asset path; the authoring view tolerates that transient state and selects its
default step folder after the asset is available.

## Verification

Compilation verifies API and dependency compatibility, but startup timing,
visible transitions, allocations, and target-device frame budgets still
require Play Mode and Development Build validation.
