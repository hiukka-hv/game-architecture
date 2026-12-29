# Changelog

All notable changes to this template. Package versions are listed in the root README and in `Tools/UnityArchitect.Packaging/packages`.

## [Unreleased]

### Fixed
- UI: the safe area and canvas scale components skip a frame whose screen size is 0 instead of logging an error, as
  Unity reports it while the Game view changes size.
- Game Setup: **Create Game** makes a new game in one step (content, example, feature set, Build Settings, render
  pipeline, Addressables), and the window lists only the base's own packages, a template's example as
  *Sample Game*; single files are under *Advanced*.
- Docs: `Documentation/Tasks/Addressables.md`, which group an Addressable asset goes to and how to keep fonts, atlases
  and configs from being copied into several bundles.
- Docs: *A game* in `Documentation/Templates.md` is the one guide for starting a game, with the empty project, the
  registries, the SDK versions and the per-game files; the root README points to it.
- Adjust: the analytics provider starts on the main thread also when a provider before it failed on another one.
- Shell: `ApplicationUi.prefab` no longer lists a component that does not exist, and the button sound is
  `Shared/Audio/Sfx/SfxButtonTap.wav` (address `SfxButtonTap`, was `Click`).
- IAP: purchase reports the backend could not take are sent again after startup, a reconnect, a resume and a growing
  delay; one that keeps failing no longer holds back the others, and none is dropped while Remote Config is not loaded.
- Startup: a step's timeout counts running time, so leaving the app during loading no longer fails the step.
- Levels: a level whose win could not be saved can be played again (`LevelFlowBase.RetryAsync`, `PlayAsync`).
- Tutorial: a step that allows only its target lets taps through, with a warning, when the target is not found for one
  second (`TutorialOverlay` **Missing Target Seconds**).
- Ads: failed starts, loads and shows are logged with the placement and the network's error code.
- Remote Config: a value of the wrong type keeps that key's default and is logged; the other keys take their new values.
- Scenes menu: **Play or Stop** starts through Bootstrap from any open scene; Unity's Play button still plays a scene
  outside the catalog on its own.
- Startup Settings: **Create Game Copy** puts the copy where Game Setup does (`<Scene>/Configs`, or `Shared/Configs`
  for a shared or persistent config) instead of a `Configs` folder at the game's root (D13).
- Docs: module, shell and root READMEs match the code again (bundles over git, debug hub access, remote config
  timeout, settings debug page, scene mounts, provider recovery); the removed agent query tool is no longer cited, and
  D35 no longer asks for an architecture manifest no tool reads.
- Automation: `prefab.check` no longer reports the names Unity gives inside a Dropdown template, a Slider or a
  Scrollbar; their tap sizes and texts are still checked.
- Automation: `addressables.register` accepts a prefab `popup.create` just added to the group; the new entry no
  longer counts as one no manifest lists.
- Ads: a game opened offline gets ads once the connection returns, also when MAX first reported an unsuccessful start.
- Ads: AppLovin MAX keeps retrying a failed load instead of stopping after about a minute; a rewarded request with no ad ready starts a load.
- Adjust: AppLovin MAX ad revenue reaches Adjust (source key `applovin_max`; an old `max` entry still matches).

### Changed
- Docs: how a part attaches itself, how parts connect, when to inherit and what goes in a config (Features H8–H11, with
  a SOLID table); a plan lists its parts first and the finished work is compared with that list (Workflow); a part
  with its own behavior gets its own prefab even when used once.
- Docs: `Documentation/Prefabs.md` (K1–K16: splitting a big prefab, reusing its parts, instance, Variant, config or
  subclass, where each value is set) and `Documentation/UnityScripts.md` (L1–L13: `Update`, `enabled`, showing and
  hiding, lifecycle, pools, async); `AGENTS.md` asks for the table of parts in every plan and compares it at the end.
- UI layout: F42, a text that changes many times a second does not use Auto Size.
- Docs: one reading of a variant everywhere (a class when it behaves differently, an asset when only its values differ:
  H2, H10, D13); Templates J6, a template's flow offers its moments and ordered steps so a game's part registers itself;
  the animation, effect, world object, screen and Unity file guides cite the prefab and script rules; Capabilities names
  the per-frame tick of `IUnityLifecycle`.
