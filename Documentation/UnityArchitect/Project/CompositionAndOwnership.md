---
document_id: "UA-PROJECT-COMPOSITION"
title: "Composition and Ownership"
document_type: "architecture"
status: "generated"
verification_level: "repository-evidence"
implementation_state: "mixed"
last_verified_at: "2026-10-11T15:45:17.6959450Z"
project_fingerprint: "17ac3d329d3e999454f75dbbb83d89eb94ea2d6bcad97fa5fe5840c48bea06ba"
source_scope:
  - "Library/UnityArchitect/Architecture/manifest.json"
  - "AGENTS.md"
---
# Composition and Ownership

Composition order is declared through modules/installers and service dependencies, not GameObject hierarchy or Inspector component order. Foundation owns lifecycle mechanics; reusable modules own capabilities/provider boundaries; Game owns final composition and product policy.

## Manifest composition records

| Module type | Assembly | Layer | Declared dependencies | Status |
|---|---|---|---|---|
| `UnityArchitect.Systems.Advertising.AdvertisingModule` | `UnityArchitect.Systems.Advertising` | Engine Independent | — | Requires runtime composition |
| `UnityArchitect.Systems.Analytics.AnalyticsModule` | `UnityArchitect.Systems.Analytics` | Engine Independent | — | Captured |
| `UnityArchitect.Systems.Audio.AudioModule` | `UnityArchitect.Systems.Audio` | Engine Independent | — | Captured |
| `UnityArchitect.Systems.Haptics.HapticsModule` | `UnityArchitect.Systems.Haptics` | Engine Independent | — | Captured |
| `UnityArchitect.Systems.IAP.IAPModule` | `UnityArchitect.Systems.IAP` | Engine Independent | — | Captured |
| `UnityArchitect.Systems.Input.InputModule` | `UnityArchitect.Systems.Input` | Engine Independent | — | Captured |
| `UnityArchitect.Systems.LocalNotifications.LocalNotificationModule` | `UnityArchitect.Systems.LocalNotifications` | Engine Independent | — | Requires runtime composition |
| `UnityArchitect.Systems.Localization.LocalizationModule` | `UnityArchitect.Systems.Localization` | Engine Independent | — | Requires runtime composition |
| `UnityArchitect.Systems.Network.NetworkModule` | `UnityArchitect.Systems.Network` | Engine Independent | — | Captured |
| `UnityArchitect.Systems.Pooling.PoolingModule` | `UnityArchitect.Systems.Pooling` | Engine Independent | — | Captured |
| `UnityArchitect.Systems.Privacy.PrivacyModule` | `UnityArchitect.Systems.Privacy` | Engine Independent | — | Captured |
| `UnityArchitect.Systems.Quality.QualityModule` | `UnityArchitect.Systems.Quality` | Engine Independent | — | Captured |
| `UnityArchitect.Systems.RemoteConfig.RemoteConfigModule` | `UnityArchitect.Systems.RemoteConfig` | Engine Independent | UnityArchitect.Systems.Save.SaveModule | Captured |
| `UnityArchitect.Systems.Resource.ResourceModule` | `UnityArchitect.Systems.Resource` | Engine Independent | — | Captured |
| `UnityArchitect.Systems.Save.SaveModule` | `UnityArchitect.Systems.Save` | Engine Independent | — | Captured |
| `UnityArchitect.Systems.Scene.SceneModule` | `UnityArchitect.Systems.Scene` | Engine Independent | — | Requires runtime composition |
| `UnityArchitect.Systems.Time.TimeModule` | `UnityArchitect.Systems.Time` | Engine Independent | — | Captured |
| `UnityArchitect.Systems.UINavigation.UINavigationModule` | `UnityArchitect.Systems.UINavigation` | Engine Independent | — | Requires runtime composition |
| `UnityArchitect.GameFlow.GameFlowModule` | `UnityArchitect.GameFlow` | Game Flow | — | Captured |
| `UnityArchitect.Core.Tests.CoreApplicationContractTests+EmptyModule` | `UnityArchitect.Core.Tests` | Project | — | Captured |
| `UnityArchitect.Core.Tests.CoreApplicationContractTests+FailingModule` | `UnityArchitect.Core.Tests` | Project | — | Requires runtime composition |
| `UnityArchitect.Core.Tests.CoreApplicationContractTests+OtherEmptyModule` | `UnityArchitect.Core.Tests` | Project | — | Captured |
| `UnityArchitect.Core.Tests.CoreModuleContractTests+DuplicateDependencyModule` | `UnityArchitect.Core.Tests` | Project | UnityArchitect.Core.Tests.CoreModuleContractTests+RootModule, UnityArchitect.Core.Tests.CoreModuleContractTests+RootModule | Captured |
| `UnityArchitect.Core.Tests.CoreModuleContractTests+FirstIndependentModule` | `UnityArchitect.Core.Tests` | Project | — | Captured |
| `UnityArchitect.Core.Tests.CoreModuleContractTests+NullDependenciesModule` | `UnityArchitect.Core.Tests` | Project | — | Unavailable |
| `UnityArchitect.Core.Tests.CoreModuleContractTests+NullDependencyEntryModule` | `UnityArchitect.Core.Tests` | Project | &lt;null&gt; | Captured |
| `UnityArchitect.Core.Tests.CoreModuleContractTests+RootModule` | `UnityArchitect.Core.Tests` | Project | — | Captured |
| `UnityArchitect.Core.Tests.CoreModuleContractTests+SecondIndependentModule` | `UnityArchitect.Core.Tests` | Project | — | Captured |
| `UnityArchitect.Core.Tests.CoreModuleContractTests+SelfDependentModule` | `UnityArchitect.Core.Tests` | Project | UnityArchitect.Core.Tests.CoreModuleContractTests+SelfDependentModule | Captured |
| `UnityArchitect.Core.Tests.CoreModuleContractTests+ThrowingDependenciesModule` | `UnityArchitect.Core.Tests` | Project | — | Requires runtime composition |
| `UnityArchitect.Core.Tests.ModuleCollectionTests+CatalogRootModule` | `UnityArchitect.Core.Tests` | Project | — | Captured |
| `UnityArchitect.Core.Tests.ModuleCollectionTests+CircularModuleA` | `UnityArchitect.Core.Tests` | Project | UnityArchitect.Core.Tests.ModuleCollectionTests+CircularModuleB | Captured |
| `UnityArchitect.Core.Tests.ModuleCollectionTests+CircularModuleB` | `UnityArchitect.Core.Tests` | Project | UnityArchitect.Core.Tests.ModuleCollectionTests+CircularModuleA | Captured |
| `UnityArchitect.Core.Tests.ModuleCollectionTests+DependentModule` | `UnityArchitect.Core.Tests` | Project | — | Requires runtime composition |
| `UnityArchitect.Core.Tests.ModuleCollectionTests+MissingDependencyModule` | `UnityArchitect.Core.Tests` | Project | UnityArchitect.Core.Tests.ModuleCollectionTests+UnregisteredModule | Captured |
| `UnityArchitect.Core.Tests.ModuleCollectionTests+MutableDependenciesModule` | `UnityArchitect.Core.Tests` | Project | UnityArchitect.Core.Tests.ModuleCollectionTests+CatalogRootModule | Captured |
| `UnityArchitect.Core.Tests.ModuleCollectionTests+RootModule` | `UnityArchitect.Core.Tests` | Project | — | Requires runtime composition |
| `UnityArchitect.Core.Tests.ModuleCollectionTests+UnregisteredModule` | `UnityArchitect.Core.Tests` | Project | — | Captured |
| `Game.ApplicationRouting.ApplicationRoutingModule` | `UnityArchitect.Game` | Project | — | Requires runtime composition |
| `Game.Bootstrap.DebugFeatureInstaller+DebugLifetimeModule` | `UnityArchitect.Game` | Project | — | Requires runtime composition |
| `Game.Flow.OptionalServicesStartupModule` | `UnityArchitect.Game` | Project | Game.ApplicationRouting.ApplicationRoutingModule, UnityArchitect.Platforms.Unity.Logging.UnityLoggingModule | Captured |
| `Game.Gameplay.GameplaySceneServiceInstaller` | `UnityArchitect.Game` | Project | — | Requires scene instance |
| `Game.Loading.LoadingFlowModule` | `UnityArchitect.Game` | Project | — | Requires runtime composition |
| `Game.Persistent.AdvertisingServiceInstaller` | `UnityArchitect.Game` | Project | — | Requires scene instance |
| `Game.Persistent.AnalyticsServiceInstaller` | `UnityArchitect.Game` | Project | — | Requires scene instance |
| `Game.Persistent.ApplicationUi.ApplicationUiServiceInstaller` | `UnityArchitect.Game` | Project | — | Requires scene instance |
| `Game.Persistent.AudioServiceInstaller` | `UnityArchitect.Game` | Project | — | Requires scene instance |
| `Game.Persistent.GameObjectPoolServiceInstaller` | `UnityArchitect.Game` | Project | — | Requires scene instance |
| `Game.Persistent.IAP.IAPServiceInstaller` | `UnityArchitect.Game` | Project | — | Requires scene instance |
| `Game.Persistent.LocalGuestProfileInstaller` | `UnityArchitect.Game` | Project | — | Requires scene instance |
| `Game.Persistent.LocalizationServiceInstaller` | `UnityArchitect.Game` | Project | — | Requires scene instance |
| `Game.Persistent.NetworkServiceInstaller` | `UnityArchitect.Game` | Project | — | Requires scene instance |
| `Game.Persistent.PlayerAccountInstaller` | `UnityArchitect.Game` | Project | — | Requires scene instance |
| `Game.Persistent.PlayerProgressInstaller` | `UnityArchitect.Game` | Project | — | Requires scene instance |
| `Game.Persistent.PrivacyServiceInstaller` | `UnityArchitect.Game` | Project | — | Requires scene instance |
| `Game.Persistent.QualityServiceInstaller` | `UnityArchitect.Game` | Project | — | Requires scene instance |
| `Game.Persistent.RemoteConfigServiceInstaller` | `UnityArchitect.Game` | Project | — | Requires scene instance |
| `Game.Persistent.SaveServiceInstaller` | `UnityArchitect.Game` | Project | — | Requires scene instance |
| `Game.Persistent.SchedulerServiceInstaller` | `UnityArchitect.Game` | Project | — | Requires scene instance |
| `Game.Persistent.SettingsServiceInstaller` | `UnityArchitect.Game` | Project | — | Requires scene instance |
| `Game.Persistent.UiSensoryFeedbackServiceInstaller` | `UnityArchitect.Game` | Project | — | Requires scene instance |
| `Game.Splash.SplashFlowModule` | `UnityArchitect.Game` | Project | — | Captured |
| `Game.Persistent.HapticsServiceInstaller` | `UnityArchitect.Game.Mobile` | Project | — | Requires scene instance |
| `Game.Persistent.LocalNotificationsServiceInstaller` | `UnityArchitect.Game.Mobile` | Project | — | Requires scene instance |
| `UnityArchitect.Platforms.Unity.Advertising.UnityAdvertisingModule` | `UnityArchitect.Platforms.Unity.Advertising` | Unity Adapter | — | Requires runtime composition |
| `UnityArchitect.Platforms.Unity.Analytics.UnityAnalyticsModule` | `UnityArchitect.Platforms.Unity.Analytics` | Unity Adapter | — | Requires runtime composition |
| `UnityArchitect.Platforms.Unity.Haptics.UnityHapticsModule` | `UnityArchitect.Platforms.Unity.Haptics` | Unity Adapter | — | Requires runtime composition |
| `UnityArchitect.Platforms.Unity.IAP.UnityIAPModule` | `UnityArchitect.Platforms.Unity.IAP` | Unity Adapter | — | Requires runtime composition |
| `UnityArchitect.Platforms.Unity.Input.UnityInputModule` | `UnityArchitect.Platforms.Unity.Input` | Unity Adapter | — | Requires runtime composition |
| `UnityArchitect.Platforms.Unity.Lifecycle.UnityLifecycleModule` | `UnityArchitect.Platforms.Unity.Lifecycle` | Unity Adapter | — | Requires runtime composition |
| `UnityArchitect.Platforms.Unity.LocalNotifications.UnityLocalNotificationsModule` | `UnityArchitect.Platforms.Unity.LocalNotifications` | Unity Adapter | — | Requires runtime composition |
| `UnityArchitect.Platforms.Unity.Localization.UnityLocalizationModule` | `UnityArchitect.Platforms.Unity.Localization` | Unity Adapter | — | Requires runtime composition |
| `UnityArchitect.Platforms.Unity.Logging.UnityLoggingModule` | `UnityArchitect.Platforms.Unity.Logging` | Unity Adapter | — | Captured |
| `UnityArchitect.Platforms.Unity.Network.UnityConnectivityModule` | `UnityArchitect.Platforms.Unity.Network` | Unity Adapter | — | Requires runtime composition |
| `UnityArchitect.Platforms.Unity.Network.UnityNetworkModule` | `UnityArchitect.Platforms.Unity.Network` | Unity Adapter | UnityArchitect.Platforms.Unity.Lifecycle.UnityLifecycleModule, UnityArchitect.Systems.Network.NetworkModule | Captured |
| `UnityArchitect.Platforms.Unity.Pooling.UnityGameObjectPoolModule` | `UnityArchitect.Platforms.Unity.Pooling` | Unity Adapter | — | Requires runtime composition |
| `UnityArchitect.Platforms.Unity.Privacy.UnityPrivacyModule` | `UnityArchitect.Platforms.Unity.Privacy` | Unity Adapter | — | Requires runtime composition |
| `UnityArchitect.Platforms.Unity.Quality.UnityQualityModule` | `UnityArchitect.Platforms.Unity.Quality` | Unity Adapter | — | Requires runtime composition |
| `UnityArchitect.Platforms.Unity.RemoteConfig.UnityRemoteConfigModule` | `UnityArchitect.Platforms.Unity.RemoteConfig` | Unity Adapter | — | Requires runtime composition |
| `UnityArchitect.Platforms.Unity.Resource.UnityResourceModule` | `UnityArchitect.Platforms.Unity.Resource` | Unity Adapter | UnityArchitect.Platforms.Unity.Threading.UnityMainThreadModule, UnityArchitect.Systems.Resource.ResourceModule | Captured |
| `UnityArchitect.Platforms.Unity.Save.UnitySaveModule` | `UnityArchitect.Platforms.Unity.Save` | Unity Adapter | — | Requires runtime composition |
| `UnityArchitect.Platforms.Unity.Scene.UnitySceneModule` | `UnityArchitect.Platforms.Unity.Scene` | Unity Adapter | UnityArchitect.Systems.Scene.SceneModule | Captured |
| `UnityArchitect.Platforms.Unity.Scene.Tests.UnitySceneServiceScopeTests+TestInstaller` | `UnityArchitect.Platforms.Unity.Scene.Tests` | Unity Adapter | — | Requires scene instance |
| `UnityArchitect.Platforms.Unity.Timing.UnitySchedulerModule` | `UnityArchitect.Platforms.Unity.Scheduling` | Unity Adapter | UnityArchitect.Platforms.Unity.Lifecycle.UnityLifecycleModule, UnityArchitect.Platforms.Unity.Logging.UnityLoggingModule, UnityArchitect.Platforms.Unity.Timing.UnityTimeModule | Captured |
| `UnityArchitect.Platforms.Unity.Threading.UnityMainThreadModule` | `UnityArchitect.Platforms.Unity.Threading` | Unity Adapter | UnityArchitect.Platforms.Unity.Logging.UnityLoggingModule | Captured |
| `UnityArchitect.Platforms.Unity.Timing.UnityTimeModule` | `UnityArchitect.Platforms.Unity.Time` | Unity Adapter | UnityArchitect.Platforms.Unity.Lifecycle.UnityLifecycleModule, UnityArchitect.Systems.Time.TimeModule | Captured |
| `UnityArchitect.Platforms.Unity.Transition.UnityTransitionModule` | `UnityArchitect.Platforms.Unity.Transition` | Unity Adapter | — | Requires runtime composition |
| `UnityArchitect.Platforms.Unity.UINavigation.UnityUINavigationInstaller` | `UnityArchitect.Platforms.Unity.UINavigation` | Unity Adapter | — | Requires scene instance |


## Runtime ownership

- Bootstrap constructs and starts the application through GameFlow.
- Persistent services survive scene navigation and shut down through application ownership.
- Route-local scenes own local services and release them with route leases.
- Application UI remains outside route lifetime; screen and popup ownership remains inside UI Navigation scopes.
- Feature contributors prepare and release route content without owning the global navigation transaction.
