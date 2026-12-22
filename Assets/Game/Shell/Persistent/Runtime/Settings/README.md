# Shell Settings

Checked against the code: 2026-12-22, commit 3bddc550.

## Purpose
The player's settings: master, music and sound volume, vibration, quality preset and language. It holds them
(`GameSettings`), saves them locally with schema versions and in the player's progress, and loads them at startup.
Applying a setting to its service is done by synchronizers next to that service (Audio, Localization, Quality,
Haptics). The Settings popup is in `Shell/Menu/Settings`. Layer: Shell.

## When to use
- Read or change a setting: `GameSettings` (`Set*`, `Changed`, `ChangedDetailed`).
- Wait for settings to be loaded or save now: `IGameSettingsPersistence`.
- A setting of the game's own (a gameplay toggle): a progress section of the game, not a new `GameSettings` field.

## Setup and use
- `SettingsServiceInstaller` in the Persistent scene, after `SaveServiceInstaller` and `PlayerProgressInstaller`.
  Its `GameSettingsDefaults` asset (from the game's feature set when it overrides it) gives the first values;
  `persistence` sets the save delay (0.5 s by default).
- The startup step `LoadSettingsGameFlowStep` (save key `settings`) loads them before the services that use them.

```csharp
settings.SetMusicVolume(0.5f);
```

## Flow
1. `LoadSettingsGameFlowStep` calls `IGameSettingsPersistence.LoadAsync("settings")`
   (`Shared/Flow/Steps/LoadSettingsGameFlowStep.cs`).
2. When the player's progress already holds settings (`player.settings`), they are restored from it and no file is
   read; otherwise the versioned save is read, migrated and applied (`GameSettingsPersistence.Load.cs`,
   `GameSettingsProgressSynchronizer.cs`).
3. A change raises `Changed`; synchronizers apply it to audio, language, quality and haptics
   (`Audio/AudioSettingsSynchronizer.cs`, `Localization/LocalizationSettingsSynchronizer.cs`,
   `Quality/QualitySettingsSynchronizer.cs`, `Mobile/Haptics/HapticsSettingsSynchronizer.cs`).
4. Saves are coalesced by the debounce, and pending changes are written when the app goes to the background
   (`GameSettingsPersistence.Save.cs`, `GameSettingsPersistence.Lifecycle.cs`). Progress captures the current
   settings at each checkpoint (`GameSettingsProgressSynchronizer.Capture`).

## Extending
- Configure: `GameSettingsDefaults` values, the save delay, the save key on the startup step.
- Replace: a feature set's `GameSettingsDefaults` through `GameConfigOverrides`.
- A new field needs a `GameSettingsData` field, a schema version with a migration (`GameSettingsSaveSchema`) and a
  synchronizer for the service it drives.

## Must not break
- Save key `settings`, schema version 2 with migrations 0→1 (envelope) and 1→2 (quality preset)
  (`GameSettingsSaveSchema`). No test: no test refers to `GameSettingsSaveSchema`.
- Progress section `player.settings` version 1, optional (`GameSettingsProgressDefinition`). Read by
  `GamePlayerDataCloudRestoreTests`, `UnityCloudSaveSandboxTests` and `ApplicationStartupFlowTests`.
- Field names of `GameSettingsData`: saved as they are.
- Saving on background: `GameSettingsBackgroundSaveTests`.

## Used by
- Shell: the Settings popup presenters (`Menu/Settings`), the four synchronizers above, the Debug pages
  (`SettingsDebugPageProvider`, `ServiceHealthDebugPageProvider`), `LoadSettingsGameFlowStep`.
- Find more with a search for `GameSettings` and `IGameSettingsPersistence`.

## Decisions
- Settings live both in a local save and in player progress, so a cloud restore brings them back; the progress copy
  wins when it exists (`LoadCoreAsync`).
- `SettingsNotificationConfig` (the daily notification of the Settings popup) sits in this folder but belongs to
  `Menu/Settings` (namespace `Game.Settings`).

## Tests
`GameSettingsBackgroundSaveTests`, `GameSettingsPersistenceNotificationTests`, `SettingsPresenterTests`,
`SettingsPopupCompositionTests`, `SettingsPopupPlayModeTests` (Play Mode), `SettingsEditorWorkflowTests`,
`GamePlayerDataCloudRestoreTests` and `ApplicationStartupFlowTests` in `UnityArchitect.Game.Tests`. Run them with
[Automation](../../../../../../Tools/UnityArchitect.Automation/README.md).

## Editor and device
On a device check that a change survives killing the app right after it is made, and that volumes and language are
applied before the menu shows.
