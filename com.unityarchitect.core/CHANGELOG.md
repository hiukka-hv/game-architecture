# Changelog

## [1.0.0-beta.92]

- The iOS tracking permission (ATT) is part of Privacy, not of Adjust: turn on *Ask Tracking Permission* in
  `PrivacyConfiguration` and write *Tracking Usage Description*. The build writes the text to `Info.plist` and stops when
  it is empty. Off by default; Android does not change. Adds Unity's `com.unity.ads.ios-support` 1.3.0.
- **Breaking:** `UnityAnalyticsProviderFactoryAsset.CreateTrackingPermission` from beta.91 is gone, and
  `ITrackingPermission` moved to `UnityArchitect.Systems.Privacy`. With the Adjust bundle, take 1.0.0-beta.10 with it;
  beta.9 does not compile with this version.

## [1.0.0-beta.91]

- A **Restore Purchases** button for a game's Settings popup: `RestorePurchasesView` and
  `RestorePurchasesPresenterBinder`, by default on Apple stores only. A message says whether restored packs wait to be
  claimed. The texts are the new keys `ui.settings.restore.claim_ready` and `ui.settings.restore.nothing`: a game with
  its own localization config adds them. See *Restore Purchases in Settings* in the Shell README.
- `ITrackingPermission`: an analytics provider can ask for the platform's tracking permission (ATT on iOS) before
  analytics, ads and IAP start. Nothing is asked unless a provider does; the Adjust bundle has the prompt.

## [1.0.0-beta.90]

- **Fix:** an iOS build compiles again. The local notification provider used two types that Unity Mobile Notifications
  2.4 has both in its shared and its iOS API (error CS0104). Notifications work as before.

## [1.0.0-beta.89]

- **Fix:** an analytics event tracked while the app is paused or loses focus, such as `level_exit`, reaches the
  providers at once. It used to wait for a next frame and was lost when the player closed the app.
- `IAnalyticsFlushTrigger` has a new member, `IsBackgrounded`; a game's own trigger has to add it.

## [1.0.0-beta.88]

- `SfxPlayOptions` takes a **pitch** next to the volume (above 0, at most 3; 1 plays the clip as it is), so one clip can
  rise with a combo or vary a little each time.

## [1.0.0-beta.87]

- Game Setup makes a new game in one step: type a name, choose *Sample Game* or *Empty game* and press
  **Create Game** (command `game.create`). It lists only `com.unityarchitect.*` packages; importing one sample
  again is under *Advanced*.
- **Fix:** `ApplicationUi.prefab` in the Shell sample no longer lists a component that does not exist, which Unity
  reported on every start. The button sound is `SfxButtonTap` (was `Click`); a game's own copies keep working.

## [1.0.0-beta.86]

- **Fix:** `UGuiSafeAreaFitter` and `UGuiAdaptiveCanvasScaler` skip a frame whose screen size is 0 instead of logging
  "Screen dimensions must be positive", as Unity reports it while the Game view changes size.

## [1.0.0-beta.85]

- **Fix:** purchase reports the backend could not take are sent again after startup, a reconnect, a resume and a
  growing delay (10 seconds up to 5 minutes). One that keeps failing no longer holds back the others, and none is
  dropped while Remote Config is not loaded yet.
- **Fix:** a startup step's timeout counts running time, so leaving the app during loading no longer fails the step.
- `PlayerProgressEdit.RunAsync` is new: one saved change to player progress that runs again on the newer data when
  another save lands first, as rewards, the wallet and finished tutorials already did.
- **Fix:** `LevelFlowBase.RetryAsync` and `PlayAsync` work after a win that could not be saved.
- **Fix:** a tutorial step that allows only its target lets taps through, with a warning, when the target is not found
  for one second (`TutorialOverlay` **Missing Target Seconds**). `ITutorialService.SetTargetMissing` is new; a class of
  your own that implements the interface must add it.
- Failed ad starts, loads and shows are logged with the placement, the network's error code and the next retry.
- **Fix:** a Remote Config value of the wrong type keeps that key's default and is logged; the other keys take their new
  values. `RefreshAsync` no longer throws for it.

## [1.0.0-beta.84]

- **Fix:** *Scenes > Play or Stop* starts through Bootstrap from any open scene. Unity's Play button still plays a
  scene outside the catalog on its own.
