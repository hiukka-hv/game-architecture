# Capabilities

What the core (`main`) and the `level-base` template already give a game, by what a game needs. Before building
anything, look here: use what exists, extend it in its owner, or build new. Update the row in the same task that
adds or changes a capability.

Rows are an overview read from each README and its public types (main `6f88fea0`, level-base `99fd21fb`,
2026-12-22). Read the linked README and the code before relying on a detail.

Layers: **Core** = `Assets/UnityArchitect` (Foundation, Modules, Providers); **Shell** = `Assets/Game/Shell` on
`main`; **Template** = `Assets/Game/LevelBase` on `template/level-base`. All ship to games as packages. Template
paths are on that branch, so they are not links here.

| Column | Meaning |
| --- | --- |
| Need | What a game wants to do, in its words |
| Use | The types or assets to start from |
| Where | Folder of the owner |
| Layer | Core, Shell or Template |
| How | The README that shows setup and extension |

## App start and flow
Bootstrap, startup pipeline, splash, loading, scenes and transitions, pause and quit.

| Need | Use | Where | Layer | How |
| --- | --- | --- | --- | --- |
| Start, run and shut down the app from one scene | `UnityApplicationBootstrap`, composition root | `Foundation/Platforms/Unity/Bootstrap` | Core | [Bootstrap](../Assets/UnityArchitect/Foundation/Platforms/Unity/Bootstrap/README.md) |
| Modules, services and the app lifetime without Unity | Modules, DI container, lifetime, safe events | `Foundation/Core` | Core | [Core](../Assets/UnityArchitect/Foundation/Core/README.md) |
| Ordered startup with phases, conditions, retries, timeouts and progress | GameFlow phases and steps | `Foundation/GameFlow` | Core | [GameFlow](../Assets/UnityArchitect/Foundation/GameFlow/README.md) |
| The game's composition: which features, installers and scenes load | `GameApplicationCompositionRoot`, `GameFeatureSet`, feature installers | `Shell/Bootstrap` | Shell | [Shell](../Assets/Game/Shell/README.md#startup-flow) |
| A splash and a loading screen | `SplashFlow`, `LoadingFlow`, their views and configs | `Shell/Splash`, `Shell/Loading` | Shell | [Shell](../Assets/Game/Shell/README.md#startup-flow) |
| Move between Menu, gameplay and other routes, with or without loading | `ApplicationRouteNavigator`, `ApplicationRoute` | `Shell/Shared/Routing` | Shell | [Routing](../Assets/Game/Shell/README.md#application-routing) |
| Load scenes additively with scene-scoped services | Scene registry and Addressables adapter | `Modules/Scene` | Core | [Scene](../Assets/UnityArchitect/Modules/Scene/README.md) |
| Cover scene changes, startup work and boot failures | `ITransitionService`, visual driver | `Modules/Transition` | Core | [Transition](../Assets/UnityArchitect/Modules/Transition/README.md) |
| Pause, focus and quit callbacks without a MonoBehaviour | Lifecycle service | `Modules/Lifecycle` | Core | [Lifecycle](../Assets/UnityArchitect/Modules/Lifecycle/README.md) |
| Copy the shell into a new game and set it up | Game Setup, `ShellProjectSetup` | `Shell/Editor/GameSetup`, `Shell/Editor/Startup` | Shell | [Game Setup](../Assets/Game/Shell/README.md#game-setup) |

## Screens, popups and UI parts
Navigation, popups, MVP, text and localization, tabs, carousels, layout.

| Need | Use | Where | Layer | How |
| --- | --- | --- | --- | --- |
| Open screens and popups by route, with payloads and a shared transition | UINavigation, popup prefab standard | `Modules/UINavigation` | Core | [UINavigation](../Assets/UnityArchitect/Modules/UINavigation/README.md) |
| Presenters bound to views with one lifecycle per scope | `ViewRoot`, presenter binders | `Modules/MVP`, `Modules/PresentationMVP` | Core | [MVP](../Assets/UnityArchitect/Modules/MVP/README.md) |
| Buttons, sliders, toggles, lists, tabs, carousels, safe area | UGUI adapter parts | `Modules/Presentation` | Core | [Reusable Parts](ReusableParts.md#layout-and-controls) |
| Texts in several languages, switched at run time | Locale tables, TextMeshPro binding | `Modules/Localization`, `Modules/PresentationLocalizationUGUI` | Core | [Localization](../Assets/UnityArchitect/Modules/Localization/README.md) |
| Banners and toasts above every route; a "needs connection" screen | `IInAppNotificationService`, `ConnectivityRequirement*` | `Shell/Persistent/Runtime/ApplicationUi` | Shell | [ApplicationUi](../Assets/Game/Shell/Persistent/Runtime/ApplicationUi/README.md) |
| A home screen with a Play button | `MenuView`, `MenuPresenter` | `Shell/Menu` | Shell | [Shell](../Assets/Game/Shell/README.md#structure) |
| Lay out a screen from a mockup on many sizes | Canvas reference, anchors, safe area | `Documentation` | Core | [UI Layout](UILayout.md) |

## Currency and rewards
Wallet, granting, claims, reward flights and counters.

| Need | Use | Where | Layer | How |
| --- | --- | --- | --- | --- |
| Hold and spend currencies | `Wallet`, `WalletSpend`, `RewardBalances` | `Shell/Persistent/Runtime/Rewards` | Shell | [Rewards](../Assets/Game/Shell/Persistent/Runtime/Rewards/README.md#parts) |
| Give anything once per id, from any source | `RewardService`, `RewardGrant`, `IRewardHandler` | `Shell/Persistent/Runtime/Rewards` | Shell | [Rewards](../Assets/Game/Shell/Persistent/Runtime/Rewards/README.md#parts) |
| A claim button, with or without a rewarded ad | `RewardClaims`, `RewardClaimButton` | `Shell/Persistent/Runtime/Rewards` | Shell | [Claiming](../Assets/Game/Shell/Persistent/Runtime/Rewards/README.md#claiming-rewards) |
| A coin counter, and rewards flying into it | `WalletBalanceView`, `RewardTargetView`, `RewardPresentationService` | `Shell/Persistent/Runtime/Rewards` | Shell | [Showing rewards](../Assets/Game/Shell/Persistent/Runtime/Rewards/README.md#showing-rewards-arriving) |
| Coins paid for a won level, and a rewarded ad that doubles them | `LevelWinRewards`, `ILevelWinDouble` | `Gameplay/Flow/Level` | Template | level-base Gameplay README, Win rewards |

## Purchases
Store, packs, Shop, offers outside the Shop, Remove Ads, restore.

| Need | Use | Where | Layer | How |
| --- | --- | --- | --- | --- |
| Connect to the stores, pending orders, confirmation, restore | Unity IAP v5 integration, Catalog | `Modules/IAP` | Core | [IAP](../Assets/UnityArchitect/Modules/IAP/README.md) |
| Packs that give rewards or entitlements, and a restored pack's claim | `IAPPackCatalog`, `IAPPackPurchases`, `IAPPackClaims` | `Shell/Persistent/Runtime/IAP` | Shell | [Shell IAP](../Assets/Game/Shell/Persistent/Runtime/IAP/README.md#how-an-order-is-granted) |
| A Shop popup, a pack popup outside the Shop, pack rows in a screen | `ShopView`, `PackOfferPopup*`, `PackOfferRow` | `Shell/Menu/Shop` | Shell | [Reusable Parts](ReusableParts.md#shop-and-packs) |
| Report purchases to a backend | `IAPServerPurchaseReporter` | `Shell/Persistent/Runtime/IAP` | Shell | [Reporting](../Assets/Game/Shell/Persistent/Runtime/IAP/README.md#reporting-purchases-to-a-backend) |
| Remove Ads from a pack | `AdRemoval`, `AdRemovalPolicyFactory`, `remove_ads` reward | `Shell/Persistent/Runtime/Advertising` | Shell | [Shell Advertising](../Assets/Game/Shell/Persistent/Runtime/Advertising/README.md) |

## Ads
Interstitial, rewarded, banner, placements, ad-free.

| Need | Use | Where | Layer | How |
| --- | --- | --- | --- | --- |
| Show ads by placement without vendor ids in gameplay | `AdvertisingPlacementAsset`, advertising service | `Modules/Advertising` | Core | [Advertising](../Assets/UnityArchitect/Modules/Advertising/README.md) |
| AppLovin MAX as the ad provider | MAX runtime and adapters | `Providers/AppLovinMAX` | Core | [AppLovin MAX](../Assets/UnityArchitect/Providers/AppLovinMAX/README.md) |
| Rewarded ads, a guard over fullscreen ads, retry after an offline start | `GameRewardedAds`, `GameAdvertisingPresentationGuard`, `AdvertisingRecoveryCoordinator` | `Shell/Persistent/Runtime/Advertising` | Shell | [Shell Advertising](../Assets/Game/Shell/Persistent/Runtime/Advertising/README.md) |
| An interstitial after a won level | `ILevelWinInterstitial` | `Gameplay/Flow/Level` | Template | level-base Gameplay README, Results |

## Levels and gameplay
Modes, campaigns, level loading, win and loss, results, level tools.

| Need | Use | Where | Layer | How |
| --- | --- | --- | --- | --- |
| Level data contracts and a flow per gameplay route | LevelFlow | `Modules/LevelFlow` | Core | [LevelFlow](../Assets/UnityArchitect/Modules/LevelFlow/README.md) |
| Load a level prefab, run a mode's rules, save progress per mode | `GameplayLevelFlow`, `LevelMode`, `LevelModeDefinition`, `LevelCampaign` | `Gameplay/Flow/Level` | Template | level-base Gameplay README, Flow and Add a mode |
| Many levels by address, packs, loop order | `LevelCatalog`, level tools | `Gameplay/Flow/Level`, `Gameplay/Editor` | Template | level-base Gameplay README, Add levels |
| Win and lose popup, retry, skip, next, home | `LevelResultPopup*`, `LevelOutcome` | `Gameplay/Flow/Result` | Template | level-base Gameplay README, Results |
| Pause popup: resume, home, retry | `PausePopup*` | `Gameplay/Flow/Pause` | Template | level-base Gameplay README, Layout |
| The next level number on the Menu's Play button | `ILevelContinuation`, `NextLevelLabelView` | `Gameplay/Flow/Level` | Template | level-base Gameplay README, Next level on the Menu |
| Edit, find, play and export levels in the Editor | Levels window, Play This Level | `Gameplay/Editor` | Template | level-base Gameplay README, Level tools |
| A sample mode to copy: HUD, win and lose popups, rewarded claim | Mission | `Gameplay/Examples/Mission` | Template | level-base Mission README |

## Tutorial and guidance

| Need | Use | Where | Layer | How |
| --- | --- | --- | --- | --- |
| Tutorials as data: start signal, steps, allowed taps, done list | Tutorial Systems and Unity overlay | `Modules/Tutorial` | Core | [Tutorial](../Assets/UnityArchitect/Modules/Tutorial/README.md) |
| Highlight, bubble and hand, finished tutorials saved | `TutorialService`, `TutorialOverlay`, `TutorialTarget` | `Shell/Persistent/Runtime/Tutorial` | Shell | [Shell Tutorial](../Assets/Game/Shell/Persistent/Runtime/Tutorial/README.md) |
| Start a tutorial when a level's opening ends | `LevelTutorialSignals` | `Gameplay/Flow/Level` | Template | level-base Gameplay README, Flow |

## Save, progress and accounts
Local save, player progress, cloud, identity.

| Need | Use | Where | Layer | How |
| --- | --- | --- | --- | --- |
| Save files with schema versions and migration | `IVersionedSaveService` | `Modules/Save` | Core | [Save](../Assets/UnityArchitect/Modules/Save/README.md) |
| Typed player progress, journal and cloud sync | PlayerProgress session and cloud adapters | `Modules/PlayerProgress` | Core | [PlayerProgress](../Assets/UnityArchitect/Modules/PlayerProgress/README.md) |
| The game's progress policy and editor window | PlayerProgress installer, Player Progress Manager | `Shell/Persistent/Runtime/PlayerProgress`, `Shell/Editor/PlayerProgress` | Shell | [Shell PlayerProgress](../Assets/Game/Shell/Persistent/Runtime/PlayerProgress/README.md) |
| Who the player is: guest, Unity Authentication, Player Accounts | Authentication | `Modules/Authentication` | Core | [Authentication](../Assets/UnityArchitect/Modules/Authentication/README.md) |
| Login providers, cloud save and progress lookup for the game | `GamePlayerAccountService`, Player Cloud configs | `Shell/Persistent/Runtime/Identity` | Shell | [Identity](../Assets/Game/Shell/Persistent/Runtime/Identity/README.md) |

## Settings and privacy
Settings popup, consent, privacy and terms.

| Need | Use | Where | Layer | How |
| --- | --- | --- | --- | --- |
| Volumes, vibration, quality and language, saved | `GameSettings`, settings synchronizers | `Shell/Persistent/Runtime/Settings` | Shell | [Shell Settings](../Assets/Game/Shell/Persistent/Runtime/Settings/README.md) |
| A Settings popup: sound, notifications, privacy, account | `Settings*`, `SoundSettings*`, `PrivacySettings*`, `AccountSettings*` | `Shell/Menu/Settings` | Shell | [Privacy in Settings](../Assets/Game/Shell/README.md#privacy-in-settings) |
| Consent per purpose that gates analytics and ads | Privacy Consent, app-owned provider | `Modules/Privacy` | Core | [Privacy](../Assets/UnityArchitect/Modules/Privacy/README.md) |
| Runtime permissions | Shell setup | `Shell` | Shell | [Permissions](../Assets/Game/Shell/README.md#runtime-permissions) |

## Sound and haptics

| Need | Use | Where | Layer | How |
| --- | --- | --- | --- | --- |
| Music and sounds through one service | Audio contracts and Unity adapter | `Modules/Audio` | Core | [Audio](../Assets/UnityArchitect/Modules/Audio/README.md) |
| Vibration by meaning, rate limited | Haptics | `Modules/Haptics` | Core | [Haptics](../Assets/UnityArchitect/Modules/Haptics/README.md) |
| UI sounds and haptics on taps | `GameUiSensoryFeedbackService`, `UiSensoryFeedbackProfile` | `Shell/Persistent/Runtime/Presentation` | Shell | [UI Sensory Feedback](../Assets/Game/Shell/Persistent/Runtime/Presentation/README.md) |

## Analytics and tracking

| Need | Use | Where | Layer | How |
| --- | --- | --- | --- | --- |
| Send events to providers with validation, queue and consent | Analytics pipeline | `Modules/Analytics` | Core | [Analytics](../Assets/UnityArchitect/Modules/Analytics/README.md) |
| Firebase Analytics | Firebase runtime and analytics adapter | `Providers/Firebase`, `Modules/Analytics/Providers/Firebase` | Core | [Firebase](../Assets/UnityArchitect/Providers/Firebase/README.md) |
| Attribution with Adjust | Adjust provider | `Providers/Adjust` | Core | [Adjust](../Assets/UnityArchitect/Providers/Adjust/Runtime/README.md) |
| Studio events for ads, purchases, loading, rewards and user properties | `TrackingConfig`, tracking observers | `Shell/Persistent/Runtime/Tracking` | Shell | [Tracking](../Assets/Game/Shell/Persistent/Runtime/Tracking/README.md) |
| Level start, win and loss events | `LevelAnalytics`, `ILevelAnalyticsContributor` | `Gameplay/Flow/Runtime` | Template | level-base Gameplay README, Ads, analytics and remote config |

## Remote config and notifications

| Need | Use | Where | Layer | How |
| --- | --- | --- | --- | --- |
| Values changed from a server, with local defaults | Remote Config snapshot | `Modules/RemoteConfig` | Core | [RemoteConfig](../Assets/UnityArchitect/Modules/RemoteConfig/README.md) |
| Refresh remote values when the app comes back | `RemoteConfigResumeRefresher` | `Shell/Persistent/Runtime/RemoteConfig` | Shell | [Shell Remote Config](../Assets/Game/Shell/Persistent/Runtime/RemoteConfig/README.md) |
| Local notifications on Android and iOS | Local notifications | `Modules/LocalNotifications` | Core | [LocalNotifications](../Assets/UnityArchitect/Modules/LocalNotifications/README.md) |

## Assets, loading and pooling
Addressables, resources, object pools, feature sets.

| Need | Use | Where | Layer | How |
| --- | --- | --- | --- | --- |
| Load and release assets through Addressables | Resource contracts and adapter | `Modules/Resource` | Core | [Resource](../Assets/UnityArchitect/Modules/Resource/README.md) |
| Reuse objects instead of creating them | `IObjectPool<T>`, GameObject pools | `Modules/Pooling` | Core | [Pooling](../Assets/UnityArchitect/Modules/Pooling/README.md) |
| Keep Addressables groups in step with feature sets | Addressables manifest and sync | `Shell/Editor/Addressables` | Shell | [Addressables Sync](../Assets/Game/Shell/Editor/Addressables/README.md) |
| Cut import cost and build size per platform | Optimizer profiles | `Modules/Optimization` | Core | [Optimization](../Assets/UnityArchitect/Modules/Optimization/README.md) |

## Infrastructure
Events, logging, diagnostics, time and scheduling, threading, input, quality, network, editor tools.

| Need | Use | Where | Layer | How |
| --- | --- | --- | --- | --- |
| Event channels and shared values as assets | Event channels, runtime variables | `Modules/Events` | Core | [Events](../Assets/UnityArchitect/Modules/Events/README.md) |
| Logging with levels | `ILogService` | `Modules/Logging` | Core | [Logging](../Assets/UnityArchitect/Modules/Logging/README.md) |
| A debug page host, and a QA popup that changes the game | Diagnostics host; GameDebug popup | `Modules/Diagnostics`, `Shell/Persistent/Debug` | Core, Shell | [GameDebug](../Assets/Game/Shell/Persistent/Debug/Runtime/GameDebug/README.md) |
| Wall clock, monotonic and game time | Time clocks | `Modules/Time` | Core | [Time](../Assets/UnityArchitect/Modules/Time/README.md) |
| Delayed and repeating callbacks on Unity time | Scheduler | `Modules/Scheduling` | Core | [Scheduling](../Assets/UnityArchitect/Modules/Scheduling/README.md) |
| Run short work on the main thread from a worker | `IMainThreadDispatcher` | `Modules/Threading` | Core | [Threading](../Assets/UnityArchitect/Modules/Threading/README.md) |
| Input maps and actions without Unity types in game code | `IInputService` | `Modules/Input` | Core | [Input](../Assets/UnityArchitect/Modules/Input/README.md) |
| Quality presets by id | Quality service | `Modules/Quality` | Core | [Quality](../Assets/UnityArchitect/Modules/Quality/README.md) |
| Network status and backend reachability; block a feature offline | `INetworkStatus`, `IConnectivityMonitor`; `ConnectivityGate` | `Modules/Network`, `Shell/Persistent/Runtime/Network` | Core, Shell | [Network](../Assets/UnityArchitect/Modules/Network/README.md) |
| Inspector pickers, hierarchy marks, asset finder | Inspector attributes and tools | `Modules/Inspector` | Core | [Inspector](../Assets/UnityArchitect/Modules/Inspector/README.md) |
| Install only the packages the used modules need | Package Setup window | `Foundation/Core/Editor/PackageManagement` | Core | [Package Setup](../Assets/UnityArchitect/Foundation/Core/Editor/PackageManagement/README.md) |
| Run Edit Mode tests from a tool in the open Editor | Automation bridge | `Foundation/Platforms/Unity/Automation` | Core | [Automation](../Tools/UnityArchitect.Automation/README.md) |
| See modules, startup and validation in one window | Architecture dashboard | `Shell/Editor/Architecture` | Shell | [Architecture Dashboard](../Assets/Game/Shell/Editor/Architecture/README.md) |

## Proposing a new capability

A game that builds something new answers first: would another game need it? If yes, propose it for the core or
the template: what it does, which game values stay in configs, which layer owns it. Promote it only with approval.
If no, keep it in the game. [Reusable Parts](ReusableParts.md) keeps the rules for shared UI, Shop and reward parts.
