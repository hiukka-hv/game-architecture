# Game project layer

This directory is the editable layer for the current game.

## Structure

- `Runtime/Bootstrap`: feature composition and project installers.
- `Runtime/Flow/Steps`: concrete game-flow behavior.
- `Runtime/Loading`, `Splash`, `Settings`: game features.
- `Runtime/Flow/Steps`: ordered initialization and navigation work.
- `Editor`: project setup and validation tooling.
- `Configs`: ScriptableObject composition and tuning data.

Prefer adding a config asset, flow step, or feature installer here. Only change
`Assets/UnityArchitect` when the improvement is generic enough to reuse in every
project.

Game runtime code belongs to `UnityArchitect.Game`; project editor tools belong
to `UnityArchitect.Game.Editor`. Add framework references explicitly to the
corresponding asmdef instead of relying on `Assembly-CSharp`.

## Startup flow

After application composition, all startup work runs through the configured
game-flow pipeline. Add work such as remote config, authentication, catalog
download, or warmup as a `GameFlowStep`, then place it before the step that
depends on its result. The loading phase scope keeps the loading screen visible
for its minimum duration while awaiting every step in that phase.

Choose each step's failure policy in its asset. Keep required boot dependencies
on `Abort` or `Retry Then Abort`; use a continue policy only for optional work
whose absence does not make the next scene invalid.

Splash is optional. Toggle `Enabled` in `SplashConfig`; the Splash phase and
module are skipped when disabled. The boot transition stays covered until the
Loading scene is initialized and visible, then reveals Loading before the
remaining phases continue unchanged.

The boot pipeline prepares the Loading scene before the persistent service
scene, then enters Loading in a separate phase. With Splash enabled, Splash
finishes its exit while the transition covers the screen; only then does the
scene lifecycle exit Splash and enter Loading. Required scene steps use bounded
timeouts and retries. A terminal boot failure keeps the screen covered and
shows the emergency quit overlay.

## Scene catalog editor

Open `Tools > Unity Architect > Scenes > Scene Catalog` to search catalog
entries and open, ping, or play their Addressable `SceneAsset`. The editor
resolves the catalog address through Addressables settings, reports missing or
duplicate addresses, and exposes the same actions in `SceneCatalog` and
`GameScene` inspectors.

Playing while a catalog scene is open automatically uses the enabled
`Bootstrap` scene from Build Settings as Unity's temporary Play Mode start
scene. Bootstrap and the normal GameFlow therefore remain the only startup
path; exiting Play Mode restores the user's previous start-scene setting. This
behavior can be toggled from the Scene Catalog window or
`Tools > Unity Architect > Scenes > Play Catalog Scenes Through Bootstrap`.

## Debugging and validation

Open `Tools > Unity Architect > Architecture Dashboard` to inspect the assembly
direction, validate configuration assets and build scenes, or review assembly
references. Validation is read-only and reports the asset that needs attention.

In Editor and development builds, tap the floating `DEBUG` button to open the
safe-area-aware Runtime Debug Hub. Its pages exercise application/lifecycle,
scene, save, audio, resource, input, and logging services. Destructive actions
require a second tap within three seconds. Resource instances and handles can
be released from the same page after probing them.

The reusable Input adapters are available, but this game currently has no
project `InputActionAsset` and does not install `UnityInputModule`. Define the
game-specific maps/actions before composing it; do not invent gameplay action
names in infrastructure. Once installed, the Input debug page exposes every
map plus each action's phase and enabled state.

Logging is configured by `Configs/LogConfig.asset`. The master switch disables
all output, while each level can be filtered independently. Its custom
inspector provides bulk level controls, and the Runtime Debug Logs page shows
the effective state before emitting probes. Bootstrap requires and registers
the config so diagnostics observe the same filter used by `ILogger`.

The `Startup` page shows the current/last GameFlow state, total duration,
attempt counts, recent step durations, retry/continue actions, and the last
error. It also shows weighted progress and the active operation. Use this
timeline for cold-start comparison on real devices before
tuning splash, loading minimum time, or transition duration.

The dedicated `Pooling` debug page exercises capacity, lifecycle callbacks,
ownership guards, duplicate factories, and failed-rent cleanup. The `Time` page
shows wall, monotonic, scaled, unscaled, and fixed timing and safely controls
pause/time scale. The `Lifecycle` page reports Unity callback counts, pending
main-thread invocations, worker dispatch, cancellation, and logged `Post`
failures. The `Event Bus` page verifies priority order,
unsubscribe-during-publish behavior, and exception continuation without
touching feature subscriptions. Use these pages to verify module composition on
a device without writing a temporary test scene. The editor dashboard's
`Modules` tab lists every compiled `IModule` and its architecture layer.

The `Transition` page reports overlay alpha, active/queued operations, and
configured durations. Its fade-cycle and cancellation probes always restore
the entry covered state, so they can be used safely on a phone without leaving
the debug UI hidden. Select `TransitionConfig` from the Architecture Dashboard
to tune cover/reveal timing. The Transition config and view inspectors validate
the persistent `CanvasGroup` reference and keep authoring controls read-only
during Play Mode.

The dedicated `Network` page shows transport reachability and exercises retry
success, exception filtering, and operation-local timeout handling without
making a real request. The `Scheduler` page exercises scaled/unscaled one-shot
and repeating tasks, owned cancellation, callback errors, and live task counts.
The `Feature Flags` page shows the complete registry and can exercise default,
remote, and override values. The `Localization` page shows current/fallback
locales, switches locale, checks key resolution, and previews composite
formatting. The `Resources` page can preload, rent, return, and clear inactive
Addressable prefab pools. Debug controls only cancel or return the probe
resources they own. Pool preload/rent operations use commit-or-rollback
ownership so cancellation after instantiation cannot orphan an Addressable
instance or lose an inactive pooled object.