- Shell READMEs name the prefabs, catalog and scene where they are now (Game Debug, Rewards, Tracking, Tutorial).
- Art guide: effect sprites get an atlas of their own.

## [1.0.0-beta.83]

- Automation runs Editor commands in the open Editor: `asset.create`, `asset.set`, `asset.move`, `prefab.check`,
  `prefab.render`, `prefab.apply`, `popup.create`, `popup.check`, `font.apply`, `addressables.register`,
  `addressables.sync` and `play.run`, which plays a script of steps and can measure frames. A project adds its own by
  implementing `IUnityAutomationCommand`. See the Automation README.
- Create Popup saves the sorting override and the canvas channels TextMeshPro needs.
- **Fix:** Create Game Copy puts the config in the folder Game Setup uses.
- Module and Shell READMEs match the code.

## [1.0.0-beta.82]

- Buying a pack no longer takes its coins off the counter while the store's sheet is open. The number stands still,
  then counts up as the coins land; a cancelled or failed purchase changes nothing. Reward claims do the same while
  they save. `IRewardPresentationService.ReserveUpcoming` is new, for rewards not granted yet; `Reserve` is unchanged.

## [1.0.0-beta.81]

- Feature sets ship in Addressables. Keep them in a `GameFeatures` folder outside `Resources` and run
  **Tools > Unity Architect > Sync Addressables**, which registers them with the label `game-feature-set`. A config or
  pack that popups also use is then loaded once instead of as two copies. `Resources/GameFeatures` still works.
- A build stops when a feature set is not registered, its content is not built, or the target is WebGL (which must
  keep them in `Resources`).
- Routing treats a feature set's copy of a route or loading scene as the registered one with the same id.

## [1.0.0-beta.80]

- Tutorial: open and queued popups close before a step shows. Add `TutorialPopupInstaller` (**Game > Scene Services >
  Tutorial Popups**) next to the UI navigation installer of each game scene with popups; the shell's Menu has it. A
  tutorial's **Kept Popups** stay open, and a popup that is buying or showing an ad is waited for.
- Tutorial: `ITutorialService.AddStepGate` holds a step back until an `ITutorialStepGate` lets it show.

## [1.0.0-beta.79]

- The floating Back / Next buttons are finger-sized again (148x88), stacked in the bottom-left corner beside the
  game's own bottom buttons.

## [1.0.0-beta.78]

- The floating Back / Next buttons are back in the bottom-left corner, side by side and only 36 units high, so they
  stay under the game's own bottom buttons.

## [1.0.0-beta.77]

- Debug popup, for use on a phone: each section is a tab, buttons, toggles and inputs are 128 units high, a tap
  anywhere on a toggle's row switches it, number fields open the number keyboard (`DebugPageBuilder.NumberField`), and
  the panel keeps to the safe area. Only dragging the header up or the Close button closes it; scrolling never does.
- The floating Back / Next buttons are stacked at the middle of the left edge, clear of the game's bottom bar.
- New **Game UI** switch in Overlays (`DebugOverlay.GameUi`): the game reads it to hide its UI for videos and
  screenshots. A build without debug always shows the UI.
- A game with its own copy of `DebugPopup` keeps the old list of titles until it copies the tab row (**Tab Content**,
  **Tab Template**, **Header**) from the shell's prefab. `GameDebugPullGesture.TryBegin` takes `onHandle`, and its
  `OpenStrip` is gone.

## [1.0.0-beta.76]

- Presentation: `UGuiTabBar` with `UGuiTabButton` (tabs that slide between pages), `UnityUIPageScope` (a page's
  presenters run only while it shows) and `UGuiPageCarousel` (pages to swipe that repeat, move on by themselves and show
  dots).
- Shop: `PackOfferRow`, `PackOfferPopup*` and `PackOfferButton` sell a pack outside the Shop. The Shop is unchanged.
- New guide `Documentation/ReusableParts.md`: the shared parts to use before writing a new one.

## [1.0.0-beta.75]

- Tutorial: `TutorialOverlay.bubbleTail` (optional) is a separate tail that slides along the bubble to the target and
  turns over below it, instead of the tail fixed in the frame's picture; the mascot then moves to the bubble's other
  side rather than cover the tail or target or leave the screen. Overlays without it look as before.
- **Fix:** a Shape highlight on a mesh target, such as a Spine skeleton, lights its picture instead of whole quads.

## [1.0.0-beta.74]