- Validation: `stretchedArt` fails on new prefab art out of its proportions (K9), and `componentsWithFixedValues`
  counts numbers and text formats written in components (H11, K16); the interface count is faster.
- Templates: J2 and J5 allow what a template needs outside its folder: its own validation baselines and its package
  definition in `Tools/UnityArchitect.Packaging`; `check_templates.py` follows them. The template folder layout in
  `Templates.md` matches the real one.
- Naming: D13 names its one exception, the systems already in the Shell's `Persistent`, which keep the kind before the
  function; a new function there follows the layout.
- Game AGENTS: on a template branch, read the template's landing page and its task guides in
  `Assets/Game/<Template>/Tasks/`; a game reads the guides in the template's installed package or its repository
  checked out next to it.
- Naming: a function splits its files by kind (`Runtime`, `Configs`, `Prefabs`, `Art`, `Audio`, `Events`); its
  variants stay in those folders, named by their subject (D13, D14, D37); a scene's `Art` holds only art several
  functions use (D19).
- UI layout: F30 takes a button's art as its tap area, with no transparent hit area and no minimum size;
  `prefab.check` no longer measures tap sizes.
- Naming: D13 places a file in the smallest owner holding all its users (function, scene, `Shared`) with one
  layout; D22 splits `Prefabs` by role only at a scene or `Shared`; level prefabs are `Levels/Prefabs/`.
- Docs: every rule has one owner document and a code (Architecture I, Templates J, one F code per UI rule); class
  size, events, folder and config rules no longer disagree; Game AGENTS codes renumbered (C1–C18, Naming D1–D35).
- Debug popup: sections are tabs, controls are finger-sized, it keeps to the safe area and only its header or Close
  button closes it; Back / Next are stacked in the bottom-left corner.
- Feature sets: two same-layer configs fitting one setting (sibling types) fail at start-up instead of the first winning.
- Analytics: the composite provider logs each provider starting and its result.
- Tracking: `iap_purchase` is sent when the pack is paid, not after the store confirms the order.
- IAP server reporter: `test` only in the Editor; a refused purchase logs the server's reason.
- IAP server reporter: one server address for both stores plus a path per store (Google Play / App Store).
- IAP server reporter: one Endpoint Key for both platforms; per-platform keys come from the Remote Config entry's provider keys.
- Adjust: an empty app token keeps Adjust off with one warning instead of failing analytics creation.
- Optimizer: an upgraded config is saved on Editor load and on Analyze, also when the upgrade first ran during an import.
- Optimizer: Music Streaming no longer preloads and loads in the background; built-in profiles set new sprites to
  Sprite Mode Single. Older configs upgrade once (policy version 4).
- Rewards: `RewardClaims` and `IAPPackPurchases` no longer wait for the flight, so the screen stays usable while
  rewards fly; closing it stops the flight and the counters show the saved balance.

### Added
- Audio: `SfxPlayOptions` takes a pitch next to the volume (1 plays the clip as it is).
- Checks: `unity_files.py` reports sounds and `Art/Hud` images without the prefix of their kind (D2), kind folders at the
  wrong level (D13) and references to a missing GUID; `game_names.py` finds game names in the core or a template (A2).
- Progress: `PlayerProgressEdit.RunAsync` saves one change to player progress and runs it again on the newer data when
  another save lands first; rewards, the wallet and finished tutorials share it.
- Naming: effects have a kind folder of their own, `Effects`, next to `Art` and `Prefabs` (D38); `Art/Effects` is gone.
- Validation: comments are checked per type, `//` as well as `///` (B4); a new partial file named after a job fails
  (H1); an effect in `Art` or `Prefabs` (D38) and an asset only another function uses (D13, D14) fail; code named for a
  neighbor function is a warning. Existing defects are in the baselines, which only shrink. Tool tests and
  `check_source.py` pass on the core.
