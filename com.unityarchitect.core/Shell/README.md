# Game project layer

This directory is the editable layer for the current game.

## New project setup

`Editor/Startup/ShellProjectSetup` runs once per editor load and changes nothing in a project that is set up. In a
new project it puts the shell's Bootstrap scene first in Build Settings, imports TMP Essential Resources, and, once
that import finishes, syncs Addressables from the manifests (`Tools/Unity Architect/Sync Addressables` does the same
by hand). The splash icon sync skips projects without `Assets/Game`.

## Runtime permissions

`Shared/Configs/GameRuntimeConfig.asset` is assigned to the Bootstrap composition root.
It selects `Production` or `Sandbox`, independently of Unity Development Build.
Production disables both effective permissions. Sandbox exposes independent
`EnableDebug` and `EnableDiagnostics` options. `EnableDebug` is a permission for
future game-specific debug consumers, not a logging switch. Diagnostics gates
its host, FPS launcher, page providers, log capture and QA data editors together.
Normal game services and their own configuration remain unchanged.

Bootstrap captures immutable `GameRuntimeOptions` once per composition; changing
the asset requires a new application session. New Game debug consumers use that
snapshot. Reusable modules receive only the permission they need, never this
Game-owned asset. Missing config fails composition with an actionable error;
new config assets default to Production, while this project's asset is Sandbox.

`LogConfig` remains independent. Compiler guards, platform SDK selection and
Unity Development Build retain their technical meaning. Runtime mode neither
enables compiled-out code nor switches store/server environments. Before shipping,
select Production explicitly; this asset is not an authentication boundary.

Builds never stop for the mode: a Sandbox build needs no Development Build tick. An Android App Bundle
built with a non-Production config logs a red error in the Console and still finishes, so a store upload
is caught by eye. Only an invalid runtime config stops the build.

The runtime config optionally links a `LogConfig` asset. An empty reference uses
Logging defaults (all levels enabled, UA source tag, no Editor colors). Assigning
an asset displays its existing Inspector inline; edits update that asset and its
settings apply in both modes. The Inspector shows Sandbox switches only in Sandbox; Production
stores their values but makes them ineffective, so switching back restores the
previous Sandbox choices.

## Privacy in Settings

The Settings popup's Account panel has a `PrivacySection` with a Manage button. It shows only when the advertising
consent provider reports `IsPrivacyOptionsRequired` (a GDPR player); pressing it reopens the provider's consent form.
Without Advertising, and always in the Editor, the section stays hidden. A game that rebuilds its own Settings popup
adds `PrivacySettingsView` and `PrivacySettingsPresenterBinder` the same way.

## Restore Purchases in Settings

A Restore Purchases button for a game's Settings popup, next to or instead of the one in the Shop. The Shell's own
popup does not have it; to add it:

1. Put an `ActionButton` in the popup (`localizationKey` `ui.shop.restore`).
2. Add `RestorePurchasesView` to `View`: **Row** is the object to hide, which may be the button, and **Restore Button**
   its `ActionButton`.
3. Add `RestorePurchasesPresenterBinder` to `MvpScope/Presenter`, assign the view and list the binder in the `ViewRoot`.

| Field of the binder | Meaning |
| --- | --- |
| Show On | `AppleOnly` (default) shows the row in iOS and macOS builds, and in the Editor on those build targets; `All` shows it everywhere. |
| Claim Wait Seconds | How long a restored pack may take to arrive after the store reports success (3). |
| Messages | The localization keys of the four results. |