- **Fix:** Advertising recovers from a start that completed but cannot request ads, such as an offline launch:
  `AdvertisingRecoveryCoordinator` initializes again on reconnect or resume, and automatic placements preload when a
  degraded gateway becomes ready.

## [1.0.0-beta.73]

- Rewarded ads: `GameRewardedAds` starts loading an ad when a show finds none ready, and `RequestLoad` does the same
  for a screen that only checked `CanShow`.

## [1.0.0-beta.72]

- Feature sets: two configs of the same layer that both fit one setting (sibling types, such as a Firebase
  analytics provider and a composite one) now fail at start-up with both names, instead of the first in the list
  being used silently.

## [1.0.0-beta.71]

- IAP packs: `IAPPack` gains `Replaced By`. Once one of those packs was bought, `GetOffers` leaves this pack out
  and `Changed` is raised for it, such as a plain ad removal once a bigger pack with ad removal is owned.

## [1.0.0-beta.70]

- Analytics: the composite provider logs each provider starting and its result (`[Analytics] AdjustAnalyticsProvider
  initialized`), so a provider that never finishes or fails to start shows on a device.

## [1.0.0-beta.69]

- Rewards: `RewardClaims.ClaimAndPresentAsync` waits for the reward flight before returning.

## [1.0.0-beta.68]

- Tracking: with the pack processor, `iap_purchase` is sent when the pack is paid (`IAPPackFulfillments`), once
  per order, instead of after the store confirms it, so a confirmation that fails or comes late no longer loses the
  event while the player has the rewards. Restores and claims still send none.

- IAP server reporter: `test` is true only in the Editor (development builds on a device send false, as the
  receipt server expects), and a refused purchase (HTTP 4xx) logs the start of the server's answer.
  Reports waiting for an Adjust ID are retried once the ID is available.

## [1.0.0-beta.67]

- IAP packs: a non-consumable the store reports as owned (Android and iOS, after a reinstall, a new device or
  Restore) that this save has not paid is no longer granted silently. It waits in `IAPPackClaims`; the Shop shows
  **Claim** instead of the price (`ui.shop.claim`) and buying it pays it once with the order's grant id, with the
  reward flight and no store call. Consumables are still paid at once.

## [1.0.0-beta.66]

- Tutorial overlay: `Mascot Beside Tail` keeps the mascot on the tail's side of the bubble, as `Mascot Offset` is
  set (its vertical part mirrored when the bubble flips below its target), instead of moving it away from the
  target. Off by default, so existing overlays keep their layout.

## [1.0.0-beta.65]

- Navigation with a loading scene no longer gets canceled when its caller goes away: once the loading screen
  covers the source, closing popups and releasing the source destroy the button (or popup) that started the
  navigation and cancel its token, which made every Home → Gameplay fall back to Home. From that point only
  application shutdown stops the navigation. Restart closes popups only after its preparation has run.

## [1.0.0-beta.64]

- Navigation with a loading scene no longer flashes black: the loading screen is the transition. It fades in over
  the source route, the source is released (and unused assets unloaded) before the target loads, the target is
  entered under it, and after two frames it fades out. Restart and the startup hand-off to the first route work
  the same way. Open popups close under the loading screen (the popup queue is kept). If the target fails after
  the source was released, the source loads again under cover. Navigation without a loading scene is unchanged.
- `ILoadingFlow` and `ILoadingPresentation` gain `HideAsync`; a custom `ILoadingPresentation` must implement it.
  A loading view fade step is capped at 1/30 s so a long frame does not end the fade at once.
- The shell's Loading and NavigationLoading canvases move to sort order 950, above popups (500) and the tutorial
  overlay (800). A game with its own loading scenes should raise their canvas the same way, or popups show on top
  of the loading screen.
- With a loading scene, a route pair's **Custom Timing** no longer applies; the loading screen's show and hide
  durations do. Navigation timing logs a `releaseMs` stage.

## [1.0.0-beta.63]

- Tutorial overlay: the mascot keeps away from the target also when the bubble is anchored (not beside the target):
  with a target it sits above the bubble when the target is below it and below the bubble when the target is above.

## [1.0.0-beta.62]

- Tutorial overlay: beside a target the mascot sits on the bubble's far side from it (above a bubble above the
  target, below one below it) instead of always at **Mascot Offset**, so it no longer covers the target the hand
  points at. Without a target the offset applies as before.

## [1.0.0-beta.61]

