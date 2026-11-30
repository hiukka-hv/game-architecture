---
document_id: "UA-PROJECT-COMPOSITION"
title: "Composition and Ownership"
document_type: "architecture"
status: "generated"
verification_level: "repository-evidence"
implementation_state: "mixed"
last_verified_at: "2026-11-30T15:15:38.1305310Z"
project_fingerprint: "a120ebdb10a23896f92b7d237fb67b19f8376f5b92f63f74a0709421502349f2"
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
| `Game.ApplicationRouting.ApplicationRoutingModule` | `UnityArchitect.Game` | Project | — | Requires runtime composition |
| `Game.Bootstrap.DebugFeatureInstaller+DebugLifetimeModule` | `UnityArchitect.Game` | Project | — | Requires runtime composition |
| `Game.Flow.OptionalServicesStartupModule` | `UnityArchitect.Game` | Project | Game.ApplicationRouting.ApplicationRoutingModule, UnityArchitect.Platforms.Unity.Logging.UnityLoggingModule | Captured |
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
| `Game.Gameplay.GameplaySceneServiceInstaller` | `UnityArchitect.Game.Gameplay` | Project | — | Requires scene instance |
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
