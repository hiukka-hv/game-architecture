# {{DISPLAY_NAME}}

{{DESCRIPTION}}

## Requirements

- Unity {{UNITY_VERSION}} or a compatible release.
- `com.unityarchitect.core@0.1.0-beta.7`.
- `com.unityarchitect.platforms.unity.bootstrap@0.1.0-beta.7`.
- `com.unityarchitect.scene@0.1.0-beta.3`.
- A project-level `com.cysharp.unitask` Git dependency. Resolve it through
  **Tools > Unity Architect > Package Setup**.

## Adoption

Import Core, Bootstrap, Scene, and then this package. Create a pipeline through
**Assets > Create > Unity Architect > Game Flow > Pipeline Config**. Add
**Unity Architect > Game Flow > Game Flow Installer** under the
`UnityApplicationBootstrap` hierarchy and assign the pipeline. This packaged
`UnityGameFlowInstaller` requires a `GameFlowRunner`, which is the single
application startup owner. Bootstrap awaits its pipeline result and exposes
readiness or failure through `IUnityApplicationLifetime`.

The pipeline inspector is the authoring surface for validation, phases, and
step assets. It supports creating, cloning, selecting, reordering, and removing
steps with an explicit project folder. Project-specific steps, conditions,
scopes, failure handlers, and feature services remain in project composition.
The inspector also tolerates Unity's transient empty asset path immediately
after a new pipeline is created.

## Validation boundary

Compilation validates package APIs and assembly dependencies. Validate startup
ordering, scene transitions, cancellation, failure recovery, allocations, and
frame budgets in Play Mode and a Development Build on target devices.

## Version

`{{VERSION}}` targets Unity {{UNITY_VERSION}}.
