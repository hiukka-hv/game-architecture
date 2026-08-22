# GameFlow

GameFlow is a configured application-startup system. It executes ordered or
parallel phases with explicit conditions, scopes, cancellation, retries,
timeouts, progress, diagnostics, and failure policy. Scene steps delegate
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
and awaits the pipeline result. Resolve `IUnityApplicationLifetime` when a
game-owned quit or restart flow must await startup readiness and deterministic
application cleanup. Destroying the host remains an emergency best-effort
fallback; it cannot guarantee that asynchronous cleanup finishes before Unity
removes the host or process. Scene load, activation, entry, exit, and unload
remain explicit steps so a valid visual owner can stay active until the next
screen commits.

The Editor inspector validates pipeline structure and disables mutations in
Play Mode. A newly created pipeline may be inspected before Unity has assigned
its final asset path; the authoring view tolerates that transient state and
selects its default step folder after the asset is available. Compilation
verifies API and dependency compatibility, but startup
timing, visible transitions, allocations, and target-device frame budgets still
require Play Mode and Development Build validation.
