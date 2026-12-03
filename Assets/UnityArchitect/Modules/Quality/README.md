# Quality

Quality applies stable, project-authored presets without exposing Unity quality
indices to game code or save data. Systems owns preset ids and the service
contract. The Unity adapter maps those ids to quality-level names and target
frame rates.

## Composition

1. Create `Unity Architect/Quality/Config`. Its focused Inspector selects Unity
   quality levels from `Project Settings > Quality` instead of storing typed
   level names.
2. Keep the config default preset and `GameSettingsDefaults` quality preset
   valid for the target build.
3. In an application `ModuleCollection`, add `QualityModule` and
   `UnityQualityModule(config)` after `UnityMainThreadModule`. In a scene scope
   whose parent supplies `IMainThreadDispatcher`, call
   `services.AddUnityQuality(config)` instead.
4. Add `ApplyQualityGameFlowStep` after settings load and before the next
   visible screen commits.

The installer and step are provided without changing a scene or GameFlow asset.
The explicit step prevents a default preset from being applied before save
data, which could otherwise cause two expensive quality changes during startup.

## Runtime behavior

- Saves use stable preset ids. Unity level indices are resolved from
  `QualitySettings.names` at runtime because platform builds can strip levels.
- Presets whose Unity quality level is unavailable in the current build are
  omitted. The configured default must remain available.
- Editor validation proves only that configured names exist in the current
  project. Validate each target build because platform settings can strip
  levels.
- Android and iOS frame pacing uses `Application.targetFrameRate`; the base
  mobile workflow does not configure `vSyncCount`.
- Applying the already-active Unity level and frame rate is a no-op.
- Normal lookup and apply paths do not allocate managed memory and there is no
  per-frame polling.
- A missing saved preset falls back to the config default and updates settings
  so persistence can repair the value.

URP render scale is intentionally outside the base adapter. Add it through a
render-pipeline-specific provider instead of making the shared Quality contract
depend on URP.

Compilation validates contracts and dependency direction only. Profile quality
changes, shader or texture work, thermal behavior, frame pacing, and worst-frame
time in a Development Build on representative devices.

## Configuration selection

Default Preset offers only non-empty, unique preset IDs from this config.
Missing or ambiguous selections remain visible until explicitly replaced.
Unity Quality Level choices come from Project Settings > Quality; an unavailable
list preserves the stored name rather than clearing it during Inspector drawing.
Reordering choices does not rename the stored identity. Changes support Undo.


The Inspector caches preset and level choices. Asset dirty versions, local edits,
Undo and project changes invalidate the snapshots. While this Inspector is enabled,
a 0.5-second Editor maintenance poll detects changes to Unity's quality-level names;
it does not run in the player. Validate reads the latest names immediately. Closing
the Inspector unsubscribes its callbacks. Scripts that bypass Unity dirty/change
notifications require explicit Validate or reopening the Inspector.

Identity matching trims surrounding whitespace and ignores case, consistent with
the runtime configuration lookup. Drawing never normalizes the stored text. Names
that collide under that matching rule are excluded from selectable choices and an
existing ambiguous value remains visible. A popup commit rechecks the source so a
removed, renamed or newly ambiguous choice cannot overwrite the stored reference.
A newly added preset leaves its Unity Quality Level empty until explicitly selected.
Editing is disabled during Play transitions, compilation and asset import. Previous
validation results are cleared when their inputs change.

`QualityConfigEditorTests` covers cached state and serialized edits, including Undo
and missing/ambiguous identities. Native Inspector mouse/keyboard interaction and
measured repaint cost remain separate verification; target-build quality availability
still requires player validation.

## Example

```csharp
// After settings load (ApplyQualityGameFlowStep does this for the saved preset).
foreach (QualityPreset preset in quality.Presets)
{
    // Offer only presets available in this build.
}

switch (quality.TryApply(settings.QualityPresetId))   // main thread only
{
    case QualityApplyResult.Applied:
    case QualityApplyResult.Unchanged:
        break;
    case QualityApplyResult.PresetNotFound:
        quality.TryApply(quality.DefaultPresetId);     // saved id not in this build
        break;
    default:
        // WrongThread or Failed: the failure is logged; settings keep the previous preset.
        break;
}
```

When `ILogService` is registered, apply and restore failures go through it
(source `Quality`); otherwise they go to the Unity console.