- Validation: `unity_files.py` lists sprites in a game `Art` folder that no Sprite Atlas packs (D36).
- Automation: `asset.move` moves or renames assets and folders through the AssetDatabase, keeping GUIDs; it checks
  every move before moving any and can remove the folders it emptied.
- Automation: `play.run` has a `measure` step that samples frame time, main thread time, GC allocation, draw calls,
  batches, SetPass calls and used memory for a given time and reports them by name.
- Automation: `play.run` enters Play Mode in the open Editor, waits for objects, taps them through the EventSystem
  (refusing a covered one), takes Game view screenshots and reports every logged error, then leaves Play Mode.
- Automation: `prefab.apply` builds or changes a prefab from a list of operations (add, nest an instance, remove,
  rename, move, rect, add a component, set fields), creates a prefab or a Variant, saves only when every operation
  succeeded and fails only on layout findings it added.
- Automation: `asset.create` and `asset.set` create a ScriptableObject and write its fields, references and list
  elements through SerializedObject; one wrong value writes nothing.
- Automation: `font.apply` lists, then fixes, texts that do not use the font profile's default font (F28);
  `prefab.render` takes `deactivate`.
- Docs: the last task guides: `Scene.md`, `SettingsAndBuild.md`, `RunAndDebug.md`, `EditorTool.md`.
- Docs: `Documentation/Tasks/Animation.md` and `ArtAndAudio.md`: Spine, Animator or code motion; importing art and audio.
- Docs: `Documentation/Tasks/World2D.md` and `Effects.md`; Game rules C19–C21 (sorting layers by role, effects over
  UI, pools for objects made often).
- Docs: `Documentation/Tasks/UIScreen.md` and `Config.md`: building a screen or HUD, and adding a config or tuning value.
- Docs: `Documentation/Tasks/Prefab.md`: choosing a prefab, a Prefab Variant or child objects, and making them.
- Docs: `Documentation/Tasks/Popup.md`: making a popup with the Editor commands, step by step; it stops on a broken
  catalog, follows the catalog's route form and uses `NavigationOnly` for a popup without logic of its own.
- Docs: `Documentation/Tasks/UnityFiles.md`, the first task guide: how a scene, prefab, asset or `.meta` is changed;
  rules B5–B7 (through the Editor, no copied `.meta`, no line merge of scenes and prefabs).
- Validation: `check_source.py` runs `unity_files.py`; a missing or orphaned `.meta` and a duplicate GUID fail.
- Automation: Editor commands through the bridge (`unity_automation.py --command <name> --arguments <json>`):
  `popup.create`, `popup.check`, `prefab.check`, `prefab.render` (PNGs at several sizes with the safe area, plus a
  mockup overlay), `addressables.register` and `addressables.sync`. Each check reports the rule codes it broke.
  Commands implement `IUnityAutomationCommand`.
- Create Popup: the saved root Canvas now overrides sorting and enables the TextMesh Pro shader channels, as the
  popup standard asks; before, Unity dropped the sorting flag on the root canvas.
- Validation: `source_rules.py` fails on new `new GameObject`/`AddComponent` and `Resources.Load` in game code
  (C19, C18) and on new doc comments outside interfaces and base classes (B4); it warns on classes over 500 lines
  across partial files or holding more than 7 services (H7), game interfaces with one implementation (B2) and id
  fields without a picker (E1). `--details` lists them. Existing cases are in the baseline. Tested by
  `tests/test_source_rules.py`; run on the core and one game and checked against hand counts.
- Automation: `find_references.py` lists the prefabs, scenes and assets that use an asset or a script, in this
  project and in the templates and games given with `--also`. Tested by `tests/test_find_references.py`; checked
  against a plain search on the core, the template and one game.