- IAP server reporter: **Endpoint** is now one server address for both stores, and **Google Play Path** /
  **App Store Path** (default `/api/validateGooglePlayReceipt`, `/api/validateAppStoreReceipt`) are added to it per
  store, so one Remote Config value serves Android and iOS. The Android and iOS endpoint fields are gone: set
  Endpoint to the server address again.

## [1.0.0-beta.60]

- IAP server reporter: one **Endpoint Key** replaces the Android and iOS endpoint keys (an existing Android key
  carries over). For a different endpoint per platform, give the Remote Config entry Android and iOS provider keys
  or use a platform condition in the console; the Android and iOS endpoint fields stay as the fallbacks.

## [1.0.0-beta.59]

- Text styles: a text whose font is another copy of a listed font (same name; a build can hold one in Resources and
  one in an Addressables bundle) gets the style's outline preset again, drawn from that copy's atlas. Before, such
  texts lost their outline on devices while the Editor showed it.

- Haptics: each pattern now feels like itself instead of one long `Handheld.Vibrate`. Android plays the pattern's
  pulse from `HapticsConfig > Android Pulses` (milliseconds and strength 1-255; strength from Android 8), and iOS
  plays the system selection, impact (light, medium, heavy) or notification feedback. The provider reports
  `SemanticPatterns`. Existing configs get the package defaults; a game tunes them in its own config.

- IAP: `IAPServerPurchaseReporter` (**Game > IAP > Server Purchase Reporter**) posts each granted purchase to the
  game's server with the store receipt and device ids, with endpoints, API key and an on/off switch from fields or
  Remote Config; the answer decides sent, retry later or drop. `IIAPDeviceIdSource` gives the ids: Unity's device and
  vendor id, plus the Adjust id and advertising id when the Adjust Services installer is in the scene.

- Optimizer: an upgraded config is written to disk when the Editor loads or Analyze runs, also when the upgrade first
  ran during an import and its unsaved change was lost.

- Debug: the Debug popup's new **Overlays** section shows or hides the shortcut buttons (Back / Next), the FPS
  launcher and the on-screen logs, kept across launches, and opens Diagnostics while the FPS launcher is hidden.
  `DebugOverlaySettings` holds the choice; `UnityRuntimeDebugHost.Open()` opens the panel from code.

- Optimizer: a sprite imported for the first time with Sprite Mode Multiple becomes Single (managed field
  **Texture Sprite Mode**); sprites already imported keep their mode. Analyze lists a Multiple sheet with one sprite.
- Optimizer: new built-in **SFX** profile (Decompress On Load, mono, preload); Music Streaming no longer preloads and
  loads in the background. Profiles manage **Force To Mono**, **Preload** and **Load In Background**, and Analyze warns
  about an effect longer than the profile's **Decompress Max Seconds** (SFX: 1 s).
- Optimizer: a path rule with **Match Anywhere** matches its folder under any parent; new configs start with
  `Audio/Music`, `Audio/Ambience`, `Audio/Sfx` and `Audio/UI` rules. Older configs upgrade once (policy version 4)
  and keep any rule the team already set for those folders.

- IAP / Shop: `IAPPack.Sold In Shop` (on by default); a pack with it off stays in the catalog and is paid as usual,
  but the Shop does not list it, for a pack sold only from its own popup.

- Rewards: `RewardClaims.ClaimAsync` and `IAPPackPurchases.PurchaseAsync` return once the reward is saved or the
  purchase ends; the flight plays on without them, so the Shop and offer popups stay usable while coins fly.

- Rewards: `RewardClaims.ClaimAsync(RewardClaim)` pays and shows a reward in one call: once per grant id, an
  optional rewarded-ad bonus that multiplies the items (paid without an ad when rewarded ads are removed), and the
  flight from an origin. `RewardClaimButton` does the same from the inspector.
- Rewards: **Presentation > Kinds** and `RewardFlyOverride` on a request set the style, icon prefab, start / launch
  / land sounds and icon count per kind or per claim; fly icons are pooled.
- Rewards: `RewardTargetView` + `RewardTargetPresenterBinder` make any counter (such as a booster button) a flight
  target; `RewardBalances` reads the balance of any kind.
- IAP / Shop: `IAPPackPurchases.PurchaseAsync(productId, origin)` buys a pack and flies its items from the origin;
  the Shop flies them from the bought pack's row (`IShopView.PackAnchor`).

