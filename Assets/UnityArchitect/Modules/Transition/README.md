# Transition

Transition provides the persistent visual owner used to cover scene changes,
startup work, and terminal boot failures. `ITransitionService` serializes the
lifecycle while a replaceable visual driver renders the effect and a separate
input blocker owns interaction safety.

## Composition

Add `UnityTransitionSetup` beneath the persistent application root. Its
Inspector can reuse an existing config, visual, or blocker and creates only the missing
setup: a `TransitionConfig` asset plus a full-screen
`TransitionCanvas/Overlay` hierarchy. The generated Canvas contains a
`UnityCanvasGroupFadeTransitionVisual`, a `UnityTransitionInputBlocker`, a
GraphicRaycaster, and a raycast-target Overlay. It uses `Expand` scaling and,
when the Presentation UGUI package is installed, adds its adaptive Canvas
scaler without making Transition depend on that optional package.

Project composition passes its application root to
`UnityTransitionSetup.Configure`; the package does not depend on a particular
Bootstrap implementation. `UnityTransitionModule` validates
the hierarchy and configuration, registers one transition service for the
application lifetime, and registers a composition validator that resolves the
service before startup begins. New `TransitionConfig` assets start covered by
default with cover/reveal durations of 0.25/0.35 seconds so the first Unity
frame cannot expose unready content and fresh projects demonstrate animation.

For a Bootstrap consumer, the application root is `context.Root`. Keep the
Setup and its generated presentation beneath that Transform, then register it
from the consuming project's installer:

```csharp
[SerializeField]
private UnityTransitionSetup transitionSetup;

public override void Install(
    ApplicationBuilder builder,
    UnityApplicationContext context)
{
    transitionSetup.Configure(builder, context.Root);
}
```

This callsite belongs to project composition; it is not generated or invoked
automatically because doing so would make Transition depend on Bootstrap or
bypass the application's declared module lifecycle.

`UnityTransitionVisual` is the extension point. The built-in Fade visual owns
CanvasGroup alpha. Animator, Spine, or project-specific drivers can inherit the
base without changing GameFlow or adding those providers as Transition package
dependencies. Each driver must honor cancellation, settle admitted work before
returning, and only restore visual state while its own host remains valid.

For a startup flow that must never expose an unready frame, keep
`TransitionConfig.StartCovered` enabled.

`TransitionConfig.OverlayColor` is the cover's color. `UnityTransitionSetup`
applies the config to its visual before the first transition: the Fade visual
paints its **Overlay** graphic with it (leave Overlay empty to keep the
graphic's own color). `Configure(builder, root, config)` takes a config in place
of the setup's own, so an application can replace it without editing the scene.

## Using the service

```csharp
await transition.CoverAsync(token);        // blocks input first, then covers; durations come from TransitionConfig
await SwapContentAsync(token);
await transition.RevealAsync(token);       // unblocks input only after the reveal completes
```

Covering when already covered, or revealing when already revealed, finishes immediately and leaves the blocker in
the matching state. Recovery failures are reported through `ILogService` when the Logging module is registered and
through `UnityEngine.Debug` otherwise.

A custom effect derives from `UnityTransitionVisual`:

```csharp
public sealed class WipeVisual : UnityTransitionVisual
{
    public override bool IsCovered => _wipe.Progress >= 1f;
    public override UniTask CoverAsync(float duration, CancellationToken token) => _wipe.PlayAsync(1f, duration, token);
    public override UniTask RevealAsync(float duration, CancellationToken token) => _wipe.PlayAsync(0f, duration, token);
    public override void SetCoveredImmediate() => _wipe.Set(1f);
    public override void SetRevealedImmediate() => _wipe.Set(0f);
    public override void Validate() { /* throw InvalidOperationException when the wipe target is missing */ }
}
```

## Visual ownership

A scene change follows this contract:

1. cover the current screen;
2. activate, initialize, and enter the next visual owner;
3. unload the previous owner while the cover remains visible;
4. reveal only after the new screen is ready.

The service enables the blocker before cover begins and releases it only after
reveal completes. The terminal boot-failure
handler covers immediately before presenting its fallback message.

## Concurrency and cancellation

Animated transitions are serialized so two callers cannot mutate the overlay
simultaneously. Caller cancellation, service shutdown, and presentation host
destruction request cancellation of admitted visual work. The service awaits
the driver, then checks cancellation and presentation availability before
committing coverage or unblocking input.

A failed or canceled transition attempts to restore the previous visual and
blocker state only while presentation ownership remains valid. A recovery
failure is logged without replacing the primary exception; if visual recovery
cannot be established, a surviving blocker remains blocked where possible.
IsCovered reports the last committed coverage, not the actual alpha after
failed recovery or teardown. Immediate operations use the same recovery policy,
run only on the Unity main thread, and reject execution while another
operation owns the gate.

During service teardown, the service skips recovery. A driver may still
restore its own local visual state as part of settling cancellation while its
host remains valid; it must not access destroyed presentation objects.

`CoverAsync(cancellationToken)` and `RevealAsync(cancellationToken)` use the
durations owned by `TransitionConfig`. Duration overloads are a driver-neutral
timing request: Fade interpolates alpha, while a future Animator or Spine driver
can adjust playback speed.

Disposal cancels active and queued work. Synchronization resources are released
only after every pending operation has observed cancellation and completed its
cleanup. Repeated disposal is safe.

The service owns transition serialization and input blocking. The visual driver
owns rendering. GameFlow owns the
decision to cover, swap content, recover a failure, and reveal; feature code
should not bypass that sequence for scene navigation.

## Configuration and tools

`TransitionConfig` contains only startup coverage and cover/reveal durations.
The package uses a focused `UnityTransitionSetup` Inspector because
adoption spans a config asset, a persistent scene hierarchy, and serialized
cross-references. **Create Missing Setup...** is idempotent, Undo-aware, and
disabled during Play Mode. It also upgrades the beta.1 Fade hierarchy without
creating duplicates. **Repair Presentation** reapplies the required Canvas
state and verifies it again after the Editor's delayed Canvas update. The
Inspector warns when Setup remains a scene root because most consumers use a
different persistent application root. **Validate Setup** checks the visual, active Canvas,
non-zero effective scale, GraphicRaycaster, and active blocking Graphic.

The module needs no standalone Editor window or Runtime Debug page. Service
registration is already reported by the Health diagnostics page.

The project-specific installer remains the composition bridge. In this
repository, `TransitionFeatureInstaller` passes `UnityApplicationContext.Root`
to the setup; another host can call the same `Configure` API without importing
Unity Architect Bootstrap.

## Performance

The module has no `Update` or idle per-frame work. During an animation it writes
one clamped alpha and yields once per frame without creating a separate tween
object. Each frame advances the fade by at most 1/30 s, so a long frame (for
example a scene activation spike) slows the fade instead of skipping it. This design target still requires device validation: profile transition
frames together with scene activation, canvas rebuilds, asset upload, managed
allocations, and worst-frame time in a Development Build.