- Debug popup: a **Game UI** switch (`DebugOverlay.GameUi`) a game uses to hide its UI for videos and screenshots.
- Debug pages: `DebugPageBuilder.NumberField` opens the phone's number keyboard.
- Presentation: tab bar, page scope and a repeating page carousel (`UGuiTabBar`, `UnityUIPageScope`, `UGuiPageCarousel`).
- Shop: pack rows, a one-pack popup and its button for selling packs outside the Shop (`PackOffer*`).
- Guide to the shared parts: `Documentation/ReusableParts.md`.
- Tutorial: `TutorialOverlay` takes an optional separate bubble tail that slides to the target; the mascot keeps off it.
- Tutorial: a Shape highlight on a mesh target, such as a Spine skeleton, lights its picture instead of whole quads.
- IAP packs: restored non-consumables wait for the player to Claim them (Shop shows Claim) instead of being paid silently.
- Shop: `ShopPresenterBinder.UsePlacement` and `Placement`, so a Shop shown outside its popup (such as a tab) reports
  the placement of the button that opened it; the popup keeps its request or field placement.
- IAP: server purchase reporter (receipt + device ids to the game's server, settings from fields or Remote Config) and
  `IIAPDeviceIdSource`, which the Adjust Services installer fills with the Adjust and advertising ids.
- Optimizer: SFX profile (Decompress On Load, mono, preload), clip-flag managed fields, path rules with **Match
  Anywhere** and default audio folder rules, and findings for one-sprite Multiple sheets and over-long effects.
- IAP / Shop: `IAPPack.Sold In Shop`; the Shop leaves out a pack with it off, which is still bought and paid as usual.
- Rewards: `RewardClaims` / `RewardClaimButton` pay and show a reward in one call (grant id once, optional rewarded-ad
  bonus, flight from an origin); per-kind and per-claim looks and sounds (**Presentation > Kinds**,
  `RewardFlyOverride`) with pooled fly icons; `RewardTargetView` makes any counter a target, read by `RewardBalances`.
- IAP / Shop: `IAPPackPurchases` buys a pack and flies its items; the Shop flies them from the bought row.
- UI Navigation: each popup transition (`UnityUIPopupNavigationTransition`) has an optional **Open Sound** and
  **Close Sound** (audio addresses), played as the popup starts to open or close; empty plays nothing. UI Navigation
  now depends on Audio.
- Audio: `StopMusicAsync(key, fade)` stops the music only if that key is still the track when the stop runs, so a
  screen that leaves no longer stops the track the next screen asked for while it was loading. `CurrentMusicKey`
  docs now say it names a track only once it has loaded.
- Tutorial: a style's `highlight: Shape` lights only the target's outline (a food item, a pot, a board) instead of a
  rectangle, from the renderers an `ITutorialHighlightSource` lists; `Rect` stays the default. The shell overlay adds
  a `spotlight` style.
- Analytics Config: `Log Events On Device` (was `Log Events In Development Builds`) writes tracked events on devices
  in any build through the Logging service, whose `LogConfig` decides the output. The old value carries over.
- Localized Text shows its key's fallback text in the Editor outside Play mode, in scenes and prefabs; **Refresh Text
  Previews** updates every prefab at once. Saving a changed fallback in the localization config refreshes texts in
  open scenes and Prefab Mode.
- Game Runtime Config: Sandbox option **Show Logs On Screen** with a minimum level (Warning) shows Unity logs as
  toasts on their own layer, apart from the game's notifications. Production ignores it.

### Fixed
- Popup transition Overrides in the Inspector: each checkbox sits before its field instead of over the field label,
  and the values line up with the other fields.
- Sandbox builds on devices log every enabled level: a Sandbox `GameRuntimeConfig` makes Logging ignore `Release
  Minimum Level`, which dropped Information (analytics event logs) below Warning in non-development builds, so the
  on-screen logs stayed empty. Production keeps the filter.
- On-screen logs render: their panel loads a default runtime theme (`Resources/UnityArchitect/LogToastsTheme`);
  without one Unity drew nothing.
- Optimizer: Analyze saves the config first; an unsaved config no longer stops it with "Save the optimization config".
- Optimizer: when the Editor loads, the project's only config is activated, upgraded and saved, so a new project
  needs no window step. Reading a texture's source size or alpha no longer throws when Unity has no source info
  (the Texture Inspector raised ArgumentException); alpha is assumed and the reason says to reimport.
- Optimizer window: a project's only config is activated automatically, so import automation and Analyze no
  longer stay off silently; Select lists the project's configs when none is active; disabled buttons say why;
  configs created from the window start with New Assets Only.
- IAP Manager: renaming a product moves every saved `IAPProductReference` (packs and other assets under `Assets`)
  to the new id; before, packs kept the old id.
- IAP editor: a game's own IAP configuration and catalog replace the samples of a read-only package. The Manager
  selects the game's configuration, and the picker and duplicate-id check no longer report ids the game shares with
  the samples (`starter_pack`).
- IAP in the editor: products show the catalog's fallback title and price; Unity's fake store priced them all at
  0.01.
- Shop: a pack row lists only rewards with an icon, so a reward the row's own art shows (`remove_ads`) no longer adds
  an empty `x1` tile.

### Added
- Optimizer: Format Rules per platform override choose the ASTC block by texture type, alpha and source size,
  with defaults that keep small textures, normal maps and alpha textures sharp; `OptimizeProfile:<id>` label picks a
  profile per asset.
- Test automation: `unity_slots.py` runs each session's Edit Mode tests in its own project slot (warm Library,
  junctions to the session's worktree), so sessions test in parallel; the open-Editor client now waits in line
  instead of answering `busy`.
- Optimizer: mobile setup in core. Profiles carry per-platform texture overrides (Balanced ASTC 6x6, Size Focused
  ASTC 8x8 Android / 6x6 iOS, Visual Quality ASTC 4x4), written on import and offered in Analyze plans; Apply
  can create an override and Restore turns it back off. New Music Streaming profile, `OptimizeSkip` label to keep
  hand-tuned assets, `[TexturePlatformName]` picker. Older configs upgrade once on Editor load.
- Tracking placements where events fire: `GameRewardedAds.ShowAsync(placementId, trackingPlacement)` and
  `AdTrackingPlacements.Use` give ad events the game's placement (`buy_booster`, `level_end`) in place of the ad
  placement id; a pack bought from the Shop reports the Shop's placement in `resource_earn`.
- Shop: packs carry Shop art (`IAPPack` Icon and Shop Style); `ShopView` Sections draw each style with its own row
  template and list, such as a coin grid; rows can show the pack icon, a currency amount and one `ShopRewardView`
  per reward with its icon (`RewardIcons`, `IRewardIconSource`). `ShopOpenButton` and `ShopRequest` open the Shop
  with the placement it was opened from, which `iap_show` and `iap_click` report.
- Ads: a pack removes ads with the reward kind `remove_ads` (saved, applied at every launch) when the advertising
  configuration uses `AdRemovalPolicyFactory`.
- Adjust through configs only: the Adjust analytics provider and purchase reporter take `AdjustSettings` and share
  one runtime when no Adjust Services installer is in the scene; the provider then reports ad revenue and
  attribution itself, so a game built on the core's Persistent scene can add Adjust from its feature set.
- `TrackingConfig` (Tracking): the game's placements per kind, picked with `[TrackingPlacement(kind)]`; reward kinds
  typed by prefix (`booster_` → `booster`); the `reason` of each reward source. `IdListPropertyDrawer` (Editor) is the
  base of list pickers; `CurrencyId` and `RewardPresentationStyleId` use it.
- `FeatureTracking`: `open_index` across sessions and `feature_first_show` once per player.
- Tracking: `ad_request` (`GameRewardedAds.Requested`, with `is_load`), `iap_show` and `iap_click` (Shop, and
  `IapPromotionTracking` for any screen that offers packs).
- Adjust (`UnityArchitect/Providers/Adjust`, bundle `com.unityarchitect.adjust`, Adjust SDK 5.8): starts with the
  analytics consent; sends mapped events, ad revenue and (without server verification) purchase revenue, and writes
  `attribution_id` and `ua_*` user properties for every analytics backend. See `Providers/Adjust/Runtime/README.md`.
- `CompositeAnalyticsProviderFactoryAsset` (Analytics): sends every event and user property to several providers.
  Each provider keeps its own retry backlog, so one failing backend neither blocks nor duplicates the others.
- IAP packs (`Shell/Persistent/Runtime/IAP`): `IAPPack` (rewards, purchase limit, timed sale product) in an
  `IAPPackCatalog`, sold by `IAPPackPurchaseProcessorFactory`. A purchase is granted through Rewards with grant id
  `iap_<order id>` and counted per pack in the same save; a failed save defers the order so the store keeps it
  pending. `IAPPackService` lists the offers still on sale. See `Shell/Persistent/Runtime/IAP/README.md`.
- Purchase reports: an optional `IAPPurchaseReporterFactoryAsset` on the pack processor sends every new purchase
  (receipt or Apple JWS, store price) to the game's backend through a saved queue that retries; reporting never
  blocks a purchase.
- `RewardEntry`: a reward kind and amount authored in a config.
- Rewards currencies: `nameKey`, the localized name the Shop shows next to an amount.
- `IconButton` (`Shell/Shared/Prefabs/Controls`): an action button without a label for icon-only buttons;
  `UGuiActionButtonView` accepts a button without a label and ignores `SetLabel` then.
- **Apply Default Font To Prefabs** on `LocalizedFontProfile` puts the profile's default font into the prefabs of
  the project that owns it, so the Editor shows the font play shows.
- `Documentation/Templates.md`: the three layers at a glance (core reusable parts, template flow and examples, game)
  and the folder layout of a template and a game; installing uses bundles over git instead of the local registry.

- Template examples: an `AddressablesManifest` marked **Examples** registers only in the template's own repository;
  *Assets > Unity Architect > Copy Example To Game* copies an example into the game's scene folder under the game's
  name; a build stops while a game's feature set uses an example from the package. Feature set Layer `Example`
  runs only while no game feature set is loaded.

### Fixed
- A feature set's Startup Loading Scene now replaces the shell's in the startup flow too:
  `LoadLoadingSceneGameFlowStep` (Game.Flow) loads it and `EnterLoadingGameFlowStep` enters it
  (`StartupLoadingSceneReplacement`). Before, only routing used it and start-up stopped with "not ready to hand off".

### Changed
- Feature tracking covers only the features `TrackingConfig` lists (popup route → `feature_name`); other popups such
  as win or pause no longer send `feature_open` / `feature_close`. `feature_open` and `feature_first_show` carry a
  `placement` (`FeatureTracking.SetOpenPlacement`, new placement kind `Feature`).
- Feature set configs: a game's config is resolved before a template's, so a game's provider of a sibling type (a
  composite analytics provider) replaces the template's (Firebase).