- UI Navigation: a popup can name an **Open Sound** and a **Close Sound** on its `UnityUIPopupNavigationTransition`;
  each plays as the popup starts to open or close, and an empty field plays nothing.

- Analytics: `AnalyticsConfig.Events Not Sent` lists event names that `Track` drops on purpose
  (`AnalyticsTrackStatus.DroppedNotSent`), so a game can omit events its tracking plan does not want, such as
  `ad_request` or `tutorial_step`.
- Tracking: `TrackingConfig` **Resource names** give one reward kind its own `resource_name`
  (`booster_complete_order` → `grip`). A reward handler that implements the new `IRewardBalanceSource` has the
  balance of each named kind reported as the `balance_<name>_n` user property.
- Tracking: a pack's `resource_earn` can report where it was bought apart from where the Shop opened:
  `ShopPresenterBinder.Earn Placement` and `IapPromotionTracking.TrackClick(…, earnPlacement)`
  (`EarnPlacementOf`); empty keeps the opening placement.

## [1.0.0-beta.47]

- Audio: `StopMusicAsync(key, fade)` stops the music only if that key is still the track when the stop runs, so a
  screen that leaves no longer stops the track the next screen asked for while it was loading.

- Documentation: Templates explains that packages hold code and their content ships as samples a game
  moves in and owns, with diagrams of the release flow and of how core, template and game meet at run time.

## [1.0.0-beta.46]

- Sync Addressables skips a package manifest's entry whose asset the game deleted after moving the sample in,
  so a game can remove sample content it does not use.

## [1.0.0-beta.45]

- `AdvertisingConfigurationInUse` (Advertising Editor) tells Editor tools which AdvertisingConfiguration the game
  runs with; the shell sets it from the feature set layers.

- **Breaking:** the shell's scenes, prefabs, configs, fonts and sounds ship as the **Shell** sample instead of
  package content; the package keeps the scripts. A game imports the sample and moves it into its own folder with
  *Game Setup > Package samples > Import And Move* (or *Assets > Unity Architect > Move Samples To Game*); the
  move keeps every GUID, so an existing game's references resolve to its own copies. Packaging: a content
  mapping's `files` (`all`, `code`, `content`) splits a part's scripts from its content.

## [1.0.0-beta.44]

- *Customize Screen For Game* gives a game a prefab variant of the Menu, Application UI or Splash screen and its
  own config pointing at it, listed in the game's feature set. Screen configs mark that field with `[ScreenPrefab]`;
  `SplashConfig` now names the shell's `SplashScreen.prefab`.

- Menu: the Menu scene mounts its screen from the prefab that `MenuScreenConfig` names, so a game shows its own
  menu screen by supplying that config; the scene no longer holds a `MenuScreen` instance.

- *Copy Example To Game* also copies from a sample imported into `Assets/Samples/<Package>/<Version>/<Sample>`
  (to `Assets/Game/<Game>/<Sample>/…`), and the build check flags a game's feature set that uses an imported
  sample's asset, which a game's Addressables do not register.

- Feature sets: a config from an Example feature set replaces the template's config of the same type, as a game's
  does (Game over Example over Template); before, the two clashed or the template's won by name order.

- Packaging: a package definition or bundle part can ship Package Manager `samples` from a mapping into
  `Samples~/<Name>`; the export lists them in package.json and keeps their `.meta` files.

## [1.0.0-beta.43]

- Scene: `UnitySceneContentMount` lets a package scene show a prefab that a config names; the scene root mounts it
  before building services, runs its participants with the scene when asked, and destroys it on shutdown.
- Application UI: the Persistent scene mounts the prefab named by `ApplicationUiConfig`, so a game shows its own
  application UI by supplying that config; the installer moved to `Services/ApplicationUiService` and also takes the
  game's `InAppNotificationConfig` and `ConnectivityPresentationConfig`.
- Splash: the screen moved from the scene into `Splash/Prefabs/SplashScreen.prefab`; `SplashConfig.Screen Prefab`
  names a game's own screen, empty keeps the shell's. A mount runs every outermost lifecycle participant of its
  prefab, not only those on the prefab root.

## [1.0.0-beta.42]

- A game can replace core and template logic: `ReplaceSingleton` puts the game's service in place of a registered
  one, from `GameFeatureInstaller.ReplaceServices`, which runs after every installer and only for installers of a
  Game-layer feature set. A service can be replaced once; collections and missing services stop the start.

