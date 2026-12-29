# Capabilities

Everything the core (`main`) and the `level-base` template give a game, by what a game needs. Before building
anything, find the need here: use what exists, extend it in its owner, or build new. Update the block in the same
task that adds or changes a capability, a shared prefab or a shared config.

Each block:

- **Use**: the types to start from.
- **Prefab**: prefabs ready to use or copy. "None" means the game makes its own.
- **Config**: assets that hold the settings, with their type when the name does not say it.
- **Editor**: windows and menus.
- **Where**: the owner's folder. **Layer**: Core (`Assets/UnityArchitect`), Shell (`Assets/Game/Shell` on `main`) or
  Template (`Assets/Game/LevelBase` on `template/level-base`; its paths are not links here).
- **How**: the README with setup, extension and the rules of the part. Read it before changing the part.

Built from the code and the asset list on 2026-12-22 (main `bc1e393e`, level-base `99fd21fb`). Adding a shared part
or moving one to the core follows [Reusable Parts](ReusableParts.md).

## App start and flow

### Start, run and shut down the app
- Use: `UnityApplicationBootstrap`, installers under it
- Where: `Assets/UnityArchitect/Foundation/Platforms/Unity/Bootstrap` · Layer: Core
- How: [Bootstrap](../Assets/UnityArchitect/Foundation/Platforms/Unity/Bootstrap/README.md)

### Modules, services and lifetime without Unity
- Use: modules, the DI container, application lifetime, safe events, cancellation helpers
- Where: `Assets/UnityArchitect/Foundation/Core` · Layer: Core
- How: [Core](../Assets/UnityArchitect/Foundation/Core/README.md)

### Ordered startup: phases, steps, conditions, retries, timeouts, progress
- Use: `GameFlowStep`, phases and scopes
- Config: `Assets/Game/Shell/Shared/Configs/Flow/GameFlowPipelineConfig.asset`,
  `Assets/Game/Shell/Shared/Configs/Flow/Scopes/LoadingGameFlowPhaseScope.asset`,
  `Assets/Game/Shell/Shared/Configs/Flow/Conditions/SplashEnabledGameFlowCondition.asset`
- Where: `Assets/UnityArchitect/Foundation/GameFlow` · Layer: Core
- How: [GameFlow](../Assets/UnityArchitect/Foundation/GameFlow/README.md)

### Startup steps the shell runs
- Use: the step types in `Assets/Game/Shell/Shared/Flow/Steps`; each asset below has the type of its name, except
  `LoadPersistentServicesGameFlowStep.asset`, which is a `LoadSceneGameFlowStep`
- Config: in `Assets/Game/Shell/Shared/Configs/Flow/Steps`:
  - splash and loading: `EnterSplashGameFlowStep.asset`, `PlaySplashEnterGameFlowStep.asset`,
    `LoadLoadingSceneGameFlowStep.asset`, `EnterLoadingGameFlowStep.asset`
  - services: `LoadPersistentServicesGameFlowStep.asset`, `LoadSettingsGameFlowStep.asset`,
    `ApplyQualityGameFlowStep.asset`, `LoadFontProfileGameFlowStep.asset`, `LoadLocalGuestProfileGameFlowStep.asset`,
    `InitializePrivacyConsentGameFlowStep.asset`, `ResolveAnalyticsConsentGameFlowStep.asset`,
    `InitializeAnalyticsGameFlowStep.asset`, `RefreshRemoteConfigGameFlowStep.asset`,
    `CheckConnectivityGameFlowStep.asset`, `InitializePlayerAccountGameFlowStep.asset`,
    `InitializeIAPGameFlowStep.asset`, `InitializeAdvertisingGameFlowStep.asset`,
    `StartOptionalServicesGameFlowStep.asset`
  - route: `PrepareInitialRouteGameFlowStep.asset`, `LoadInitialRouteGameFlowStep.asset`,
    `EnterInitialRouteGameFlowStep.asset`, `ReleaseInitialSceneGameFlowStep.asset`