- Tracking follows the studio's tracking template: `resource_spend` → `spend_resource`; `ad_impression` carries the
  revenue (`value`, `currency`) and `ad_source`, `ad_format` is upper case, and `ad_revenue` is gone; `iap_show` sends
  `pack_name` `null` for a Shop; `iap_purchase` adds `placement` and `show_type` of the click and sends `currency`
  only when not USD; loading sends `placement` and `load_time`; features send `feature_name`, `open_index` and
  `feature_duration`; balances are `balance_<currency>_n`. The Shop's placement is set on `ShopPresenterBinder`.
- `IIAPPurchaseReporter`, `IAPPurchaseReport` and `IAPPurchaseReporterFactoryAsset` moved from the shell to the core
  IAP module (`UnityArchitect.Systems.IAP`, `UnityArchitect.Platforms.Unity.IAP`) so providers such as Adjust can
  report purchases; a game's reporter changes its `using Game.Persistent.IAP` accordingly.
- The Shop lists the IAP packs (`ShopPackRow` per pack: title, rewards, price, sale price and time left) instead of
  one product; the shell's example sells a Starter Pack, a small coin pack and a large coin pack on sale. The
  single-entitlement processor (`GameIAPPurchaseProcessorFactory`) stays available; its example asset and the
  `premium_access` product were removed.