## [1.0.0-beta.41]

- IAP Editor purchases open the Confirm / Cancel simulator when the core package names the module folder `Iap`
  (before, buying in the Editor failed with "IAP purchase simulator prefab is unavailable").
- Rewarded ads: `GameRewardedAds.CanShow` allows a placement whose format is removed and `ShowResultAsync` returns
  the whole result, `RewardEarned` without an ad for a removed format, so callers that check first still reward.

## [1.0.0-beta.40]

- Analytics: `Batch Size` defaults to 1 so providers that stamp the receive time (Firebase) log each event at its
  real time; `AnalyticsConfig.flushIntervalSeconds` (default 10) sends what still waits for a full batch.
- Analytics: a flush requested on pause, focus loss, low memory or quit reaches the providers before the callback
  returns, so a suspended app no longer holds its last events.
- Analytics composite: an event or user property one provider rejects is reported and skipped for that provider only;
  tracking throws only when every provider rejects it.

## [1.0.0-beta.39]

- Tutorial Shape highlight: the lit outline lines up with the target when the overlay image does not cover the
  camera's whole view, and its edge is smoother (half-size mask, two-ring spread).

## [1.0.0-beta.38]

- Tutorial: `TutorialStyle.highlight` chooses `Rect` (as before) or `Shape`, which lights only the target's outline
  from the renderers an `ITutorialHighlightSource` (or a scene `TutorialTarget`) lists. The shell overlay prefab has a
  `ShapeShade` image and a `spotlight` style.

## [1.0.0-beta.37]

- UI Navigation: a popup transition field that follows the shared config shows that config's value (greyed) in
  the Inspector instead of the stored default, and ticking it starts from the shared value.

## [1.0.0-beta.36]

- Popup transition Overrides in the Inspector: each checkbox sits before its field instead of over its label.

## [1.0.0-beta.35]

- Sandbox builds on devices log every enabled level: Logging ignores `Release Minimum Level` for a Sandbox
  `GameRuntimeConfig`, so analytics event logs and Information logs reach the console and the on-screen logs.
  Production keeps the filter.

## [1.0.0-beta.34]

- On-screen logs now render: their panel loads a default runtime theme; without it Unity drew nothing.
- Analytics Config: `Log Events On Device` replaces `Log Events In Development Builds` and works in any build; the
  Logging module's `LogConfig` decides the output. The old value carries over.

## [1.0.0-beta.33]

- UI Navigation: shared popup transition. `PopupTransitionConfig` (Fade or Pop) in the game's feature set configs
  sets every `UnityUIPopupNavigationTransition`; a popup overrides single fields in the Inspector and keeps the rest.
  No config keeps the old 0.2 s / 0.15 s fade. Settings and Shop popups and **Create Popup...** use the new
  transition.

## [1.0.0-beta.32]

- Localized Text: saving a changed fallback in the localization config refreshes texts in open scenes and Prefab Mode.

## [1.0.0-beta.31]

- Localized Text shows its key's fallback text in the Editor outside Play mode (scenes and prefabs).
- Game Runtime Config: Sandbox **Show Logs On Screen** with a minimum level shows Unity logs as toasts on their own
  layer, apart from game notifications.

## [1.0.0-beta.30]

- Optimizer: Analyze saves the config first, so unsaved config edits no longer stop it.

## [1.0.0-beta.29]

- Optimizer: the project's only config is activated, upgraded and saved on Editor load. Format rules no longer
  throw when Unity has no source info for a texture (Texture Inspector ArgumentException); alpha is assumed.

## [1.0.0-beta.28]

- Optimizer: each platform override has Format Rules (texture type, alpha, largest source side) read top to
  bottom, so small textures, normal maps and alpha textures stop blurring at the row's block size. Defaults: 4x4 for
  sources of 256 px or less, normal maps and alpha textures in Balanced; 6x6 for normal maps and alpha in Size
  Focused Android. The `OptimizeProfile:<id>` label picks a profile per asset. Older configs gain the rules once.

## [1.0.0-beta.27]

- Optimizer: profiles write Android and iOS texture overrides (ASTC; Android and iOS can differ, Size Focused
  uses 8x8 on Android and 6x6 on iOS) on import and in plans, and Restore removes an override a plan created. A
  Music Streaming profile and the `OptimizeSkip` asset label are added. The window activates a project's only
  config, Select lists configs when none is active, new configs import New Assets Only, and disabled buttons
  explain why on hover. Older configs upgrade once on Editor load; commit the changed config.