- Where: `Assets/Game/Shell/Shared/Flow` · Layer: Shell
- How: [Startup flow](../Assets/Game/Shell/README.md#startup-flow)

### The game's composition: features, installers, scenes it loads
- Use: `GameApplicationCompositionRoot`, `GameFeatureSet`, `GameFeatureInstaller`, `GameConfigOverrides`
- Config: `Assets/Game/Shell/Shared/Configs/GameRuntimeConfig.asset`; template
  `Assets/Game/LevelBase/Gameplay/GameFeatures/GameplayFeatureSet.asset`
- Where: `Assets/Game/Shell/Bootstrap` · Layer: Shell
- How: [Structure](../Assets/Game/Shell/README.md#structure), [Replacing core or template logic](../Assets/Game/Shell/README.md#replacing-core-or-template-logic)

### A message when the app cannot start
- Use: `UnityBootFailureHandler`, `UnityBootFailureOverlay`
- Where: `Assets/Game/Shell/Bootstrap/Runtime` · Layer: Shell
- How: [Startup flow](../Assets/Game/Shell/README.md#startup-flow)

### Splash screen
- Use: `SplashFlow`, `SplashView`, `SplashPresenter`
- Prefab: `Assets/Game/Shell/Splash/Prefabs/SplashScreen.prefab`
- Config: `Assets/Game/Shell/Splash/Configs/SplashConfig.asset` (`Enabled`), `Assets/Game/Shell/Splash/Configs/SplashScene.asset`
- Where: `Assets/Game/Shell/Splash` · Layer: Shell
- How: [Startup flow](../Assets/Game/Shell/README.md#startup-flow)

### Loading screen at start and between routes
- Use: `LoadingFlow`, `StartupLoadingView`, `NavigationLoadingView`
- Prefab: `Assets/Game/Shell/Loading/Prefabs/StartupLoadingScreen.prefab`,
  `Assets/Game/Shell/Loading/Prefabs/NavigationLoadingScreen.prefab`
- Config: `Assets/Game/Shell/Loading/Configs/LoadingConfig.asset`, `Assets/Game/Shell/Loading/Configs/LoadingScene.asset`,
  `Assets/Game/Shell/Loading/Configs/NavigationLoadingScene.asset`
- Where: `Assets/Game/Shell/Loading` · Layer: Shell
- How: [Navigation with a loading scene](../Assets/Game/Shell/README.md#navigation-with-a-loading-scene)

### Move between Menu, gameplay and other routes
- Use: `ApplicationRouteNavigator`, `ApplicationRoute`
- Config: `Assets/Game/Shell/Shared/Configs/Flow/ApplicationRoutingConfig.asset`,
  `Assets/Game/Shell/Shared/Configs/Flow/Routes/MenuRoute.asset`; template
  `Assets/Game/LevelBase/Gameplay/Configs/GameplayRoute.asset`
- Where: `Assets/Game/Shell/Shared/Routing` · Layer: Shell
- How: [Application routing](../Assets/Game/Shell/README.md#application-routing)

### Load scenes additively, with scene-scoped services
- Use: the scene registry and its Addressables adapter, `GameScene`
- Config: `Assets/Game/Shell/Shared/Configs/SceneCatalog.asset`; one `GameScene` per scene:
  `Assets/Game/Shell/Persistent/Configs/PersistentScene.asset`, `Assets/Game/Shell/Menu/Configs/MenuScene.asset`,
  the splash and loading scenes above; template `Assets/Game/LevelBase/Gameplay/Configs/GameplayScene.asset`
- Editor: *Tools > Unity Architect > Scenes > Scene Catalog*, toolbar *Scenes > Open Scene Catalog*, *Scenes > Play or Stop*
  (always through Bootstrap; Unity's Play button plays a scene outside the catalog on its own)
- Where: `Assets/UnityArchitect/Modules/Scene` · Layer: Core
- How: [Scene](../Assets/UnityArchitect/Modules/Scene/README.md), [Scene catalog editor](../Assets/Game/Shell/README.md#scene-catalog-editor)

### Cover scene changes and startup work
- Use: `ITransitionService`, a visual driver
- Config: `Assets/Game/Shell/Shared/Configs/TransitionConfig.asset`
- Where: `Assets/UnityArchitect/Modules/Transition` · Layer: Core
- How: [Transition](../Assets/UnityArchitect/Modules/Transition/README.md)

### Every frame, pause, focus, low memory and quit without a MonoBehaviour
- Use: `IUnityLifecycle` (`Updated`, `LateUpdated`, `FixedUpdated` and the application events); when a component's own
  `Update` fits better is [Unity Scripts](UnityScripts.md#running-every-frame)
- Where: `Assets/UnityArchitect/Modules/Lifecycle` · Layer: Core
- How: [Lifecycle](../Assets/UnityArchitect/Modules/Lifecycle/README.md)

### Set up a new game from the shell and a template
- Use: Game Setup (**Create Game**, command `game.create`), `ShellProjectSetup` (runs at Editor load)
- Editor: *Tools > Unity Architect > Game Setup*, *Tools > Unity Architect > Startup > Startup Settings*,
  *Assets > Unity Architect > Customize Screen For Game*, *Assets > Unity Architect > Move Samples To Game*,
  *Assets > Unity Architect > Copy Example To Game*
- Where: `Assets/Game/Shell/Editor/GameSetup`, `Assets/Game/Shell/Editor/Startup` · Layer: Shell
- How: [Game Setup](../Assets/Game/Shell/README.md#game-setup), [New project setup](../Assets/Game/Shell/README.md#new-project-setup)

## Screens, popups and UI parts

### Open screens and popups by route
- Use: UINavigation, `UnityUINavigationPopup`, payloads, the shared popup transition
- Config: `Assets/Game/Shell/Menu/Configs/MenuUINavigationCatalog.asset`,
  `Assets/Game/Shell/Persistent/Configs/PersistentUINavigationCatalog.asset`; template
  `Assets/Game/LevelBase/Gameplay/Configs/GameplayUINavigationCatalog.asset`
- Where: `Assets/UnityArchitect/Modules/UINavigation` · Layer: Core
- How: [Popup prefab standard](../Assets/UnityArchitect/Modules/UINavigation/README.md#popup-prefab-standard)

### Presenters bound to views, one lifecycle per scope
- Use: `ViewRoot`, presenter binders, `UnityUIScope`
- Where: `Assets/UnityArchitect/Modules/MVP`, `Assets/UnityArchitect/Modules/PresentationMVP` · Layer: Core
- How: [MVP](../Assets/UnityArchitect/Modules/MVP/README.md), [Presentation MVP](../Assets/UnityArchitect/Modules/PresentationMVP/README.md)

### Buttons and controls
- Use: `UGuiActionButtonView`, `UGuiSliderView`, `UGuiToggleView`, `UGuiSwitchView`, `UGuiDropdownView`,
  `UGuiLoadingSpinner`
- Prefab: `Assets/Game/Shell/Shared/Prefabs/Controls/ActionButton.prefab`, `IconButton.prefab`, `Slider.prefab`,
  `Toggle.prefab`, `Switch.prefab`, `Dropdown.prefab` (same folder)
- Config: `Assets/Game/Shell/Shared/Configs/ActionButtonMotionConfig.asset` (`UGuiActionButtonMotionConfig`, press motion)
- Where: `Assets/UnityArchitect/Modules/Presentation` · Layer: Core (prefabs Shell)
- How: [UGUI adapter](../Assets/UnityArchitect/Modules/Presentation/README.md#ugui-adapter)

### A long scrolling list
- Use: `UGuiVirtualizedListView`
- Prefab: `Assets/Game/Shell/Shared/Prefabs/Collections/VirtualizedListView.prefab`
- Where: `Assets/UnityArchitect/Modules/Presentation` · Layer: Core (prefab Shell)
- How: [UGUI adapter](../Assets/UnityArchitect/Modules/Presentation/README.md#ugui-adapter)

### Tabs that switch pages, pages that run only while shown
- Use: `UGuiTabBar`, `UGuiTabButton`, `UnityUIPageScope`
- Prefab: none
- Where: `Assets/UnityArchitect/Modules/Presentation` · Layer: Core
- How: [Tabs and pages](../Assets/UnityArchitect/Modules/Presentation/README.md#tabs-and-pages)

### Pages to swipe that repeat, move on by themselves and show dots
- Use: `UGuiPageCarousel`
- Prefab: none
- Where: `Assets/UnityArchitect/Modules/Presentation` · Layer: Core
- How: [Page carousel](../Assets/UnityArchitect/Modules/Presentation/README.md#page-carousel)

### Layout on every screen size: proportions, text styles, notch, tablets
- Use: `UGuiImageSlot`, `UGuiTextStyle`, `UGuiSafeAreaFitter`, `UGuiAdaptiveCanvasScaler`
- Editor: *Tools > Unity Architect > UI > Mockup Overlay*
- Where: `Assets/UnityArchitect/Modules/Presentation` · Layer: Core
- How: [UI Layout](UILayout.md)

### Texts in several languages, fonts per language
- Use: Localization, the TextMeshPro binding, `LocalizedFontProfile`
- Prefab: `Assets/Game/Shell/Shared/Prefabs/Text/LocalizedText.prefab`
- Config: `Assets/Game/Shell/Persistent/Configs/Services/Localization/LocalizationConfig.asset`,
  `Assets/Game/Shell/Persistent/Configs/Services/Localization/LocalizedFontProfile.asset`; TextMeshPro fonts in
  `Assets/Game/Shell/Shared/Fonts`: `NotoSansSDF.asset`, `NotoSansJPSDF.asset`, `NotoSansKRSDF.asset`,
  `NotoSansSCSDF.asset`, `RobotoSDF.asset` (each game picks its own fonts); Editor
  `Assets/Game/Shell/Editor/Localization/LocalizationFontCoverageProfile.asset`; template
  `Assets/Game/LevelBase/Gameplay/Configs/GameplayLocalizationConfig.asset`
- Editor: *Tools > Unity Architect > Localization*: *Localization Manager*, *Refresh Text Previews*,
  *Migrate Existing UI*
- Where: `Assets/UnityArchitect/Modules/Localization`, `Assets/UnityArchitect/Modules/PresentationLocalizationUGUI` · Layer: Core
- How: [Localization](../Assets/UnityArchitect/Modules/Localization/README.md)

### Banners and toasts above every screen
- Use: `IInAppNotificationService`, `InAppNotificationRequest`
- Prefab: `Assets/Game/Shell/Persistent/Prefabs/ApplicationUi/InAppNotifications/InAppNotificationBanner.prefab`,
  `InAppNotificationToast.prefab` (same folder)
- Config: `Assets/Game/Shell/Persistent/Configs/Services/ApplicationUi/InAppNotificationConfig.asset`
- Where: `Assets/Game/Shell/Persistent/Runtime/ApplicationUi` · Layer: Shell
- How: [ApplicationUi](../Assets/Game/Shell/Persistent/Runtime/ApplicationUi/README.md)

### A "needs a connection" popup, and features blocked offline
- Use: `IApplicationConnectivityRequirement`, `ConnectivityRequirementView`, `IConnectivityGate`
- Prefab: `Assets/Game/Shell/Persistent/Prefabs/ApplicationUi/Connectivity/ConnectivityRequirementPopup.prefab`
- Config: `Assets/Game/Shell/Persistent/Configs/Services/ApplicationUi/ConnectivityPresentationConfig.asset`,
  `Assets/Game/Shell/Persistent/Configs/Services/Network/ApplicationConnectivityAccessPolicy.asset` (`ConnectivityAccessPolicy`)
- Where: `Assets/Game/Shell/Persistent/Runtime/ApplicationUi`, `Assets/Game/Shell/Persistent/Runtime/Network` · Layer: Shell
- How: [ApplicationUi](../Assets/Game/Shell/Persistent/Runtime/ApplicationUi/README.md)

### UI that lives above every route
- Use: the ApplicationUi scope
- Prefab: `Assets/Game/Shell/Persistent/Prefabs/ApplicationUi/ApplicationUi.prefab`
- Config: `Assets/Game/Shell/Persistent/Configs/Services/ApplicationUi/ApplicationUiConfig.asset`
- Where: `Assets/Game/Shell/Persistent/Runtime/ApplicationUi` · Layer: Shell
- How: [ApplicationUi](../Assets/Game/Shell/Persistent/Runtime/ApplicationUi/README.md)

### A home screen with a Play button
- Use: `MenuView`, `MenuPresenter`; the next level number from the template (`NextLevelLabelView`)
- Prefab: `Assets/Game/Shell/Menu/Prefabs/MenuScreen.prefab`
- Config: `Assets/Game/Shell/Menu/Configs/MenuScreenConfig.asset`
- Where: `Assets/Game/Shell/Menu` · Layer: Shell
- How: [Structure](../Assets/Game/Shell/README.md#structure)

## Currency and rewards

### Hold and spend currencies
- Use: `Wallet`, `WalletSpend`, `RewardBalances`
- Config: `Assets/Game/Shell/Persistent/Configs/Services/Rewards/RewardsConfig.asset` (currencies)
- Editor: currency and reward pickers in `Assets/Game/Shell/Editor/Rewards`
- Where: `Assets/Game/Shell/Persistent/Runtime/Rewards` · Layer: Shell
- How: [Rewards](../Assets/Game/Shell/Persistent/Runtime/Rewards/README.md#parts)

### Give anything once per id, from any source
- Use: `RewardService`, `RewardGrant`, `RewardItem`, `IRewardHandler`
- Where: `Assets/Game/Shell/Persistent/Runtime/Rewards` · Layer: Shell
- How: [Rewards](../Assets/Game/Shell/Persistent/Runtime/Rewards/README.md#parts)

### A claim button, with or without a rewarded ad
- Use: `RewardClaims`, `RewardClaimButton`
- Prefab: none: put `RewardClaimButton` on the game's button
- Where: `Assets/Game/Shell/Persistent/Runtime/Rewards` · Layer: Shell
- How: [Claiming rewards](../Assets/Game/Shell/Persistent/Runtime/Rewards/README.md#claiming-rewards)

### A coin counter, and rewards flying into it
- Use: `WalletBalanceView`, `RewardTargetView`, `RewardPresentationService` (`Reserve`, `ReserveUpcoming`)
- Prefab: `Assets/Game/Shell/Persistent/Prefabs/Rewards/RewardFlyIcon.prefab`; the counter has no prefab
- Config: `Assets/Game/Shell/Persistent/Configs/Services/Rewards/RewardsConfig.asset` (icon per currency, presentation)
- Where: `Assets/Game/Shell/Persistent/Runtime/Rewards` · Layer: Shell
- How: [Showing rewards arriving](../Assets/Game/Shell/Persistent/Runtime/Rewards/README.md#showing-rewards-arriving)

### Coins for a won level, and a rewarded ad that doubles them
- Use: `LevelWinRewards`, `ILevelWinDouble`
- Prefab: template `Assets/Game/LevelBase/Gameplay/Result/Prefabs/LevelResultPopup.prefab`
- Config: template `LevelModeDefinition` (Win Rewards), `Assets/Game/LevelBase/Gameplay/Configs/Settings/GameplayConfig.asset`
  (Advertising)
- Where: `Assets/Game/LevelBase/Gameplay/Result/Runtime/Win` · Layer: Template
- How: level-base Gameplay README, Win rewards

## Purchases

### Connect to the stores, pending orders, confirmation, restore
- Use: Unity IAP v5 integration, `IAPCatalog`
- Prefab: `Assets/UnityArchitect/Modules/IAP/Editor/Simulation/IAPPurchaseSimulation.prefab` (Editor purchases)
- Config: `Assets/Game/Shell/Persistent/Configs/Services/IAP/IAPConfiguration.asset`,
  `Assets/Game/Shell/Persistent/Configs/Services/IAP/IAPCatalog.asset`
- Editor: *Tools > Unity Architect > IAP > IAP Manager*
- Where: `Assets/UnityArchitect/Modules/IAP` · Layer: Core
- How: [IAP](../Assets/UnityArchitect/Modules/IAP/README.md)

### Packs that give rewards or entitlements, and a restored pack's claim
- Use: `IAPPackCatalog`, `IAPPack`, `IAPPackPurchases`, `IAPPackClaims`
- Config: `Assets/Game/Shell/Persistent/Configs/Services/IAP/IAPPackCatalog.asset`,
  `Assets/Game/Shell/Persistent/Configs/Services/IAP/IAPPackPurchaseProcessor.asset`; example packs
  `Assets/Game/Shell/Persistent/Configs/Services/IAP/Packs/CoinsSmall.asset`, `CoinsLarge.asset`, `StarterPack.asset`
- Where: `Assets/Game/Shell/Persistent/Runtime/IAP` · Layer: Shell
- How: [How an order is granted](../Assets/Game/Shell/Persistent/Runtime/IAP/README.md#how-an-order-is-granted)

### The Shop popup and the button that opens it
- Use: `ShopView`, `ShopPackView`, `ShopOpenButton`
- Prefab: `Assets/Game/Shell/Menu/Shop/Prefabs/ShopPopup.prefab`, `Assets/Game/Shell/Menu/Shop/Prefabs/ShopPackRow.prefab`
- Where: `Assets/Game/Shell/Menu/Shop` · Layer: Shell
- How: [Shop](../Assets/Game/Shell/Persistent/Runtime/IAP/README.md#shop)

### One pack sold outside the Shop (Remove Ads, an offer)
- Use: `PackOfferPopupView`, `PackOfferPopupPresenter`, `PackOfferButton`, `PackOfferRow`
- Prefab: none: the game makes the popup and uses `PackOfferRow` on a `ShopPackView`
- Where: `Assets/Game/Shell/Menu/Shop` · Layer: Shell
- How: [Packs outside the Shop](../Assets/Game/Shell/Persistent/Runtime/IAP/README.md#packs-outside-the-shop)

### Report purchases to a backend, sent again until it answers
- Use: `IAPServerPurchaseReporter`, `IAPPurchaseReportQueue`
- Where: `Assets/Game/Shell/Persistent/Runtime/IAP` · Layer: Shell
- How: [Reporting purchases](../Assets/Game/Shell/Persistent/Runtime/IAP/README.md#reporting-purchases-to-a-backend)

### Remove Ads by a purchase or a pack's reward
- Use: `AdRemoval`, `AdRemovalPolicyFactory`, the `remove_ads` reward
- Config: template `Assets/Game/LevelBase/Gameplay/Configs/Settings/Services/Advertising/AdRemovalPolicy.asset`
- Where: `Assets/Game/Shell/Persistent/Runtime/Advertising` · Layer: Shell
- How: [Shell Advertising](../Assets/Game/Shell/Persistent/Runtime/Advertising/README.md)

## Ads

### Show ads by placement, without vendor ids in gameplay
- Use: `IAdvertisingService`, `AdvertisingPlacementAsset`, `AdvertisingCatalog`
- Prefab: Editor simulation in `Assets/UnityArchitect/Modules/Advertising/Editor/Simulation/Prefabs`:
  `AdvertisingSimulationAppOpen.prefab`, `AdvertisingSimulationBanner.prefab`, `AdvertisingSimulationInterstitial.prefab`,
  `AdvertisingSimulationMrec.prefab`, `AdvertisingSimulationNative.prefab`, `AdvertisingSimulationRewarded.prefab`,
  `AdvertisingSimulationRewardedInterstitial.prefab`
- Config: template `Assets/Game/LevelBase/Gameplay/Configs/Settings/Services/Advertising/AdvertisingConfiguration.asset`,
  `AdvertisingCatalog.asset`, `RewardedAdPlacement.asset` (`MaxRewardedAdAsset`) (same folder); the shell has none, so a
  game without that configuration ships without ads
- Editor: *Tools > Unity Architect > Advertising > Manager*
- Where: `Assets/UnityArchitect/Modules/Advertising` · Layer: Core
- How: [Advertising](../Assets/UnityArchitect/Modules/Advertising/README.md)

### AppLovin MAX as the ad provider
- Use: the MAX runtime and its advertising and privacy adapters
- Config: template `Assets/Game/LevelBase/Gameplay/Configs/Settings/Services/Advertising/AppLovinMAXAdvertisingProvider.asset`
- Where: `Assets/UnityArchitect/Providers/AppLovinMAX` · Layer: Core
- How: [AppLovin MAX](../Assets/UnityArchitect/Providers/AppLovinMAX/README.md)

### Rewarded ads that respect Remove Ads; pause while an ad shows; retry after an offline start
- Use: `GameRewardedAds`, `GameAdvertisingPresentationGuard`, `AdvertisingRecoveryCoordinator`
- Where: `Assets/Game/Shell/Persistent/Runtime/Advertising` · Layer: Shell
- How: [Shell Advertising](../Assets/Game/Shell/Persistent/Runtime/Advertising/README.md)

### An interstitial after a won level
- Use: `ILevelWinInterstitial`
- Config: template `Assets/Game/LevelBase/Gameplay/Configs/Settings/GameplayConfig.asset`
- Where: `Assets/Game/LevelBase/Gameplay/Result/Runtime/Win` · Layer: Template
- How: level-base Gameplay README, Results

## Levels and gameplay

### Level data contracts and a flow per gameplay route
- Use: LevelFlow
- Where: `Assets/UnityArchitect/Modules/LevelFlow` · Layer: Core
- How: [LevelFlow](../Assets/UnityArchitect/Modules/LevelFlow/README.md)

### Load a level prefab, run a mode's rules, save progress per mode
- Use: `GameplayLevelFlow`, `LevelMode`, `LevelModeDefinition`, `LevelCampaign`, `LevelSession`, `IGameplayLevels`
- Prefab: template `Assets/Game/LevelBase/Gameplay/Prefabs/GameplayScreen.prefab`,
  `Assets/Game/LevelBase/Gameplay/Prefabs/GameplayFeatures.prefab` (installers)
- Config: template `Assets/Game/LevelBase/Gameplay/Configs/Settings/GameplayConfig.asset`,
  `Assets/Game/LevelBase/Gameplay/Configs/Settings/LevelModeCatalog.asset`,
  `Assets/Game/LevelBase/Gameplay/Configs/GameplayScreenConfig.asset`
- Where: `Assets/Game/LevelBase/Gameplay/Level/Runtime` · Layer: Template
- How: level-base Gameplay README, Flow and Add a mode

### Many levels by address, packs, loop order
- Use: `LevelCatalog`, the level tools
- Editor: *Window > Game > Levels*, *Assets > Play This Level*
- Where: `Assets/Game/LevelBase/Gameplay/Level/Runtime`, `Assets/Game/LevelBase/Editor` · Layer: Template
- How: level-base Gameplay README, Add levels and Level tools

### Win and lose popup: next, retry, skip, home
- Use: `LevelResultPopupView`, `LevelResultPopupPresenter`, `LevelOutcome`
- Prefab: template `Assets/Game/LevelBase/Gameplay/Result/Prefabs/LevelResultPopup.prefab`
- Where: `Assets/Game/LevelBase/Gameplay/Result` · Layer: Template
- How: level-base Gameplay README, Results

### Cover a retry
- Use: the `Level Transition` field of `GameplayConfig`
- Prefab: template `Assets/Game/LevelBase/Gameplay/Level/Prefabs/LevelTransitionFade.prefab`
- Where: `Assets/Game/LevelBase/Gameplay/Level` · Layer: Template
- How: level-base Gameplay README, Results

### Pause popup: resume, home, retry
- Use: `PausePopupView`, `PausePopupPresenter`
- Prefab: template `Assets/Game/LevelBase/Gameplay/Pause/Prefabs/PausePopup.prefab`
- Where: `Assets/Game/LevelBase/Gameplay/Pause` · Layer: Template
- How: level-base Gameplay README, Layout

### The next level number on the Menu's Play button
- Use: `ILevelContinuation`, `NextLevelLabelView`
- Where: `Assets/Game/LevelBase/Gameplay/Level/Runtime` · Layer: Template
- How: level-base Gameplay README, Next level on the Menu

### A sample mode to copy: HUD, win and lose popups, rewarded claim, joystick
- Use: Mission (`MissionMode`, `MissionHud`, `WinPopupView`, `LosePopupView`, `MissionRewardedAdClaimService`)
- Prefab: template, in `Assets/Game/LevelBase/Gameplay/Examples/Mission/Prefabs`: `Hud/MissionHud.prefab`,
  `Popups/Result/WinPopup.prefab`, `Popups/Result/LosePopup.prefab`, `Controls/MovementJoystick.prefab`,
  `World/PlayerCharacter.prefab`, `World/EnergyOrb.prefab`, `Levels/MissionLevel1.prefab`, `MissionFeatures.prefab`
- Config: template `Assets/Game/LevelBase/Gameplay/Examples/Mission/Configs` (`MissionConfig`, `MissionModeConfig`,
  `MissionMode`, `MissionLevelModeCatalog`, `MissionGameplayConfig`, `MissionLocalizationConfig`,
  `MissionUINavigationCatalog`, `MissionSnapshotEventChannel`, `MissionAddressablesManifest`),
  `Assets/Game/LevelBase/Gameplay/Examples/Mission/GameFeatures/MissionFeatureSet.asset`
- Editor: *Assets > Unity Architect > Copy Example To Game*
- Where: `Assets/Game/LevelBase/Gameplay/Examples/Mission` · Layer: Template
- How: level-base Mission README

## Tutorial and guidance

### Tutorials as data: start signal, steps, allowed taps, done list
- Use: the Tutorial Systems and its Unity overlay
- Where: `Assets/UnityArchitect/Modules/Tutorial` · Layer: Core
- How: [Tutorial](../Assets/UnityArchitect/Modules/Tutorial/README.md)

### Highlight, bubble and hand; finished tutorials saved
- Use: `ITutorialService`, `TutorialOverlay`, `TutorialTarget`
- Prefab: `Assets/Game/Shell/Persistent/Prefabs/Tutorial/TutorialOverlay.prefab`
- Config: `Assets/Game/Shell/Persistent/Configs/Services/Tutorial/TutorialCatalog.asset`,
  `Assets/Game/Shell/Persistent/Configs/Services/Tutorial/TutorialConfig.asset`
- Where: `Assets/Game/Shell/Persistent/Runtime/Tutorial` · Layer: Shell
- How: [Shell Tutorial](../Assets/Game/Shell/Persistent/Runtime/Tutorial/README.md)

### Start a tutorial when a level's opening ends
- Use: `LevelTutorialSignals`, `GameplayConfig > Tutorial Level Start Signal`
- Where: `Assets/Game/LevelBase/Gameplay/Tutorial` · Layer: Template
- How: level-base Gameplay README, Flow

## Save, progress and accounts

### Save files with schema versions and migration
- Use: `IVersionedSaveService`
- Config: `Assets/Game/Shell/Persistent/Configs/Services/Save/SaveConfig.asset`
- Editor: *Tools > Unity Architect > Save > Save Manager*, toolbar *Data* (open, clear save files, PlayerPrefs, all local data)
- Where: `Assets/UnityArchitect/Modules/Save` · Layer: Core
- How: [Save](../Assets/UnityArchitect/Modules/Save/README.md)

### Typed player progress, journal and cloud sync
- Use: PlayerProgress session, definitions and cloud adapters
- Where: `Assets/UnityArchitect/Modules/PlayerProgress` · Layer: Core
- How: [PlayerProgress](../Assets/UnityArchitect/Modules/PlayerProgress/README.md)

### The game's progress policy and its editor
- Use: `GamePlayerProgressService`, `GamePlayerProgressCatalog`; `PlayerProgressEdit` for one saved change
- Editor: *Tools > Unity Architect > Player Progress > Player Progress Manager*
- Where: `Assets/Game/Shell/Persistent/Runtime/PlayerProgress`, `Assets/Game/Shell/Editor/PlayerProgress` · Layer: Shell
- How: [Shell PlayerProgress](../Assets/Game/Shell/Persistent/Runtime/PlayerProgress/README.md)

### Who the player is: guest, Unity Authentication, Player Accounts
- Use: Authentication
- Where: `Assets/UnityArchitect/Modules/Authentication` · Layer: Core
- How: [Authentication](../Assets/UnityArchitect/Modules/Authentication/README.md)

### Login providers, cloud save and progress lookup for the game
- Use: `GamePlayerAccountService`, Player Cloud configs
- Config: in `Assets/Game/Shell/Persistent/Configs/Services/Identity`: `PlayerCloudConfig.asset`,
  `UnityCloudConfig.asset` (`UnityPlayerProgressCloudConfig`), `UnityCloudCodeLookupConfig.asset`,
  `UnityPlayerAccountsLoginConfig.asset`, `UnityPlayerAuthenticationConfig.asset`
- Where: `Assets/Game/Shell/Persistent/Runtime/Identity`, `Assets/Game/Shell/Editor/Identity` · Layer: Shell
- How: [Identity](../Assets/Game/Shell/Persistent/Runtime/Identity/README.md)

## Settings and privacy

### Volumes, vibration, quality and language, saved
- Use: `GameSettings`, `IGameSettingsPersistence`
- Config: `Assets/Game/Shell/Persistent/Configs/Services/Settings/GameSettingsDefaults.asset`
- Editor: *Tools > Unity Architect > Settings > Settings Manager*
- Where: `Assets/Game/Shell/Persistent/Runtime/Settings` · Layer: Shell
- How: [Shell Settings](../Assets/Game/Shell/Persistent/Runtime/Settings/README.md)

### A Settings popup: sound, notifications, privacy, account
- Use: `SettingsView`, `SoundSettingsView`, `NotificationSettingsView`, `PrivacySettingsView`, `AccountSettingsView`
- Prefab: `Assets/Game/Shell/Menu/Settings/Prefabs/SettingsPopup.prefab`
- Config: `Assets/Game/Shell/Persistent/Configs/Services/LocalNotifications/SettingsNotificationConfig.asset` (the daily
  notification)
- Where: `Assets/Game/Shell/Menu/Settings` · Layer: Shell
- How: [Privacy in Settings](../Assets/Game/Shell/README.md#privacy-in-settings)

### Consent per purpose that gates analytics and ads
- Use: Privacy Consent, the app-owned provider
- Config: in `Assets/Game/Shell/Persistent/Configs/Services/Privacy`: `PrivacyConfiguration.asset`,
  `PrivacyConsentCatalog.asset`, `AppOwnedPrivacyProvider.asset`
- Editor: *Tools > Unity Architect > Privacy > Manager*
- Where: `Assets/UnityArchitect/Modules/Privacy` · Layer: Core
- How: [Privacy](../Assets/UnityArchitect/Modules/Privacy/README.md)

### The analytics consent popup
- Use: Analytics consent presentation
- Prefab: `Assets/Game/Shell/Persistent/Prefabs/ApplicationUi/Analytics/AnalyticsConsentPopup.prefab`
- Config: `Assets/Game/Shell/Persistent/Configs/Services/Analytics/AnalyticsConsentPresentationConfig.asset`
- Where: `Assets/Game/Shell/Persistent/Runtime/Analytics` · Layer: Shell
- How: [Privacy in Settings](../Assets/Game/Shell/README.md#privacy-in-settings)

### Runtime permissions
- Use: the shell's permission setup
- Where: `Assets/Game/Shell` · Layer: Shell
- How: [Runtime permissions](../Assets/Game/Shell/README.md#runtime-permissions)

## Sound and haptics

### Music and sounds through one service
- Use: `IAudioService`, `IAudioSuspension`; volume and pitch of one sound: `SfxPlayOptions`
- Editor: *Tools > Unity Architect > Audio > Audio Manager*
- Where: `Assets/UnityArchitect/Modules/Audio`, `Assets/Game/Shell/Persistent/Runtime/Audio` · Layer: Core, Shell
- How: [Audio](../Assets/UnityArchitect/Modules/Audio/README.md)

### Vibration by meaning, rate limited
- Use: `IHapticsService`, `HapticPattern`
- Config: `Assets/Game/Shell/Persistent/Configs/Services/Haptics/HapticsConfig.asset`
- Where: `Assets/UnityArchitect/Modules/Haptics`, `Assets/Game/Shell/Persistent/Runtime/Mobile` · Layer: Core, Shell
- How: [Haptics](../Assets/UnityArchitect/Modules/Haptics/README.md)

### UI sounds and haptics on taps
- Use: `IUiSensoryFeedbackService`, `UGuiButtonSensoryFeedback`
- Config: `Assets/Game/Shell/Persistent/Configs/Services/Presentation/UiSensoryFeedbackProfile.asset`
- Where: `Assets/Game/Shell/Persistent/Runtime/Presentation` · Layer: Shell
- How: [UI Sensory Feedback](../Assets/Game/Shell/Persistent/Runtime/Presentation/README.md)

## Analytics and tracking

### Send events with validation, a queue and consent
- Use: `IAnalyticsService`, analytics providers
- Config: `Assets/Game/Shell/Persistent/Configs/Services/Analytics/AnalyticsConfig.asset`,
  `Assets/Game/Shell/Persistent/Configs/Services/Analytics/AnalyticsOperationalCollectionEnabled.asset` (`BoolVariable`);
  template providers in `Assets/Game/LevelBase/Gameplay/Configs/Settings/Services/Analytics`: `AnalyticsProvider.asset`
  (composite), `FirebaseAnalyticsProvider.asset`, `AdjustAnalyticsProvider.asset`
- Where: `Assets/UnityArchitect/Modules/Analytics`, `Assets/Game/Shell/Persistent/Runtime/Analytics` · Layer: Core, Shell
- How: [Analytics](../Assets/UnityArchitect/Modules/Analytics/README.md)

### Firebase Analytics and Consent Mode
- Use: the Firebase runtime and analytics adapter
- Editor: *Tools > Unity Architect > Analytics > Firebase DebugView*
- Where: `Assets/UnityArchitect/Providers/Firebase`, `Assets/UnityArchitect/Modules/Analytics/Providers/Firebase` · Layer: Core
- How: [Firebase](../Assets/UnityArchitect/Providers/Firebase/README.md), [Firebase Analytics](../Assets/UnityArchitect/Modules/Analytics/Providers/Firebase/README.md)

### Attribution with Adjust
- Use: the Adjust provider
- Config: `Assets/UnityArchitect/Providers/Adjust/Configs/AdjustConfig.asset`,
  `Assets/UnityArchitect/Providers/Adjust/Configs/AdjustAnalyticsProvider.asset`; template copies in
  `Assets/Game/LevelBase/Gameplay/Configs/Settings/Services/Adjust` and `.../Services/Analytics`
- Where: `Assets/UnityArchitect/Providers/Adjust` · Layer: Core
- How: [Adjust](../Assets/UnityArchitect/Providers/Adjust/Runtime/README.md)

### The studio's events: ads, purchases, loading, rewards, user properties
- Use: `TrackingConfig`, the tracking observers, `TrackingPlacementAttribute`
- Config: `Assets/Game/Shell/Persistent/Configs/Services/Tracking/TrackingConfig.asset`
- Where: `Assets/Game/Shell/Persistent/Runtime/Tracking` · Layer: Shell
- How: [Tracking](../Assets/Game/Shell/Persistent/Runtime/Tracking/README.md)

### Level start, win and loss events
- Use: `LevelAnalytics`, `ILevelAnalyticsContributor`
- Where: `Assets/Game/LevelBase/Gameplay/Runtime/Analytics` · Layer: Template
- How: level-base Gameplay README, Ads, analytics and remote config

## Remote config and notifications

### Values changed from a server, with local defaults
- Use: `IRemoteConfigService`
- Config: `Assets/Game/Shell/Persistent/Configs/Services/RemoteConfig/RemoteConfigDefaults.asset` (`RemoteConfigConfig`);
  template `Assets/Game/LevelBase/Gameplay/Configs/Settings/Services/RemoteConfig/LevelBaseRemoteConfig.asset`,
  `FirebaseRemoteConfigSource.asset` (same folder)
- Editor: *Tools > Unity Architect > Remote Config > Remote Config Manager*
- Where: `Assets/UnityArchitect/Modules/RemoteConfig` · Layer: Core
- How: [RemoteConfig](../Assets/UnityArchitect/Modules/RemoteConfig/README.md)

### Refresh remote values when the app comes back
- Use: `RemoteConfigResumeRefresher`
- Where: `Assets/Game/Shell/Persistent/Runtime/RemoteConfig` · Layer: Shell
- How: [Shell Remote Config](../Assets/Game/Shell/Persistent/Runtime/RemoteConfig/README.md)

### Local notifications on Android and iOS
- Use: local notifications
- Config: `Assets/Game/Shell/Persistent/Configs/Services/LocalNotifications/LocalNotificationsConfig.asset`
- Editor: *Tools > Unity Architect > Local Notifications > Local Notifications Manager*
- Where: `Assets/UnityArchitect/Modules/LocalNotifications` · Layer: Core
- How: [LocalNotifications](../Assets/UnityArchitect/Modules/LocalNotifications/README.md)

## Assets, loading and rendering

### Load and release assets through Addressables
- Use: Resource contracts and the Addressables adapter
- Where: `Assets/UnityArchitect/Modules/Resource` · Layer: Core
- How: [Resource](../Assets/UnityArchitect/Modules/Resource/README.md)

### Keep Addressables in step with each owner's manifest
- Use: `AddressablesManifest`, `AddressablesSync`
- Config: `Assets/Game/Shell/Editor/ShellAddressablesManifest.asset`; template
  `Assets/Game/LevelBase/Editor/LevelBaseAddressablesManifest.asset`
- Editor: *Tools > Unity Architect > Sync Addressables*, *Tools > Unity Architect > Create Addressables Manifests From Groups*
- Where: `Assets/Game/Shell/Editor/Addressables` · Layer: Shell
- How: [Addressables Sync](../Assets/Game/Shell/Editor/Addressables/README.md); which group an asset goes to:
  [Grouping Addressable assets](Tasks/Addressables.md)

### Reuse objects instead of creating them
- Use: `IObjectPool<T>`, GameObject pools
- Where: `Assets/UnityArchitect/Modules/Pooling` · Layer: Core
- How: [Pooling](../Assets/UnityArchitect/Modules/Pooling/README.md)

### Cut import cost and build size per platform
- Use: Optimizer profiles
- Editor: *Tools > Unity Architect > Optimizer*
- Where: `Assets/UnityArchitect/Modules/Optimization` · Layer: Core
- How: [Optimization](../Assets/UnityArchitect/Modules/Optimization/README.md)

### Render pipeline
- Config: in `Assets/Game/Shell/Shared/Rendering`: `UniversalRenderPipelineAsset.asset`, `UniversalRenderer.asset`,
  `UniversalRenderPipelineGlobalSettings.asset`, `DefaultVolumeProfile.asset` (Unity URP types)
- Where: `Assets/Game/Shell/Shared/Rendering` · Layer: Shell
- How: none yet

## Infrastructure

### Event channels and shared values as assets
- Use: event channels, runtime variables (`BoolVariable`, ...), constant-or-variable references
- Where: `Assets/UnityArchitect/Modules/Events` · Layer: Core
- How: [Events](../Assets/UnityArchitect/Modules/Events/README.md)

### Logging with levels
- Use: `ILogService`
- Config: `Assets/Game/Shell/Persistent/Configs/Services/Logging/LogConfig.asset`
- Where: `Assets/UnityArchitect/Modules/Logging` · Layer: Core
- How: [Logging](../Assets/UnityArchitect/Modules/Logging/README.md)

### Debug pages, and a QA popup that changes the game
- Use: the Diagnostics host, `IGameDebugSection`
- Prefab: `Assets/Game/Shell/Persistent/Debug/Prefabs/DebugPopup.prefab`
- Config: `Assets/Game/Shell/Persistent/Configs/Services/Diagnostics/DiagnosticsUiConfig.asset`
- Where: `Assets/UnityArchitect/Modules/Diagnostics`, `Assets/Game/Shell/Persistent/Debug` · Layer: Core, Shell
- How: [GameDebug](../Assets/Game/Shell/Persistent/Debug/Runtime/GameDebug/README.md),
  [Debugging pages](../Assets/Game/Shell/Persistent/Debug/Runtime/Debugging/README.md)

### Wall clock, monotonic and game time
- Use: `IGameClock` and the other clocks
- Where: `Assets/UnityArchitect/Modules/Time` · Layer: Core
- How: [Time](../Assets/UnityArchitect/Modules/Time/README.md)

### Delayed and repeating callbacks on Unity time
- Use: the scheduler
- Where: `Assets/UnityArchitect/Modules/Scheduling` · Layer: Core
- How: [Scheduling](../Assets/UnityArchitect/Modules/Scheduling/README.md)

### Short work on the main thread from a worker
- Use: `IMainThreadDispatcher`
- Where: `Assets/UnityArchitect/Modules/Threading` · Layer: Core
- How: [Threading](../Assets/UnityArchitect/Modules/Threading/README.md)

### Input maps and actions without Unity types in game code
- Use: `IInputService`, `IInputMap`, `IInputAction`
- Where: `Assets/UnityArchitect/Modules/Input` · Layer: Core
- How: [Input](../Assets/UnityArchitect/Modules/Input/README.md)

### Quality presets by id
- Use: the quality service
- Config: `Assets/Game/Shell/Persistent/Configs/Services/Quality/QualityConfig.asset`
- Where: `Assets/UnityArchitect/Modules/Quality` · Layer: Core
- How: [Quality](../Assets/UnityArchitect/Modules/Quality/README.md)

### Network status and backend reachability
- Use: `INetworkStatus`, `IConnectivityMonitor`; offline blocking through `IConnectivityGate` (see Screens)
- Config: `Assets/Game/Shell/Persistent/Configs/Services/Network/NetworkConfig.asset` (`UnityNetworkConfig`)
- Where: `Assets/UnityArchitect/Modules/Network`, `Assets/Game/Shell/Persistent/Runtime/Network` · Layer: Core, Shell
- How: [Network](../Assets/UnityArchitect/Modules/Network/README.md)

### Inspector pickers, hierarchy headers, finding assets and references
- Use: the picker attributes (see [Inspector Fields](InspectorFields.md)), the Hierarchy header, the Asset Finder
- Editor: *Tools > Unity Architect > Assets > Asset Finder*, *Assets > Find References In Project*,
  *GameObject > Unity Architect > Hierarchy Header*
- Where: `Assets/UnityArchitect/Modules/Inspector` · Layer: Core
- How: [Inspector](../Assets/UnityArchitect/Modules/Inspector/README.md)

### Install only the packages the used modules need
- Editor: *Tools > Unity Architect > Package Setup*
- Where: `Assets/UnityArchitect/Foundation/Core/Editor/PackageManagement` · Layer: Core
- How: [Package Setup](../Assets/UnityArchitect/Foundation/Core/Editor/PackageManagement/README.md)

### Run Edit Mode tests in the open Editor from a tool
- Use: the Automation bridge, `find_tests.py`
- Where: `Assets/UnityArchitect/Foundation/Platforms/Unity/Automation` · Layer: Core
- How: [Automation](../Tools/UnityArchitect.Automation/README.md)

### Build prefabs, create and set assets, check and render them from a tool
- Use: Editor commands `prefab.apply`, `asset.create`, `asset.set`, `asset.move`, `font.apply`, `prefab.check`,
  `prefab.render`, `popup.create`, `addressables.register`, `play.run`
  (run the game, tap, screenshot, measure frames, logs)
- Where: `Assets/UnityArchitect/Foundation/Platforms/Unity/Automation/Editor/AssetCommands`, each module's
  `Editor/**/Automation` · Layer: Core
- How: [Editor commands](../Tools/UnityArchitect.Automation/README.md#editor-commands)

### Check Unity files: metas, GUIDs, broken references, atlases, art proportions, asset names and folders
- Use: `Tools/UnityArchitect.Validation/unity_files.py` (run by `check_source.py`)
- Where: `Tools/UnityArchitect.Validation` · Layer: Core
- How: [Validation](../Tools/UnityArchitect.Validation/README.md)

### Find game names in the core or a template
- Use: `Tools/UnityArchitect.Validation/game_names.py --game ../<game>`
- Where: `Tools/UnityArchitect.Validation` · Layer: Core
- How: [Validation](../Tools/UnityArchitect.Validation/README.md#game-names-in-the-core-or-a-template)

### See modules, dependencies, startup and validation in one window
- Editor: *Tools > Unity Architect > Architecture Dashboard*, *Tools > Unity Architect > Architecture > Export Manifest*
- Where: `Assets/Game/Shell/Editor/Architecture` · Layer: Shell
- How: [Architecture Dashboard](../Assets/Game/Shell/Editor/Architecture/README.md)

## Proposing a new capability

A game that builds something new answers first: would another game need it? If yes, propose it for the core or
the template: what it does, which game values stay in configs, which layer owns it. Promote it only with approval.
If no, keep it in the game. [Reusable Parts](ReusableParts.md) keeps the rules for adding a shared part.