While the store answers, the button is busy. The result is an in-app message: packs wait to be claimed, nothing to
restore, the request is sent (the store did not answer in time, such as during a long sign-in) or it failed. Restored
packs are not paid here: they wait for [Claim](Persistent/Runtime/IAP/README.md#restored-packs-claim) in the Shop.
Tests: `RestorePurchasesPresenterTests`.

## Structure

The shell is the core project's folder under `Assets/Game`. It goes scene, then function, then asset kind, like a
template's or a game's folder (see [Naming](../../../Documentation/Naming.md#folder-layout)).

| Folder | Holds |
| --- | --- |
| `Bootstrap` | `Bootstrap.unity`, application composition, lifecycle ownership and boot failure handling (`Runtime`); thin feature installers in `Runtime/Installers`, feature sets in `Runtime/FeatureSets`. `GameApplicationCompositionRoot` is the sole project composition root. |
| `Splash` | The Splash scene, its flow and presentation (`Runtime`), the `SplashScreen` prefab (`Prefabs`), `SplashConfig` and its `GameScene` (`Configs`). |
| `Persistent` | The Persistent scene and its shared service adapters, grouped by module (`Runtime/<Module>`); application banners and toasts (`Prefabs/ApplicationUi`), the tutorial overlay, project service configuration (`Configs/Services/<Module>`), and the Debug popup with its pages (`Debug`). |
| `Loading` | The startup and navigation Loading scenes, their flow and presentation, screens, `LoadingConfig` and their `GameScene` assets. |
| `Menu` | The Menu scene, screen and presenter, its UI Navigation catalog, and the popups it opens: `Settings` and `Shop`. |
| `Shared` | What several scenes use: route identity and navigation (`Routing`), startup conditions, scopes and steps (`Flow`, with assets in `Configs/Flow`), runtime options (`Configuration`), the scene catalog, base controls and text prefabs, fonts, UI audio and render pipeline assets. |
| `Editor`, `Tests` | Project setup and validation tooling; Edit and Play Mode tests mirroring the runtime folders. |

The Foundation `UnityApplicationBootstrap` owns lifecycle construction,
startup, cancellation, shutdown, and disposal. It invokes only the
Game-owned `GameApplicationCompositionRoot`, which discovers project feature
installers within its hierarchy, validates their `InstallAfter` contracts,
topologically sorts them, and completes all project registrations before the
service provider is built. Hierarchy and component order define neither
installation order nor runtime initialization order.

Where each file goes (the smallest owner of its users, the kind folders, `Shared` only for what several scenes use,
no catch-all folders) is [Naming](../../../Documentation/Naming.md#folder-layout) D13–D17.

Vendor-owned packages and generated provider paths keep their original layout
so upgrades and dependency resolution remain safe. A game-owned derivative may
move into its feature when licensing permits, but direct vendor content should
not be reformatted to match project conventions.

Prefer adding a config asset, flow step, or feature installer here. Only change
`Assets/UnityArchitect` when the improvement is generic enough to reuse in every
project.

The application shell lives in `UnityArchitect.Game` and project editor tools
live in `UnityArchitect.Game.Editor`. The shell boots to the Menu and contains
no gameplay. A game template adds its own project folder under `Assets/Game`, with its own assembly
and a `GameFeatureSet`; see [Templates and branches](../../../Documentation/Templates.md).

A gameplay feature provides these parts, all inside its own folder:

- A `GameFeatureSet` under `GameFeatures` naming the rest; run Sync Addressables after adding one.
- An installer prefab with its `GameFeatureInstaller`. Declare dependencies
  through `InstallAfter` and register feature services through the application
  builder.
- A play route and its scene, with an `IApplicationRouteContributor` for
  feature-owned content preparation and release.
- Its own input action maps and localization config.
- An `IPlayerProgressDefinitionContributor` registered with
  `AddSingletonToCollection`. Persistent progress calls every contributor
  when it builds the shared catalog.
- Its content and route scene in the owner's Addressables manifest
  ([which group](../../../Documentation/Tasks/Addressables.md)).
- When it gives the player something, grants through `RewardService` and, for
  a new reward kind, an `IRewardHandler` registered with
  `AddSingletonToCollection` (see `Persistent/Runtime/Rewards/README.md`).
- QA actions for the Debug popup as an `IGameDebugSection` (see
  `Persistent/Debug/Runtime/GameDebug/README.md`).
- Analytics it needs beyond what the shell tracks: user properties through an
  `ITrackingUserPropertySource`, a `FeatureTrackingInstaller` in its scene for
  popups (see `Persistent/Runtime/Tracking/README.md`).

A feature with obsolete save keys also registers an
`IPlayerProgressLegacyImporter` with `AddSingletonToCollection`. The Debug
page stages data from every importer into one draft for an untouched guest.
The shell commits the draft and import marker together and retains the original
saves.

### Replacing core or template logic

A game changes how a core or template service works by replacing it from its own installer (the installer prefab of
its Game-layer feature set). After every installer has installed, the composition root calls `ReplaceServices` on the
game's installers only:

```csharp
public sealed class GameRulesInstaller : GameFeatureInstaller
{
    protected override void InstallFeature(ApplicationBuilder builder, UnityApplicationContext context) { }

    protected override void ReplaceServices(ApplicationBuilder builder, UnityApplicationContext context)
    {
        builder.Services.ReplaceSingleton<ILevelWinInterstitial>(services => new GameWinInterstitial(...));
    }
}
```

- The service must already be registered as a single service, and it is replaced once; a second replacement, or one
  of a collection service (add to it instead), stops the start.
- Only services registered through an interface can be replaced in practice: callers resolve that interface. Each
  template lists the services it lets a game replace.
- A core or template installer that overrides `ReplaceServices` stops the start: only a game replaces services.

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

The Menu scene mounts `MenuCanvas/MenuScreen` from the prefab that `Menu/Configs/MenuScreenConfig` names (the
shell's `MenuScreen.prefab`); a game adds its own `MenuScreenConfig` to its feature set's configs to show its own
menu screen, usually a variant of the shell's.

The Splash scene mounts its screen from a prefab: `SplashScreenMount` shows the prefab that `SplashConfig`'s
`Screen Prefab` names, or the shell's `Splash/Prefabs/SplashScreen.prefab` when it is empty. A game changes the
splash look by pointing its own `SplashConfig` at its prefab; the prefab keeps a `SplashView` with its presenter
binder under a `ViewRoot` and no installer.

To give a game its own look for one of these screens, select the screen's config (`MenuScreenConfig`,
`ApplicationUiConfig` or `SplashConfig`) and run *Assets > Unity Architect > Customize Screen For Game*. It
creates a prefab variant of the screen at `Assets/Game/<Game>/<Scene>/Prefabs/<Game><Prefab>.prefab`, points the
game's config of that type at it (copying the config to `<Scene>/Configs/<Game><Config>.asset` when the game has
none) and lists the config in the game's feature set. A run on a screen the game already customized keeps its
variant. The screen field each config marks with `[ScreenPrefab]` is the one it sets.

### The shell's content as a sample

The core package ships the shell's scripts; its scenes, prefabs, configs, fonts and sounds come as the **Shell**
sample (a template ships its own the same way). A game owns them: **Create Game** in
[Game Setup](#game-setup) copies them in. After a package update, *Advanced > Package samples > Import And Move* brings
in what is new: Package Manager imports the sample into `Assets/Samples`,
then *Move Samples To Game* moves every file into `Assets/Game/<Game>/<same folders>` under its own name
(`Splash/Scenes/Splash.unity` becomes `Assets/Game/<Game>/Splash/Scenes/Splash.unity`): file names are Addressables
addresses, which configs name, so they stay. Moving keeps each GUID, so whatever pointed at the package's or the
sample's assets now points at the game's, Build Settings follow the moved scenes, Addressables are synced (a
package update that moved its content into a sample drops the entries of the files it no longer has) and the
scripts stay in the package. A file the game already has stays in the sample and is listed. The same
command runs on a selected sample folder from *Assets > Unity Architect > Move Samples To Game*.

The boot pipeline prepares and enters the Loading scene before loading
Persistent services, settings, Remote Config, and the configured initial route.
With Splash enabled, Splash
finishes its exit while the transition covers the screen; only then does the
scene lifecycle exit Splash and enter Loading. Without Splash, the same
transition reveals Loading immediately after its scene is ready, so persistent
service work never runs behind a blank cover. Required scene steps use bounded
timeouts and retries. A terminal boot failure keeps the screen covered and
shows the emergency quit overlay.

Player account sign-in, the connectivity check and the Remote Config refresh
run before `InitializePrivacyConsentGameFlowStep` by decision: the project
treats them as strictly necessary for operating the game. Analytics,
Advertising and IAP start only from `StartOptionalServicesGameFlowStep`, after
consent is resolved. When `PrivacyConfiguration` asks for the iOS tracking permission
([ATT](../../UnityArchitect/Modules/Privacy/README.md#ios-tracking-permission-att)), the three wait for the
player's answer or its timeout first. Moving a data-collecting service ahead of the consent
step requires the same explicit decision.

The reference purchase processor sells packs (`IAPPackPurchaseProcessor`, see
[IAP packs](Persistent/Runtime/IAP/README.md)): a purchase is granted through
Rewards and counted per pack before the store order is confirmed. The Shop is
the sample consumer: it lists the packs still on sale with store prices and
running sales. A game that sells a single durable entitlement instead assigns
`GameIAPPurchaseProcessorFactory` and reads it through the optional
`IGameEntitlement` service; either factory registers its own services through
`IGameIAPServiceContributor`.

Loading flow owns the admitted operation and its minimum display duration until
both settle; cancellation requests peer cancellation rather than abandoning work.
Readiness is specific to the current presentation attachment. Splash minimum
duration starts when enter completes. Presenters own animation lifetime until
settlement: caller cancellation can recover a visible presentation, but presenter
teardown cancels its animations and suppresses stale recovery. Views do not
restore destroyed Unity objects.

Initial route entry validates the prepared route and the loaded, activated,
initialized and entered startup-loading scene, then enters the route under the
startup loading screen: no black cover. Scene activation commits the route;
fading the loading screen out (after two frames, so the route's first layout has
settled) and unloading startup Loading are a separate handoff settlement. The
transition opens only if something else left it covered. A committed handoff failure remains observable and
blocks further routing. Caller cancellation after activation does not abandon
committed cleanup. Shutdown may cancel visual reveal while awaiting settlement.

Bootstrap first cancels and settles startup, then invokes registered shutdown
preparation participants. The navigator closes routing admission and drains
active and queued operations without releasing committed route leases. Bootstrap
activates a neutral scene when the initial scene has been released, then runs
the existing ordered shutdown handlers. Preparation or neutral scene failure
retains application ownership for explicit retry rather than releasing
dependencies prematurely.

Open `Tools > Unity Architect > Startup > Startup Settings` to tune Splash,
Loading, and transition timing together. It edits the configs the project runs
with: a feature set's `SplashConfig`, `LoadingConfig` or `TransitionConfig`, or
the shell's own. In a game the shell's configs arrive with the `Shell` sample and
are the game's once moved in (see [The shell's content as a sample](#the-shells-content-as-a-sample));
**Create Game Copy** is for a config the game has not moved in yet: it copies one into the folder Game Setup would
use (`<Scene>/Configs`, or `Shared/Configs` for a shared or persistent config, D13) under `Assets/Game/<Game>`, named
`<Game><Name>`, and adds it to the game's feature set, which then replaces the shell's.
The seamless visual handoff action writes one opaque color to the Unity Splash
background and `TransitionConfig.OverlayColor`, which the transition overlay
takes at startup; validation requires the transition to start covered and both
colors to match. Keep the platform-native Android/iOS launch screen visually
aligned with this color when configuring a device build. Asset writes are
disabled during Play Mode, compilation and import.

## Game Setup

**Tools > Unity Architect > Game Setup** (also on the Architecture Dashboard) makes a new game in one step: type its
name, choose what it starts from (*Empty game*, or *Sample Game*: the template's example, with its name in brackets
when there are several) and press **Create Game**. It

1. copies the content samples of the installed `com.unityarchitect.*` packages into `Assets/Game/<Game>` and the
   chosen example, scripts included, into `Gameplay/<Example>`; each file keeps its name and GUID, and a file the
   project already has, also one it moved elsewhere, is left alone;
2. once the scripts compiled, creates `GameFeatures/<Game>FeatureSet` with Layer `Game` (the example's own feature
   set becomes it) and makes the example's Addressables manifest one a build carries;
3. puts Bootstrap first in Build Settings, assigns the game's render pipeline asset when the project has none, turns
   Run In Background on and syncs Addressables.

What it did shows under the button. A copy that fails deletes what it wrote. The button stays off, with the reason,
when the name is not PascalCase, the project holds another game or the game is already created. An agent runs the
same through the `game.create` command.

**Advanced: bring in single files** is for a game that exists. *Package samples* imports one sample of a base package
again after an update ([The shell's content as a sample](#the-shells-content-as-a-sample)); the rows below it copy
single assets into `Assets/Game/<Game>`:

- **Example**: every asset of a template's example (a feature set of layer
  Example), under the area the example sits in, such as `Gameplay`, with the
  example's name replaced by the game's (`<Example>Config` → `<Game>Config`).
- **Template**: the configs a template's feature set lists and the configs its
  installers hold, with the assets they reference.
- **Shell**: the service configs and the Runtime, Splash, Loading and
  Transition configs, into `Shared/Configs` or `<Scene>/Configs`.
- **Package**: the sample configs in the `Configs` folder of each installed
  Unity Architect package (such as Adjust's config and analytics provider),
  into `Shared/Configs/Services/<Module>`. They are not added to the feature
  set: list them where they belong, such as in the composite analytics provider.

Each copy gets a new GUID; references between copies, including bare GUID keys
such as a popup catalog's, move to the copies. The game's feature set
(`GameFeatures/<Game>FeatureSet`, created when missing) lists the
copied configs and takes a copied example's installers, localization, input
actions and popup catalogs; the game's Addressables manifest lists each copy in
its source's group. Nothing the game already lists is removed or swapped.

`Editor/<Game>GameSetupRecord` keeps each source, its copy and both hashes, so
every row shows a state and only **Missing** rows are created:

| State | Meaning | Action |
|---|---|---|
| Missing | not copied | Create (after a preview) |
| Unchanged / GameEdited | copied; the game may have edited it | none |
| TemplateUpdated / BothChanged | the source changed since | Replace: keeps the copy's GUID, blocked while git shows uncommitted changes to the copy |
| CopyDeleted | the game deleted its copy | Copy Again, under the old GUID |
| GameHasOwn / NameTaken | the game has its own config of that type, or a file sits at the target | Link records the game's asset; never overwritten |

A failed run deletes every file it wrote. Commit the record with the game.


## Application routing

### Navigation timing

With Info logging enabled for `ApplicationRouteNavigator`, each executed route
change emits one `[NavigationTiming]` summary through the existing log service.
No build flag, new config, per-frame sampler, or direct Console bypass is added.
Enable the appropriate Info level/source in the effective logging configuration,
then run Menu → Gameplay → Menu twice to compare first-entry and repeat costs.

- `loadMs`: target scene loading before preparation.
- `prepareMs`: scene activation/initialization and route contributors.
- `commitMs`: active-scene handoff, including exit/enter callbacks.
- `releaseMs`: with a loading scene, source-route release before the target loads.
- `cleanupMs`: without a loading scene, source-route release after the commit.
- `coverMs` / `revealMs`: transition cover, and the final fade (loading screen or transition).
- `loadingOwnerMs`: optional loading-owner entry and its fade in.
- `totalMs`: elapsed navigation work, excluding waiting for the navigation lock.
- `coveredMs`: sum of fully covered intervals before reveal starts, excluding
  fade animations. On failure/cancellation it is `-1` (not measured reliably).
- `outcome`: completed, failed, or canceled; `recoveryMs` appears on error paths.
  A failed stage includes its elapsed partial work. Cleanup/reveal errors already
  handled internally remain separate error logs; completed is not an assertion
  that those logs are absent.

Durations are wall-clock milliseconds, not CPU costs or frame times. They can
locate a long wait but cannot establish 60 FPS or distinguish a stalled frame
from many responsive frames. Use Profiler/device evidence for that distinction.
When Info is disabled, no timing object or summary string is constructed.

### Navigation with a loading scene

The loading screen is the transition; the black cover is not used:

1. The loading scene loads and its screen fades in over the source route.
2. The loading scene becomes active: the source exits and lighting changes only once the screen is covered.
3. Open popups close (`IUIPopupService.DismissAllAsync`, keeping the queue for the next screen).
4. The source route is released (`ReleaseOnExit`) and unused assets unload, completely, before the target load
   starts: Unity queues every scene operation behind a scene that waits for activation, so unloading during
   the target load would hang.
5. The target loads, prepares and becomes active.
6. After two frames the loading screen fades out, then its scene unloads.

A fade step is capped at 1/30 s, so a long first frame does not finish the fade at once. Restart follows the
same order. If the target fails after the source was released, the source is loaded again under cover. Keep
the loading canvas above every popup and overlay canvas (the shell uses sort order 950, under the transition's
999). An object a scene's `Awake` creates lands in that scene, so it is unaffected.

Without a loading scene (null), navigation keeps the transition flow below: the source stays visible while
the target loads, the transition covers preparation and commit, the source is released, and the transition
opens.

The Routing Config Inspector places **Route Overrides** below Routes. Each entry
selects a registered From route, a To route, and an optional GameScene override. Unlisted pairs
use the configured Navigation Loading scene. Entries are directional: an override
for Menu → Gameplay does not change Gameplay → Menu. The list controls
presentation, not which routes navigation is allowed to reach.

- An assigned Scene Override uses that `GameScene` for the pair. Register it
  in the Scene Catalog and author its loading presenter/binder using the same
  `ILoadingFlow` readiness contract as the default navigation loading scene.
- A null Scene Override uses the existing null-loading flow, just like a null
  Default Loading: it keeps the source visible during inactive loading, then uses
  the shared cover/reveal transition for preparation and commit.
- **Custom Timing** gives the pair its own **Cover Duration** and **Reveal Duration** (seconds, 0 cuts at once)
  in place of `TransitionConfig`'s, for every cover and reveal of that navigation. With a loading scene the
  loading screen's own show and hide durations apply instead. Pairs without it, startup and restart keep
  `TransitionConfig`'s times. A listed pair still chooses its loading scene from Scene Override, so to change only
  the timing of a pair that should keep Default Loading, assign Default Loading's scene as its Scene Override. A
  game lists its pairs in its `GameFeatureSet`'s **Route Overrides**.

Duplicate pairs, self-pairs, unregistered endpoints and loading scenes owned by
startup or a route are rejected during validation. The chosen loading scene is
released on success and on pre-commit recovery. Startup keeps its separate loading
owner. Existing assets with no overrides retain their previous navigation flow.

`Shared/Configs/Flow/ApplicationRoutingConfig.asset` selects the required
startup-loading owner, an optional navigation-loading owner, the initial route,
the complete route registry, and normalized relative weights for scene loading,
route preparation, and route commit progress. Each `ApplicationRoute` holds a
stable lowercase slash-path id, a direct `GameScene` reference, a localized
navigation message key, and an explicit retention policy. Use ids such as
`menu`, `gameplay`, or `mode/<name>`; consumers still select route assets
directly rather than entering those ids as strings. In a player build, content
in an Addressables bundle holds its own copy of a route asset that the built-in
Bootstrap scene registers, so the navigator resolves a requested route to the
registered instance by id before comparing routes by reference. Keep an id stable after
shipping because future save, analytics, or deep-link consumers may treat it as
a data contract. The current initial route is Menu, but changing it to a hub,
world, gameplay, or another valid route does not change Bootstrap or GameFlow
code.

`BootstrapSceneRoot` groups installers under `CoreFeatures`,
`ApplicationFeatures`, `GameFeatures`, and `DevelopmentFeatures`, while camera
and transition objects live under `ScenePresentation`. These groups document
ownership only; `InstallAfter` remains the sole source of installer ordering.

GameFlow only loads, prepares, and enters the configured initial route.
`IApplicationRouteNavigator` owns every later route handoff: suspend input,
prepare the target and its contributors, commit the active scene under
transition cover, release the exited route according to its retention policy,
then reveal. When a navigation-loading owner is configured, it becomes the
temporary visual owner and displays progress. When it is omitted, the source
route remains visible while the inactive target scene loads. The shared
transition then covers target activation, preparation, contributor work,
active-scene commit, and source release so source and target presentation are
never simultaneously exposed. Failure before commit restores or preserves the
previous route owner, releases partial target ownership, and reveals the
transition.

A route has two kinds of extension, run in this order:

```
content  IApplicationRouteContentLoader.LoadContentAsync  data the scene reads while it initializes
load     target scene loads
prepare  scene activates and initializes (scene services resolve the loaded content)
         IApplicationRouteContributor.PrepareAsync         work on the initialized scene, e.g. level instances
commit, cleanup, reveal
exit     contributor leases (reverse) -> scene unload -> content leases (reverse)
```

Put route-only configs and catalogs behind a content loader instead of registering them at boot: they load
with the route and are released after its scene unloads. If the scene fails to load, the content is released
at once; if the scene fails to unload, the content stays with it until shutdown.

Features extend route preparation through ordered
`IApplicationRouteContributor` registrations and return a non-null
`IApplicationRouteLease` for each successful preparation. A returned lease
transfers ownership even when cancellation has been requested; contributors
settle untransferred resources on failure. The navigator releases transferred
leases in reverse order and preserves pending cleanup ownership. Gameplay uses this seam
to instantiate and release its level content; it no longer owns scene,
transition, loading, or input-suspension orchestration. Use
`ReleaseOnExit` for ordinary screens or modes and `RetainUntilShutdown` only
for a deliberately warm route whose scene and leases should survive route
changes.

UI Navigation remains a separate, nested concern. Screens and popups still
use their existing catalogs and scopes inside the active route. Persistent
Application UI remains outside route lifetime for banners, toasts, and global
conditions. A shared HUD or chat surface may live in a retained route or a
feature contributor when its lifetime matches that route; it should move to
Persistent only when it must outlive every route.

## Scene catalog editor

Open `Tools > Unity Architect > Scenes > Scene Catalog` to search catalog
entries and open, ping, or play their Addressable `SceneAsset`. The editor
resolves the catalog address through Addressables settings, reports missing or
duplicate addresses, and exposes the same actions in `SceneCatalog` and
`GameScene` inspectors.

Use `Create Scene` in the same window to create the scene file,
`UnitySceneRoot`, optional local/shared service scope, Addressables entry,
`GameScene` config, and catalog registration in one validated operation.
`Register Existing` applies the same setup to an existing `SceneAsset`.
Unresolved catalog entries expose `Repair Setup`, which keeps their runtime id,
address, and persistence policy fixed while reconnecting the selected scene.
All authoring actions run a duplicate/path preflight, are disabled during Play
Mode, and roll back assets and Addressables/catalog mutations when setup fails.
The wizard does not add startup steps automatically; scene ownership in
GameFlow remains an explicit project decision.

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
Use `Export Manifest` on the Validation tab to write the same analyzed assembly,
module, dependency, Scene Catalog, scene-composition, GameFlow, type-to-source,
and validation facts to
`Library/UnityArchitect/Architecture/manifest.json`. The generated manifest is
local cache data and must not be committed. The same export is available from
`Tools > Unity Architect > Architecture > Export Manifest` and through
`Game.Editor.ArchitectureManifestExporter.ExportForAutomation` for deterministic
local tooling. A schema upgrade refreshes the manifest once after the next
Editor domain reload; normal asset changes require an explicit export.

When `GameRuntimeConfig` runs in Sandbox with **Enable Diagnostics** on, tap the FPS text in a screen corner to open
the safe-area-aware Runtime Debug Hub ([Diagnostics](../../UnityArchitect/Modules/Diagnostics/README.md)). Its
pages cover app health and startup, device, time, localization, scenes, settings, save data, remote config, player
progress, audio, resources and logs.
Destructive actions require a second tap within three seconds (`DiagnosticsUiConfig`). Internal module correctness
probes belong in tests or logs instead of permanent phone UI.

`InputFeatureInstaller` in Bootstrap installs the Input module with the shell's
`Persistent/Configs/Services/Input/GameInputActions.inputactions` (map `Menu`: `Start`, `Back`). A game adds its
own maps through its feature set's **Input Actions**; they are combined with the shell's at startup.
`Persistent/Scenes/Persistent.unity` owns the one application-level `EventSystem` and `InputSystemUIInputModule`
used by transient scene Canvases; individual screens and popups must not create another input bridge. Game action
names stay in the game's maps, never in the shell's.

Logging is configured by `Persistent/Configs/Services/Logging/LogConfig.asset`. The master
switch disables all output, while each level can be filtered independently.
Its custom inspector provides bulk level controls. Bootstrap requires the
config and registers one `ILogService` for the application. Runtime consumers
may log without a source, derive one with `For<T>()`, or override it with
`ForSource(string)`; all scopes share the same immutable startup filter.

The `Startup` page shows the current/last GameFlow state, total duration,
attempt counts, recent step durations, retry/continue actions, and the last
error. It also shows weighted progress, the active operation, maximum main
thread time, frames over 16.7/33.3 ms, and startup GC allocation. Frame and GC
sampling only runs in the Editor or a Development Build; use a target-device
Development Build for cold-start comparison before tuning splash, loading
minimum time, transition duration, or startup work.

The `Time` page safely controls pause and time scale. The `Localization` page
switches locale and checks real key resolution. The
`Resources` page can load, instantiate, preload, rent, return, and release
Addressable content by key. Debug controls only cancel or release resources
they own. Pool preload/rent operations use commit-or-rollback ownership so
cancellation after instantiation cannot orphan an Addressable instance or lose
an inactive pooled object. The editor dashboard's `Modules` tab remains the
place to inspect compiled module composition.

Localization content is configured in `Persistent/Configs/Services/Localization/LocalizationConfig.asset` and
installed by `Persistent/Runtime/Localization/LocalizationServiceInstaller` inside the Persistent scene.
Keep stable localization keys in code. The custom inspector supports key/value
filtering and shows locale coverage; validation requires the fallback locale to
contain every catalog key. Tables may later move to Addressables or a remote
source without changing `ILocalizationService` consumers.

Remote Config local defaults are configured in
`Persistent/Configs/Services/RemoteConfig/RemoteConfigDefaults.asset` and installed by
`Persistent/Runtime/RemoteConfig/RemoteConfigServiceInstaller`. The reusable Systems service owns
immutable typed snapshots and uses the fallback order
`Remote -> Cache -> Local Defaults`. Cache data is stored through `ISaveService`;
a corrupt or unavailable cache leaves local defaults active. `RefreshRemoteConfigGameFlowStep` has a five-second
timeout and failure mode Continue: a provider failure or timeout is not retried at startup, and GameFlow continues
with the committed fallback snapshot.

Provider SDKs implement `RemoteConfigSourceAsset` in the Unity platform layer
and are assigned to the `RemoteConfigConfig` a game supplies in its feature set. The shell's own config has no
provider, so startup loads cache/defaults without contacting the network. Typed keys remain provider-neutral for app
consumers.

The shell ships with no advertising, analytics or remote config provider and needs no third-party SDK. Without an
`AdvertisingConfiguration` or an analytics provider factory, the Advertising and Analytics installers register
nothing; Tracking, Rewards, Tutorial and optional startup ask for those services optionally and skip them. A game
that uses a provider installs its package and lists its `AdvertisingConfiguration`, analytics provider factory or
`RemoteConfigConfig` in its feature set's Configs.

Bootstrap contains only services required to construct the application and load
the first flow scenes. Save, Settings, Remote Config, scheduler, network
status/retry, localization, Addressable GameObject pooling, and audio live in
the Persistent shared scene scope. `LoadSettingsGameFlowStep` runs after
`LoadPersistentServicesGameFlowStep`, so it resolves Save and Settings from that scope.
`RefreshRemoteConfigGameFlowStep` then resolves the Persistent Remote Config service
before Menu loading begins. After that, Remote Config refreshes in session only
when the app resumes at least 12 hours after the last refresh (Firebase's
production minimum fetch interval). New values write straight to gameplay
Variables, so `RemoteConfigResumeRefresher` waits until the player is on the
Menu route, not navigating, and online. A failed startup fetch is also retried
by Analytics connectivity recovery when the connection returns.

Optional Advertising, when the game supplies it, starts after the first frame. If that start fails (for
example an offline launch, where consent cannot resolve) or ends unable to request ads,
`AdvertisingRecoveryCoordinator` retries when the connection returns or the app
resumes online, at most every 30 seconds.
Settings are included in the active player's game checkpoint through
`GameSettingsProgressSynchronizer`. It captures applied settings before a progress
save and restores them when progress data is applied. Cloud save therefore uses
the common game snapshot, including settings, rather than a separate list of
cloud settings keys. Accepting a cloud load uses the existing route-init restart
boundary so runtime consumers reinitialize against the restored data.

`IGameSettingsPersistence` retains the versioned local settings path for legacy
loading and compositions without the progress synchronizer. With the synchronizer
installed, saving delegates to the progress owner. Unsupported settings schemas
block capture rather than overwriting incompatible data. Changes are debounced
using `GameSettingsPersistenceConfig` (500 ms by default); going to background
starts a pending save at once and shutdown flushes dirty state. Local persistence timing is separate from cloud
autosave policy. Observer failures are isolated and logged. The Settings debug page shows persistence state,
dirty/write flags, the last save and the last error, and has a Save Now button.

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
languages, reset-to-defaults, and persistence state with Save Now on device.

Settings Manager and the defaults Inspector use the selected LocalizationConfig
and QualityConfig as the source for their pickers and validation. These Editor
selections do not change runtime installer references. Only a unique asset is
automatically selected; ambiguous owners require an explicit typed selection.
Missing or empty IDs remain visible and unchanged until a valid choice is made.
Invalid/empty configs show an actionable message and cannot supply choices.
The selection is checked against the current config before applying with Undo.
Locale/preset lists and Inspector validation refresh outside repaint after owner
changes, asset changes, dirty-count changes and Undo/Redo. All defaults edits,
import and reset are read-only during Play Mode, compilation and import.

A popup that shows music, sound and vibration as on/off switches instead of sliders adds
`SoundSettingsView` (three `IToggleView` fields, such as `UGuiSwitchView`) and
`SoundSettingsPresenterBinder`, and lists the binder in its `ViewRoot`. A switch that is on means a volume
above zero; turning it on sets full volume. The settings persistence saves the change on its own debounce, so
the popup needs no Save button. Any popup can carry the block, the gameplay pause popup included.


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

Loading progress is driven by `IGameFlowProgress`; the localized Message text
prefab owns the default `ui.loading.progress` key and receives the numeric
percentage argument. `ILoadingFlow.ReportProgress` may explicitly replace that
key for a navigation operation, while internal GameFlow diagnostic messages are
never treated as localization keys. Current boot weights exclude Splash,
Loading preparation, and transitions. Loading
Work uses relative weights `0.15` for Persistent services, `0.05` for settings,
`0.10` for Remote Config, `0.60` for initial-route content, and `0.20` for
preparing its scene services/presenters. GameFlow normalizes the total
automatically. Future
long-running steps should report intermediate progress through their
`GameFlowContext`.

`LoadInitialRouteGameFlowStep` forwards initial-route scene progress through
GameFlow. Later navigation reports progress through
`IApplicationRouteNavigator` only when its optional Navigation Loading scene is
configured. Its scene-load, route-preparation, and commit weights are configured
on `ApplicationRoutingConfig` and normalized automatically; the final commit
weight keeps the display below 100% until the new route owns presentation. The
loading screens render progress as localized text plus an `Image.fillAmount`
horizontal bar. `StartupLoadingView` remains static, while
`NavigationLoadingView` owns only its rotating indicator. Each scene composes
`SceneRoot/Canvas/<LoadingScreen>`. Each screen or popup keeps its feature View
and localization on `View`, visual content below `View/VisualRoot`, MVP
lifecycle on sibling `MvpScope`, and its binder below `MvpScope/Presenter`.
`ViewRoot` and `UnityMvpUiScopeParticipant` remain together on `MvpScope` so
Presentation does not depend directly on MVP.

Every scene-level root Canvas uses the adaptive `Expand` scaler with
orientation-specific reference resolutions. Nested or override Canvases do not
own global scaling. Full-screen backgrounds remain direct `VisualRoot`
children, while only inset content belongs below `SafeArea/Content`; an
edge-to-edge visual therefore does not need an Ignore Safe Area component.

Persistent follows a one-module/one-GameObject/one-installer convention. A Unity
host, when required, stays on the same GameObject as its installer; pure C#
services have no dummy host. See `Persistent/Runtime/README.md` for the complete
hierarchy, lifetime, naming, and Bootstrap-boundary rules.

Persistent installer order is topologically sorted from each installer's
`Dependencies`; scene hierarchy order is presentation only. Lifetimes initialize
in dependency order and shut down in reverse order.

Persistent also owns `ApplicationUi`, a separate `UnityUIScope` rendered above
route UI and below the transition overlay. It uses the existing Persistent
`EventSystem`, adaptive canvas scaling, and safe area. Banner and toast surfaces
are project-owned pooled templates whose authored severity objects and motion
profiles stay configurable in their prefabs. The notification config owns
concurrent visibility, transient lifetime, and overflow policy; runtime code
does not impose colors, sprites, dimensions, offsets, or durations. HUD, chat,
route screens, and route popups remain with their route or feature.

Tune Diagnostics permission in `Shared/Configs/GameRuntimeConfig.asset`, and initial
visibility, UI scale, and value refresh rate in
`Persistent/Configs/Services/Diagnostics/DiagnosticsUiConfig.asset`. Production disables
the hub. Add a project-specific page by implementing `IDebugPageProvider` and
registering it in `DebugFeatureInstaller`; no renderer changes are required.
Keep each provider in its own file under `Persistent/Debug/Runtime/Debugging/Pages`; shared
resolution helpers stay in `Persistent/Debug/Runtime/Debugging`. This keeps feature diagnostics
independent and avoids a single debug-provider file growing with every module.

On device, the hub supports search by control name or live value, compact
portrait layout, explicit refresh, and copying the selected page as a text
snapshot. The footer can expose lightweight FPS and allocated-memory context.
In Editor, `Tools/Unity Architect/Architecture Dashboard` can filter modules and
assemblies, show validation issues only, copy a validation report, and export a
machine-readable architecture manifest for local tooling.

The `Health` runtime page probes Core, Bootstrap, and Persistent services
independently and reports `READY`, `MISSING`, or `ERROR`. Detailed module
composition stays in the Editor Architecture Dashboard; scene hierarchy order
is never treated as the module initialization order.

## Base presentation proof

`Shared/Prefabs/Text/LocalizedText.prefab` combines TMP with
`UnityLocalizedText`; each game or feature may create a variant for its own
material, size and layout. The prefab carries no font profile: texts take the
profile `LocalizationFeatureInstaller` registers, which a game replaces through
its feature set's Configs. The shell's own profile is loaded by address at startup
(`LoadFontProfileGameFlowStep`, before the Loading scene), so no scene refers to its fonts. `UnityLocalizedText`
implements the Presentation text contract, so controls use the prefab without
depending directly on Localization. Each Screen, Popup, or view root owns one
`UnityUIScope` and one automatically discovered `UnityLocalizationScope`.

`Menu/Prefabs/MenuScreen.prefab` is the Game-owned resident
`screens/menu` navigation target. It owns its CanvasGroup, navigation lifecycle
bridge, `UnityUIScope`, Localization and MVP participants while nesting the
shared `LocalizedText.prefab` for its localized title and the shared
`ActionButton.prefab` for Settings. `Menu/Scenes/Menu.unity` places that
prefab under the application Canvas and composes one local scene service scope
with `UnityUINavigationInstaller`. Its Additional Targets list is empty:
resident screens beneath `MenuSceneRoot` are discovered automatically, so
adding a future resident screen prefab to that root does not require a second
manual registration step.

`Menu/Settings/Prefabs/SettingsPopup.prefab` is Game-owned
Addressable content, not a second resident screen.
`Menu/Configs/MenuUINavigationCatalog.asset` maps route `settings` to
`SettingsPopup` with KeepAlive and no preload.
The Menu presenter requests it through `IUIPopupService`; the Settings
presenter dismisses it through the same contract. The Menu scene supplies a
dedicated `PopupRoot`, while the navigation provider owns instantiation,
sorting, scope entry and exit, KeepAlive reuse, and final resource release.

The popup owns one `UnityUIScope`, one navigation lifecycle bridge, and
separate Localization and MVP participants. Its semantic hierarchy is
`ViewRoot/Panel` with `Header`, `Content`, and `Footer`; the content groups
Audio, Feedback, Preferences and Privacy sections, a Notifications row and an Account panel instead of exposing a
flat list of technical labels. Notifications, Privacy and Account each have their own presenter binder beside
`SettingsPresenterBinder`. It composes shared Slider, Toggle, ActionButton and LocalizedText prefabs;
it does not copy their component stacks. The presenter binds master, music,
and sound volume, vibration, language and quality values, reset, explicit
save, save status, and close behavior. Repeated save or close input is
serialized, failures restore interaction and log through the central logging
service, and presenter listeners exist only while the popup is active. Runtime
setting changes continue to flow through `GameSettings`, so the existing
Audio, Haptics, Localization, and Quality synchronizers remain the application
owners of their effects.

For another scene, the shortest adoption path is: add one local UI Navigation
installer, keep normal screens beneath the same scene root, assign a dedicated
popup root, and assign one or more navigation catalogs. Popup prefabs remain
Addressable and self-contained under a valid scope; no per-popup manual scene
registration is needed. Game- or package-specific variants extend the shared
atoms by prefab composition and presenter binders rather than introducing a
hard dependency from base Presentation to UI Navigation or Game.

A result popup follows the payload boundary instead of using a shared mutable
repository as a mailbox. The feature that produces the result records it in its
own route-scoped repository first, then passes the immutable result in a
`UINavigationRequest`. The popup's navigation target validates and prepares that
typed payload before visual ownership changes; its presenter renders the prepared
value and retains it only for locale-driven rerendering. Persistence belongs to
the owning feature scope, while one presentation request carries one immutable
result.

`Shared/Prefabs/Controls/ActionButton.prefab` keeps the Unity Button
transition at `None` and composes custom unscaled motion,
presentation-neutral busy state, semantic click feedback, and a nested
instance of `Shared/Prefabs/Text/LocalizedText.prefab`. The nested
instance owns button-specific layout,
typography, and localization-key overrides while inheriting compatible shared
text changes. Busy disables interaction and uses the shared motion tint while
preserving the label; projects that need a spinner add an optional indicator in
a prefab variant. Tune shared motion in
`Shared/Configs/ActionButtonMotionConfig.asset`; create project or feature
variants for visual differences instead of editing Foundation code.

Only the shared Toggle and Switch prefabs include
`UGuiToggleVisualStateView`. Their native Toggle components remain input/state
bridges with root transitions set to `None`; the focused view owns replaceable
track/background sprites, optional tints, and checkmark or indicator activation
for exactly Off, On, and Disabled. To replace
placeholder art, create a prefab variant, assign sprites in its Image Bindings,
enable `Override Sprite` only for states that differ, and use Object Bindings
for separate icons or art roots. In Edit Mode, changing the preview state on
the visual-state component immediately updates the full Toggle or Switch,
including the Switch handle position. Preview uses the runtime view path, is
Undoable, and is disabled in Play Mode.

ActionButton keeps its dedicated unscaled motion and root transition `None`.
Slider and TMP Dropdown use their native selectable transitions, and the
virtualized list owns no control-level visual state. Replace their project art
through prefab variants or nested child objects without adding a generic state
component to every control.

`Shared/Prefabs/Collections/VirtualizedListView.prefab` is the shared
UGUI starting point for large, fixed-height vertical collections. Its inactive
item template is a nested `LocalizedText.prefab`; runtime binders configure the
reused row for a data index while the list keeps only visible rows plus
overscan instantiated. Feature-specific rows should create a prefab variant or
replace the template, not add feature behavior to the Foundation component.

Build reusable UI composites from nested shared prefab assets instead of
copying their serialized component stacks. This keeps fixes and compatible
defaults propagating through prefab inheritance. Plain layout-only containers
do not need a prefab until they own a reusable contract, configuration, or
behavior.

`Persistent/Runtime/Presentation/UiSensoryFeedbackServiceInstaller` registers the
game-owned sensory adapter.
`Persistent/Configs/Services/Presentation/UiSensoryFeedbackProfile.asset` maps semantic
cues to catalog-selected Addressable audio and optional haptics. The current
Confirm cue uses `SfxButtonTap`; the clip is project content under `Shared/Audio/Sfx`.
Click haptics are off in the shipped profile: Android's pattern fallback is a
vibration pulse, which feels heavy on every press. Enable a binding's haptics
only for cues that warrant it. Every profile sound is preloaded while the
startup loading screen is visible and stays resident for the Persistent scene,
so a press does not load or release its clip.

The Menu presenter maps the Menu input `Back` action (Android back, Escape,
gamepad East): it closes the top popup, and on the root Menu screen it moves
the app to the background, as Android expects.
Place `UGuiButtonSensoryFeedback` below the owning `UnityUIScope`; generated UI
Navigation popups create and drive that root scope automatically.

### Core infrastructure budgets

Select `CoreInfrastructureFeatureInstaller` in Bootstrap to configure application
dispatcher capacity (1024), operation count (64), cooperative time budget (1 ms),
and scheduler callbacks per Update (64). Invalid values fail before service
registration. Existing components without these serialized fields retain defaults.
Changes apply when the application is rebuilt; they do not retune a running game.
Persistent's `SchedulerServiceInstaller` remains a separate scoped scheduler with
its own budget. Keep consumer service scope explicit when choosing which to tune.


### GameFlow observation and navigation telemetry

LoadingPresenter preserves synchronous GameFlow progress delivery on its
presentation thread. Worker-thread notifications are coalesced into a queued
delivery that reads the latest snapshot on that thread and rechecks teardown
before accessing the Unity view. Explicit navigation messages remain separate
from internal GameFlow telemetry. Direct presentation operations remain
main-thread operations.

Navigation timing is optional. A failing logging-level check disables timing
for that navigation rather than preventing the route operation. Summary
logging remains best effort, with existing elapsed-time fields and coverage
boundaries preserved. Disabled Info logging does not allocate a timing object.
This observation path does not change route commit, cleanup, or visual
handoff ownership.

### Editor Startup Timing

The Architecture Dashboard Startup Timing tab reports recognized successful
SceneTiming and SplashTiming operations from the latest Editor Play session
(up to 150 samples). Required completion and identifier tokens must be valid.
Malformed samples are excluded; absent measurements are not evidence of zero
duration. The summary reports the slowest operation by category rather than
summing potentially overlapping operations. Copy Report escapes CSV sample
fields. This is an Editor-only view of existing logs, not a runtime profiler
or total startup-duration measurement.