## [1.0.0-beta.26]

- Rewards: each reward in a pack or offer has an optional Icon, drawn by the Shop instead of the kind's icon, so a
  pack can show its own art per reward (a gift box for coins).

## [1.0.0-beta.25]

- Analytics: the event log also writes one entry per user property change (`[UserProperty] name = value` or
  `= cleared`), in order with the events, so the log shows everything the game sends. New
  `IAnalyticsUserPropertyObserver` for code that watches the same changes.

## [1.0.0-beta.24]

- Game Setup also lists the sample configs in the `Configs` folder of installed Unity Architect packages, copied into
  `Shared/Configs/Services/<Module>`; the game lists them itself.
- Analytics: the event log writes through the Logging service (source `Analytics`) when it is installed, so
  `LogConfig` applies; without it the Console output is unchanged.
- Analytics: `Log Events In Development Builds` on Analytics Config writes the same event log on devices in
  development builds.

## [1.0.0-beta.23]

- IAP: renaming a product in the IAP Manager also moves the id in every saved pack and prefab that references it.
- IAP: package sample catalogs and configurations give way to the project's own, so a game's ids no longer clash
  with the sample's and the IAP Manager selects the game's configuration.
- IAP: in the editor the store shows each product's fallback price instead of the fake store's 0.01.
- Shop: rewards without an icon are not drawn as empty tiles.

## [1.0.0-beta.22]

- Game Setup (Tools > Unity Architect > Game Setup, or the Architecture Dashboard): copies a template's examples and
  configs and the shell's configs into `Assets/Game/<Game>`, with references moved to the copies, adds them to the
  game's feature set and Addressables manifest, and records each copy in `<Game>GameSetupRecord`. A second run
  writes nothing; a template update is offered as a per-row Replace that keeps the copy's GUID and is blocked while
  the copy has uncommitted changes.

## [1.0.0-beta.21]

- Route Overrides: a From → To pair can turn on **Custom Timing** for its own cover and reveal seconds (0 cuts
  at once) in place of `TransitionConfig`'s. Pairs without it keep the shared times.

## [1.0.0-beta.20]

- Tracking: ad events report the game's placement (`GameRewardedAds.ShowAsync(placementId, trackingPlacement)`,
  `AdTrackingPlacements`); Shop purchases report the Shop's placement in `resource_earn`. Feature tracking covers
  only the features `TrackingConfig` lists, with a `placement`; other popups send no feature events.

## [1.0.0-beta.19]

- Feature set configs: a game's config is resolved before a template's, so a game's composite analytics provider
  replaces the template's Firebase provider.

## [1.0.0-beta.18]

- Shop: packs carry art (Icon, Shop Style); `ShopView` Sections draw each style with its own row template and list,
  such as a coin grid, with reward icons (`RewardIcons`). `ShopOpenButton` / `ShopRequest` open the Shop with the
  placement that opened it. A pack removes ads with the reward kind `remove_ads`.
- Player progress raises `Changed` when it first opens, as it does after a reload.

## [1.0.0-beta.17]

- Tracking follows the studio tracking template: `spend_resource`; `ad_impression` with revenue, `ad_source` and an
  upper-case `ad_format` (`ad_revenue` removed); `iap_purchase` with the click's `placement` and `show_type`;
  loading `placement` and `load_time`; features `feature_name`, `open_index`, `feature_duration`, and
  `feature_first_show`; balances `balance_<currency>_n`. Also `ad_request`, `iap_show`, `iap_click`.
- `TrackingConfig` with `[TrackingPlacement(kind)]`: each game lists its placements, booster-like reward kinds and
  earn reasons. `IdListPropertyDrawer` is the base of list pickers.

## [1.0.0-beta.16]

- Start-up: a feature set's Startup Loading Scene is now loaded and entered in place of the shell's, not only used
  by routing.

## [1.0.0-beta.15]

- UI: `UGuiImageSlot` keeps art set by code or data at its native size and proportions inside a box, with a demo
  sprite in the prefab; `UGuiTextStyle` can also set the mockup's text color and size; `UGuiLayoutChecks` finds
  stretched art, slots without a demo and unstyled texts; **Tools > Unity Architect > UI > Mockup Overlay** lays a
  mockup over the prefab being edited. Rules in `Documentation/UILayout.md`.