- `IAPServiceInstaller` registers the services of any processor factory that implements
  `IGameIAPServiceContributor` (formerly only the entitlement factory).
- The shell's text prefabs (`LocalizedText`, the Debug popup) use Noto Sans, the shell profile's default font,
  instead of TMP's LiberationSans.
- MenuScreen groups its controls by anchor (TopLeft, TopCenter, TopRight, Center, BottomCenter) inside safe-area
  layers, so a game moves a whole corner at once.
- `UGuiTextStyle` (material presets per font) with `UGuiTextStyleBinding` keeps a text's outline through localized
  font changes; `WalletBalanceView` can shorten large amounts (12.5K, 1.2M).
- `Documentation/UILayout.md`: how to build a screen from a mockup (canvas reference, anchors, safe area,
  checks at several screen sizes).
- `WalletBalanceView` (with `WalletBalancePresenterBinder`) shows one currency's balance on any screen and updates
  when it changes; `[CurrencyId]` picks the currency from the Rewards config in use.
- A game's feature set replaces the startup configs (Splash, Loading, Transition). The startup background color
  moved from the Bootstrap scene to `TransitionConfig.OverlayColor`; Startup Settings edits the configs the project
  runs with and offers **Create Game Copy** for one from a read-only package.
- A game's Play Route, Initial Route, Splash and Loading scenes replace a template's, as configs do, so a game can
  have its own Gameplay or Menu; two of one layer is still an error.