Localization content is configured in `Configs/LocalizationConfig.asset` and
installed by `Persistent/LocalizationServiceInstaller` inside the Persistent scene.
Keep stable localization keys in code. The custom inspector supports key/value
filtering and shows locale coverage; validation requires the fallback locale to
contain every catalog key. Tables may later move to Addressables or a remote
source without changing `ILocalizationService` consumers.

Feature flag defaults are configured in `Configs/FeatureFlagConfig.asset` and
installed by `Persistent/FeatureFlagsServiceInstaller`. Effective values use
the fixed priority `Override -> Remote -> Default`. Remote snapshots are
validated completely before the registry changes, so a malformed batch cannot
leave partially updated state.

Bootstrap contains only services required to construct the application and load
the first flow scenes. Save, Settings, feature flags, scheduler, network
status/retry, localization, Addressable GameObject pooling, and audio live in
the Persistent shared scene scope. `LoadSettingsStep` runs after
`LoadPersistentServicesStep`, so it resolves Save and Settings from that scope.
Settings reads through `IVersionedSaveService`: existing raw JSON is schema
zero and migrates to schema one in memory. Corrupt, unsupported-newer, or
unmigratable settings fall back safely without overwriting a newer save.

`IGameSettingsPersistence` owns the settings key after the boot load. Writable
sessions debounce changes for 500 ms and flush dirty state during Persistent
shutdown. Newer or unmigratable schemas put persistence into read-only mode for
the session. The Save debug page exposes state, dirty/write flags, explicit
save, and flush operations.

Open `Tools > Unity Architect > Save > Save Manager` to inspect Editor-local
save slots. It shows file size, modification time, envelope/schema metadata and
the decoded JSON payload. Slots can be exported, imported through an atomic
replace, copied as JSON, or deleted with confirmation. Mutating actions are
disabled in Play Mode so the editor cannot race the runtime storage. The same
window is available from `SaveConfig` and Architecture Dashboard inspectors;
device data remains managed through the Runtime Debug Hub.

Open `Tools > Unity Architect > Settings > Settings Manager` to edit and
validate the settings defaults together with the localization catalog. The
window previews effective audio levels, provides locale-aware language
selection, and can import or export a defaults preset. Runtime mutations stay
in the Runtime Debug Hub: the Settings page exposes every value, available
languages, reset-to-defaults, and persistence save/flush state on device.

`GameSettings.Apply` validates a complete snapshot before publishing it, so an
invalid value cannot leave partially applied state. Detailed change flags let
audio and localization synchronizers update only the affected channels while
the legacy `Changed` event remains available to persistence and existing
consumers. Invalid values loaded from storage fall back to configured defaults.

Open `Tools > Unity Architect > Audio > Audio Manager` to review direct
Addressable `AudioClip` entries, search by address/group/path, inspect clip
metadata, detect empty or duplicate addresses, and copy a runtime key. The same
window is available from the Audio installer inspector and Architecture
Dashboard.

The Runtime Debug Hub Audio page accepts an Addressable key and exposes playback
volume, music fade/loop options, channel volume/mute state, music playback, SFX
playback, and stopping music. The Unity backend restores or cleans partially
faded music after cancellation and releases SFX resource handles idempotently
during concurrent playback shutdown.

Loading text is driven by `IGameFlowProgress`, not by individual views. Current
boot weights exclude Splash, service preparation, and transitions; loading the
Menu contributes 75% and preparing its scene services/presenters contributes
25%. Future long-running steps should report intermediate progress through
their `GameFlowContext`.

`LoadSceneGameFlowStep` forwards Addressables scene progress automatically.
The Loading scene renders it as text plus a safe-area-scaled horizontal bar;
the fill uses `RectTransform` anchors so no sprite asset is required.

Persistent follows a one-module/one-GameObject/one-installer convention. A Unity
host, when required, stays on the same GameObject as its installer; pure C#
services have no dummy host. See `Runtime/Persistent/README.md` for the complete
hierarchy, lifetime, naming, and Bootstrap-boundary rules.

Persistent installer order is topologically sorted from each installer's
`Dependencies`; scene hierarchy order is presentation only. Lifetimes initialize
in dependency order and shut down in reverse order.

Tune availability, initial visibility, UI scale, and value refresh rate in
`Configs/RuntimeDebugConfig.asset`. Release builds keep the hub disabled by
default. Add a project-specific page by implementing `IDebugPageProvider` and
registering it in `DebugFeatureInstaller`; no renderer changes are required.
Keep each provider in its own file under `Runtime/Debugging/Pages`; shared
resolution helpers stay in `Runtime/Debugging`. This keeps feature diagnostics
independent and avoids a single debug-provider file growing with every module.

On device, the hub supports search by control name or live value, compact
portrait layout, explicit refresh, and copying the selected page as a text
snapshot. The footer can expose lightweight FPS and allocated-memory context.
In Editor, `Tools/Unity Architect/Architecture Dashboard` can filter modules and
assemblies, show validation issues only, and copy a validation report.

The `Health` runtime page probes Core, Persistent, and Presentation services
independently and reports `READY`, `MISSING`, or `ERROR`. The `Modules` page
reads `IModuleCatalog` to show the dependency-resolved Bootstrap composition;
scene hierarchy order is never treated as the module initialization order.
