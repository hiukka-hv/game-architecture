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
`Assets/Game/Shell/Bootstrap/Runtime/Installers/GameFlowFeatureInstaller.cs`.

## Example step

A step is a `ScriptableObject` asset. It reads services from the context, honors the token, and leaves retry, timeout and
progress weight to the failure-policy fields on the asset.

```csharp
[CreateAssetMenu(fileName = "WarmUpStep", menuName = "Unity Architect/Game Flow/Steps/Warm Up")]
public sealed class WarmUpStep : GameFlowStep
{
    public override async UniTask ExecuteAsync(GameFlowContext context, CancellationToken cancellationToken = default)
    {
        IGreeter greeter = context.GetRequiredService<IGreeter>();
        await UniTask.Yield(cancellationToken);
    }
}
```

The context resolves application services with `GetRequiredService<T>()`, an optional one with `GetService<T>()`
(null when none is registered), a service of the Persistent shared scope with `GetRequiredSharedService<T>()`, and
reports progress with `ReportProgress(0..1, message)`.

Create the asset from the Create menu, add it to a phase in the pipeline inspector, and set `Timeout Seconds` (a step
without one must record an untimed reason) and the failure mode (`Abort`, `Continue`, `RetryThenAbort` or `RetryThenContinue`).

## Lifecycle

Bootstrap initializes `GameFlowRunner` as the single application startup owner
and awaits the pipeline result. The first runner call owns the execution token
and waits for the actual run result, including retained cleanup of attempts
that exceed their timeout grace period. Later calls observe the same published
task; cancelling an observer's wait does not cancel execution. Start and
observe the runner from the Unity main thread. Conditions, scopes, steps and
failure handlers must not await their own startup or shutdown completion.
They may request shutdown and return so the owner can settle. Bootstrap waits
for that settlement before scene shutdown, service shutdown or disposal.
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

- The run checks cancellation after condition evaluation, after phase scope
  completion, after step progress begins and before committing run success.
  A cancelled condition does not admit or skip its phase. Cancellation from a
  progress subscriber before an attempt starts marks the occurrence cancelled
  without creating an attempt record or invoking the step. Completed attempts
  remain completed if cancellation is observed at a later run boundary.
  These are cooperative cancellation checkpoints, not an atomic guarantee
  against cancellation racing the final success commit.
- Each step chooses `Abort`, `Continue`, `RetryThenAbort` or
  `RetryThenContinue`. Failed attempts are offered to registered
  `IGameFlowFailureHandler` instances in order. The flow checks cancellation
  before notification and before and after each handler. It awaits a handler
  already executing; cancellation does not detach it. Handler errors are logged
  without replacing the original step failure. An unrelated cancellation
  exception from a handler is treated as a handler error.
  The recorded failure action represents the decision for that attempt, not
  proof that retry or continue subsequently occurred. Cancellation before a
  retry or continue commits marks the occurrence cancelled while preserving the
  failed attempt and its original error. A terminal abort retains failed
  occurrence evidence if notification is cancelled; the run observes
  cancellation. A non-cancelled terminal attempt failure throws
  `GameFlowStepException`. Continue commits skipped progress only after
  notification, reference validation and a cancellation check. Revalidate the
  step after the synchronous skipped-progress notification; if a listener
  destroys the step, fail the occurrence and preserve the original exception.
  A configuration failure before the first attempt fails the run without an
  attempt record or attempt-failure notification.
  Retry modes require `maxRetryCount` between 1 and `int.MaxValue - 1`
  inclusive, because the initial attempt plus retries must fit in an `int`.
  Non-retry modes ignore non-negative retry counts and execute one attempt.
- Parallel phases use a linked phase token and await every step wrapper. A
  terminal attempt failure is retained before notifying handlers so that peer
  cancellation cannot replace it with a cancellation exception. A retryable or
  continuable failure is not terminal evidence. When the wrappers finish,
  parent cancellation takes precedence; otherwise the first substantive
  failure in configured step order wins, followed by any remaining cancellation
  exception. When step execution throws, its wrapper requests peer
  cancellation before awaiting any retained attempt cleanup. All wrappers
  settle before the phase exits.
- Retry delay and timeout are authored as seconds. Validation requires finite,
  non-negative values that can be converted to `TimeSpan`. Zero disables the
  corresponding delay or timeout; retry delay checks cancellation before and
  after waiting, including zero delay. Positive values must convert to a non-zero
  duration. Values outside the representable range are rejected rather than
  clamped. The runtime plan captures the converted durations before any step
  starts and passes them directly to UniTask. Actual timing remains subject
  to the Unity player loop and platform precision.