- Feature set Layer: a template's feature sets are `Template` and a game's are `Game`; when both supply a config of
  the same type, the game's wins, so a game built on a template replaces its ad, analytics or remote config. A
  feature set from a package must be `Template`.
- `align_dependencies.py` pins every internal dependency to the current version of its package and bumps each
  package whose pins change; `registry.py publish` refuses a package whose pins the registry cannot resolve. 41
  packages moved to the next beta so a project installing only the shell resolves every dependency from the registry.
- Package `shell` (`0.1.0-beta.1`): the application shell installs from the registry with its scenes, prefabs and
  configs. It needs no ad, analytics or remote config SDK: without a provider, Advertising and Analytics are not
  installed and Remote Config serves its defaults; a game supplies providers through its feature set. The exporter
  takes asset files, `excludedDirectories` and `consumerAssets`, and Editor tools find the shell through its
  assembly instead of a fixed path.
- Local package registry: `Tools/UnityArchitect.Packaging/registry.py` starts Verdaccio on this machine and publishes
  exported packages; a project installs them by version through a scoped registry. Audio and Tutorial now declare
  the built-in Unity modules they use.
- Packages `authentication`, `diagnostics`, `optimization` and `privacy.app-owned`; `player-progress` now ships its
  Unity layer. The catalog has no pending packages left.
- Game feature sets: a template adds installers, scenes, routes, a play route, text and input maps without editing
  the application shell. See `Documentation/Templates.md`.
- A game feature set can replace the shell's startup Loading scene, navigation Loading scene and first route
  (the Menu), so a game changes these screens without editing the shell. See `Documentation/Templates.md`.
- A game feature set supplies settings configs (runtime, Debug and Persistent service configs) used in place of the
  shell's, so a game keeps its settings in its own folder. Scene installers get a `PrepareConfiguration` step
  with the parent scope before they validate. See `Documentation/Templates.md`.
- A game feature set adds popup catalogs to a scene it does not own, so a game mode's popups open in the
  template's Gameplay scene without editing it. UI Navigation takes extra catalogs from an
  `IUINavigationCatalogSource` in the parent scope. See `Documentation/Templates.md`.
- Fonts per game: localized texts take the font profile the application registers unless they carry their own,
  so a game supplies one `LocalizedFontProfile` in its feature set's Configs. A feature set can also replace the
  Splash scene. The shell's text prefabs no longer reference its font profile.
- The shell's font profile is loaded by address at startup (`LoadFontProfileGameFlowStep`), so no scene refers to
  its fonts. Its fonts and Splash scene sit in the `ShellFonts` and `ShellSplash` Addressables groups, which Sync
  empties when a game supplies its own font profile or Splash scene, keeping about 40 MB of fonts out of its build.
- One project is active at a time: feature sets from two `Assets/Game/<Project>` folders stop Play mode and the
  build with the projects named. A project may hold several feature sets, such as one per game mode.
- Addressables manifests: the shell, each template and each project list their Addressable assets in their own
  folder, and *Sync Addressables* registers them, so a package's assets reach the game's settings. A repeated
  address stops the sync; a build fails when the settings differ from the manifests.
