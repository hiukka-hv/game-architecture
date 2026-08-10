# {{DISPLAY_NAME}}

{{DESCRIPTION}}

## Requirements

- Unity {{UNITY_VERSION}} or a compatible release.
- `com.unityarchitect.core@0.1.0-beta.7`.
- `com.unity.ugui@2.0.0`.
- UniTask `2.5.11` from the pinned Git revision declared in
  `package-requirements.json`.

Unity Package Manager resolves Core and Unity UI from the package
manifest. Add the pinned UniTask Git dependency to the consuming project's
`Packages/manifest.json`; Unity Architect Package Setup validates it after
import.

## Adoption

1. Add `UnityTransitionSetup` beneath the persistent application root.
2. In its Inspector, choose **Create Missing Setup...** and select where to
   save `TransitionConfig`.
3. The tool reuses a single existing config, visual, or blocker when available,
   otherwise creates a full-screen `TransitionCanvas/Overlay`, a built-in
   CanvasGroup Fade visual, and an independent input blocker.
4. If an imported or upgraded Canvas reports an invalid scale, use **Repair
   Presentation**. The tool reapplies the Canvas state and verifies it after
   Unity's delayed Canvas update.
5. Use **Validate Setup** before entering Play Mode.
6. From project composition, call
   `setup.Configure(builder, applicationRoot)`. A Bootstrap-specific installer
   belongs in the consuming project, not this package.

For a Unity Architect Bootstrap consumer, keep Setup beneath `context.Root`
and register it from a project-owned installer:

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

The Inspector warns when Setup remains a scene root. This warning is
composition guidance rather than a Bootstrap dependency: projects may provide
any persistent application root to `Configure`.

New configs start covered with 0.25-second cover and 0.35-second reveal
durations. The module's composition validator resolves
`ITransitionService` before application startup so the first frame adopts the
configured visual state. The visual, input blocker, non-zero Canvas scale,
enabled Canvas and GraphicRaycaster, and at least one active blocking Graphic
are required for correctness.

The package has no dependency on Unity Architect Bootstrap. Any composition
host that provides an `ApplicationBuilder` and its persistent `Transform` can
adopt the same setup. Custom effects inherit `UnityTransitionVisual`; Animator,
Spine, and other providers remain optional and do not become package
dependencies.

## Runtime API

`CoverAsync(cancellationToken)` and `RevealAsync(cancellationToken)` use the
durations in `TransitionConfig`. Duration overloads remain available as a
driver-neutral timing request; Fade interpolates alpha and animation drivers
can adjust playback speed. Immediate operations are main-thread-only and reject
execution while an animated transition owns the serialized gate.

Cancellation restores the visual and blocker state owned before the operation. Disposal cancels
active and queued work, waits for their cleanup paths, and releases resources
exactly once. Feature code should let GameFlow own the sequence: cover, prepare
the next visual owner, release the previous owner, then reveal.

## Validation boundary

Compilation validates API and assembly compatibility. Validate first-frame
coverage, input blocking, animation cancellation, scene handoff, shutdown, and
target-device frame time in Play Mode and a Development Build.

## Version

`{{VERSION}}` targets Unity {{UNITY_VERSION}}.