- `timeoutSeconds` configures a cooperative deadline for one attempt, counted in
  running time: a frame adds its real time but at most 1 second, so the app being
  in the background, or one long Editor frame, does not use up the timeout. The
  attempt and timer race determines the winning task before its outcome is
  awaited. An attempt that wins preserves its original result or exception.
  If the timer wins, the attempt is cancelled and given a 2-second grace period
  to stop, so cleanup finishes before a retry. A successful return during grace
  does not turn a timeout into success; an attempt exception observed during
  cleanup is retained as the timeout cause. The grace boundary checks actual
  attempt completion before deciding abandonment. An attempt still running at
  that boundary is abandoned for pipeline execution: the
  `GameFlowStepTimeoutException` has `AttemptAbandoned` set and the occurrence
  fails regardless of its retry or continue policy. The attempt task and its
  cancellation source remain owned by the phase until the task settles.
  The late result is observed and logged without replacing the timeout failure.
  Failure notification runs before the step wrapper drains retained cleanup;
  in a parallel phase the wrapper requests peer cancellation before draining.
  No subsequent step or phase is admitted. The scope must invoke its operation
  once unless setup fails or is cancelled before admission, await settlement,
  and propagate failure or cancellation without detaching or retrying it. Parent cancellation does not detach
  retained cleanup, and takes precedence at the phase settlement boundary.
  The run may remain incomplete indefinitely if an attempt never stops.
  Startup owners must await settlement before releasing dependencies; direct
  application disposal during active execution is unsupported. Unused timers
  are cancelled. The player-loop timer starts after the
  step invocation returns an asynchronous operation and cannot interrupt
  synchronous work or a blocked player loop; it is not a hard real-time limit.
- For a step with timeout `0`, record why in `untimedReason`: it completes
  immediately, is a local operation, waits for the player, or is bounded
  internally. The pipeline inspector warns if no reason is selected. A defined
  reason documents intent and does not change execution timing.
- The cancellation token a step receives is valid for its owned execution,
  including retained cleanup. A step that starts work which outlives it (for
  example deferred services) must give that work its own lifetime.
- Step progress belongs to a specific occurrence and attempt. The reporter
  closes when the attempt's execution returns or fails, before its outcome,
  failure notification or retry delay is processed. Valid late reports from
  that context are ignored, even while the same occurrence is running a retry.
  Identity checks and progress mutations share the progress lock. Closing a
  reporter does not change the public occurrence state or notify listeners.
  Retained cleanup still has its service access; it cannot report progress
  after the reporting boundary closes. Invalid report values remain rejected.
  Parallel occurrences have independent reporting identities.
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

Static source and asset identity review is not a compile or test pass.
Centralized integration verification must exercise project-specific scope
ownership and retained cleanup. Compilation verifies API and dependency compatibility, but startup timing,
visible transitions, allocations, and target-device frame budgets still
require Play Mode and Development Build validation.

### Progress and diagnostic observation

Progress aggregation uses double-precision multiplication and accumulation for
both display and full snapshots. The display snapshot does not allocate entry
records. Progress is monotonic within an attempt; retry resets the occurrence,
and all-zero weights retain the existing terminal fallback. Progress alone
does not prove run success. Current operation remains the last running entry
in configured order.

Changed notifications are synchronous on the reporting thread, outside the
progress lock, with standard multicast subscription/removal semantics and
individual listener failure isolation. Consumers of Unity presentation must
marshal worker-thread notifications to the main thread and recheck lifetime.

Diagnostic exception formatting is best effort and cannot replace the primary
execution failure through a throwing Message or ToString override. Terminal
step records are immutable and reused; running durations use a common snapshot
timestamp. Attempt timing excludes later retained cleanup, while run timing
includes settlement. Profiler recorders are independently owned and optional;
unavailable counters and profiling failures do not prevent startup or change
its result. Samples are frame observations, not exclusive step CPU cost.
Runtime profiler behavior, compilation and regression execution remain
deferred to R09.

### Editor authoring safety and navigation

The timeline provides phase search, expand/collapse controls, execution mode
and step counts. Search retains original serialized indices and disables list
reordering while filtered. Creation and insertion select the new occurrence
without switching the Inspector away from the pipeline. Step references must
point to saved assets; batch insertion preflights all references and parallel
duplicates before changing the array. Removing a reference removes exactly
one occurrence, not the referenced asset.

Delayed menu and picker actions capture the serialized pipeline selection and
reject stale input or unavailable Editor states. Undo/redo and external asset
changes invalidate the cached timeline selection; ambiguous occurrences are
cleared rather than silently reassigned. Disposal cancels pending validation
and rejects delayed mutations. Validation remains deferred outside repaint,
reports phase-local failures across the pipeline, and marks invalid weights as
unavailable instead of a misleading percentage. Row policy indicators are
authoring feedback; runtime validation remains authoritative. GUI interaction,
Undo asset persistence and visual layout require verification at R09.

## Regression verification

Failure logging uses the same safe exception formatting as diagnostic snapshots; an exception with a failing formatter cannot replace its original failure or prevent the expected warning. Test-controlled gates must be released and admitted work observed before disposing fixture-owned dependencies. Static review does not substitute for Unity compilation, Edit Mode or Play Mode verification.