- Template tools: scaffold a new game template feature, and check that templates only add files and still merge.
  A GitHub workflow runs these with the source checks.
- Scene catalogs can be extended, and a localization config can be marked as extending the main one.
- `Inspector` module (`com.unityarchitect.inspector`): field attributes, Hierarchy decoration and the Asset Finder.
- Shared editor page frame (`EditorUiPage`) used by the authoring windows and inspectors, and a base class for
  string selector drawers.
- Root README and this changelog.
- READMEs for Core, Automation and quick-start examples for Bootstrap, GameFlow and PackageManagement.
- Provider-failure reporting in Advertising (`AdvertisingFailureStage.Policy`) when a custom access policy throws.
- Optional `ILogService` logging in IAP (processor failures, rejections, identity conflicts, init failure).
- Tests for Network connectivity classification and Advertising policy failure.

### Changed
- `Documentation/Templates.md` describes the package model: core, template and game layers, what a game may change,
  and how a game is set up, extended and updated.
- Each project owns one folder under `Assets/Game`: the shell moved to `Assets/Game/Shell` and goes scene, then
  function (`Bootstrap`, `Splash`, `Persistent`, `Loading`, `Menu`, `Shared`); a template or game uses its own name
  instead of `Assets/Game/Features`. GUIDs are unchanged. Template tools, the starter builder and the scene
  authoring wizard's default paths follow the new layout. See `Documentation/Naming.md`.
- The shell on `main` boots to the Menu and has no gameplay; the level-based sample moved to `template/level-base`.
- The daily reminder notification no longer mentions missions.
- LocalNotifications keeps its owned-notification count in sync on every restore/clear path.
- Network connectivity probe classification is a testable function.
- Diagnostics layout tests moved from the Game test assembly to the Diagnostics test assembly; Diagnostics no longer exposes internals to `UnityArchitect.Game.Tests`.
- The popup authoring window defaults to the neutral namespace `Popups`.
- `check_source.py` runs the package catalog check and the Python tool tests only.

### Pinned
- Unity is pinned to 6000.3.10f1, the patch installed and used for every test run.
- UniTask is pinned to tag 2.5.11, the same version as the starter.

### Fixed
- A game on packages can Play: an unsaved scene plays through Bootstrap, and the Scenes menu, Scene Catalog and
  GameScene Inspector no longer try to open scenes from read-only packages.
- MAX consent synchronization picks the game's `AdvertisingConfiguration` over a template package's instead of
  failing on two.
- A startup step no longer times out early after a long frame (Editor domain reload, asset import): step timeouts count wall-clock time.
- The startup error overlay fills the screen and centers its window; its title and message no longer overlap.
- Audio tests no longer leave missing groups in the project's Addressables settings; the accumulated ones are removed.
- Audio registration rollback no longer drops a moved entry from its source group.
- Tests that need a drawing Editor report skipped or inconclusive in batch mode instead of failing.
- Editor windows: consistent padding, sections and tabs; Remote Config no longer overflows horizontally; duplicated
  headings in Local Notifications; the Optimizer follows the Editor theme.
- Event observer failures are reported through the log service in Play Mode only, so Edit Mode builds no longer
  redirect the global reporter.
- Package catalog: removed the mapping to the deleted `Core/Editor/AgentInstructions` folder, so the catalog validates again.
- Packaging tests no longer depend on text positions that moved during refactors.
- Removed the `AGENTS.md` shipped by the Core package, its template and the `managesAgentInstructions` option (the installer that used it no longer exists). Documentation no longer describes it.
- Package boundaries: declared the missing dependencies found by `audit_package_boundaries.py` (Transition and UGUI Presentation on Logging, Advertising on Threading, Firebase Integration on Core); those four packages move to the next beta (`transition` 0.1.0-beta.7, `presentation-ugui` 0.1.0-beta.5, `advertising` 0.1.0-beta.27, `firebase-integration` 0.1.0-beta.6). Creating a Foundation starter failed before this fix.

### Known issues
- PlayerProgress still exposes internals to `UnityArchitect.Game.Tests`.
- Several source and test files exceed 500 lines (see `Documentation/Backlog.md`).