## [1.0.0-beta.14]

- Analytics: `CompositeAnalyticsProviderFactoryAsset` sends events to several providers; each keeps its own retry
  backlog, so one failing backend does not block the others.
- IAP: the purchase reporter contract (`IIAPPurchaseReporter`, `IAPPurchaseReporterFactoryAsset`) moved into the IAP
  module, so a provider package can report purchases.

## [1.0.0-beta.13]

- UI navigation: a screen or popup that shows, hides or pauses only stops taps; its controls keep their look instead
  of flashing the disabled tint (Slider, Dropdown and any Selectable with a color transition).
- Rewards: the flying icons are a prefab (`RewardFlyIcon`, set in `RewardsConfig`) and draw above popups instead of
  behind their background.

## [1.0.0-beta.12]

- Tutorial: `TutorialOverlay > Bubble Min Height` fits the bubble to its text, and the text follows the frame's body
  when the bubble flips below a target.

## [1.0.0-beta.11]

- Reward Presentation: granted rewards fly into their counters on screen; fly is the first style, and a reward
  reservation can be created outside the core. See `Shell/Persistent/Runtime/Rewards/README.md`.
- `UGuiToggleVisualStateView`: a toggle without Disabled art keeps its On/Off look while a popup or screen shows or
  closes, instead of falling back to its default sprite.

## [1.0.0-beta.10]

- IAP packs: `IAPPack` (rewards, purchase limit, timed sale product) in an `IAPPackCatalog`, sold by
  `IAPPackPurchaseProcessorFactory`. Purchases are granted through Rewards (grant id `iap_<order id>`) and counted
  per pack; `IAPPackService` lists the offers. See `Shell/Persistent/Runtime/IAP/README.md`.
- Purchase reports: an optional `IAPPurchaseReporterFactoryAsset` sends each new purchase to the game's backend through
  a saved retry queue; reporting never blocks a purchase.
- Shop lists the packs (`ShopPackRow`: title, rewards, price, sale price and time left). The example
  `GameIAPPurchaseProcessor` asset and the `premium_access` product were removed; the class stays.
- Rewards: `RewardEntry`, and a currency `nameKey` the Shop shows next to an amount.

## [1.0.0-beta.9]

- Editor: only the scenes the game runs with play through Bootstrap; any other scene, such as a test scene, plays
  on its own.
- LevelFlow: `RetryAsync` works while playing (for example from a pause popup) and after a win, the same states as
  `PlayAsync`. It still returns false while loading, saving a win or awaiting revive.

## [1.0.0-beta.8]

- Editor: the Scene Catalog window, the Scenes menu and Play through Bootstrap include the scenes a game's feature set
  adds, read the way the running game reads them. A game scene such as its own Menu now plays through Bootstrap.

## [1.0.0-beta.7]

- Startup Play Mode tests keep Play on their empty scene; scene loader cleanup test mutes its expected log.

## [1.0.0-beta.6]

- Settings: the Account panel has a Privacy entry that reopens the ads consent form. It shows only for players
  the consent provider marks as needing privacy options (GDPR).
- Advertising: `AdvertisingConsentSnapshot.IsPrivacyOptionsRequired`.

## [1.0.0-beta.5]

- Analytics consent mode: `NeverAsk` (default) collects from the first launch; `AlwaysAsk` shows the consent prompt.
- A build logs a red error when Analytics never asks while Advertising shows a consent form.
- Font profile applies its default font to the project's prefabs; `IconButton` for icon-only buttons; template
  examples stay out of a game's build.

## [1.0.0-beta.4]

- A new project runs without manual setup: the Bootstrap scene is added to Build Settings, TMP Essential Resources
  are imported and Addressables are synced on the first editor load. Play no longer hangs when Bootstrap is missing.
- The splash icon sync no longer warns in a project without `Assets/Game`.

## [1.0.0-beta.3]

- Font coverage build check: an empty Dynamic font passes when its source font has the glyphs (packaged fonts
  no longer fail every locale).
- Runtime mode build check: Sandbox builds need no Development Build; an Android App Bundle with a non-Production
  config logs a red error and still builds. Only an invalid runtime config stops the build.

## [1.0.0-beta.2]

- Ships the Editor automation bridge so games can be compiled and tested by tools.

## [1.0.0-beta.1]

- First bundled release: one git package instead of one registry package per module.
