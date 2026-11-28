---
document_id: "UA-FLOW-ROUTING"
title: "Application Routing and Scenes"
document_type: "flow"
status: "generated"
verification_level: "repository-evidence"
implementation_state: "mixed"
last_verified_at: "2026-11-28T20:16:01.6641190Z"
project_fingerprint: "e81cb0772f3a63090b46275f18b715853d72b90687853fef73940ebfdf50b0a2"
source_scope:
  - "Library/UnityArchitect/Architecture/manifest.json"
  - "Assets/UnityArchitect/Modules/Scene/README.md"
  - "Assets/UnityArchitect/Modules/Transition/README.md"
  - "Assets/UnityArchitect/Modules/UINavigation/README.md"
---
# Application Routing and Scenes

Application Routing owns startup entry and later route handoffs. A configured navigation-loading scene may own the visual gap; when omitted, the shared transition keeps a valid visual owner until the target commits. Routes select scene assets/configuration rather than hard-coded scene strings in consumers.

## Scene catalog

| ID | Address | Persistent | Detected scope | Scene asset | Installers |
|---|---|---|---|---|---|
| `menu` | `Scenes/Menu` | No | `UnityArchitect.Platforms.Unity.Scene.UnityLocalSceneServiceScope` | `Assets/Game/Scenes/Application/Menu.unity` | UnityArchitect.Platforms.Unity.UINavigation.UnityUINavigationInstaller |
| `splash` | `Scenes/Splash` | No | `None` | `Assets/Game/Scenes/Application/Splash.unity` | — |
| `loading` | `Scenes/Loading` | No | `None` | `Assets/Game/Scenes/Application/Loading.unity` | — |
| `navigation-loading` | `Scenes/NavigationLoading` | No | `None` | `Assets/Game/Scenes/Application/NavigationLoading.unity` | — |
| `persistent` | `Scenes/Persistent` | Yes | `UnityArchitect.Platforms.Unity.Scene.UnitySharedSceneServiceScope` | `Assets/Game/Scenes/Application/Persistent.unity` | Game.Persistent.AdvertisingServiceInstaller, Game.Persistent.AnalyticsServiceInstaller, Game.Persistent.AudioServiceInstaller, Game.Persistent.GameObjectPoolServiceInstaller, Game.Persistent.HapticsServiceInstaller, Game.Persistent.IAP.IAPServiceInstaller, Game.Persistent.LocalGuestProfileInstaller, Game.Persistent.LocalNotificationsServiceInstaller, Game.Persistent.LocalizationServiceInstaller, Game.Persistent.NetworkServiceInstaller, Game.Persistent.PlayerAccountInstaller, Game.Persistent.PlayerProgressInstaller, Game.Persistent.PrivacyServiceInstaller, Game.Persistent.QualityServiceInstaller, Game.Persistent.RemoteConfigServiceInstaller, Game.Persistent.SaveServiceInstaller, Game.Persistent.SchedulerServiceInstaller, Game.Persistent.SettingsServiceInstaller, Game.Persistent.UiSensoryFeedbackServiceInstaller |
| `gameplay` | `Scenes/Gameplay` | No | `UnityArchitect.Platforms.Unity.Scene.UnityLocalSceneServiceScope` | `Assets/Game/Features/Gameplay/Scenes/Gameplay.unity` | Game.Gameplay.GameplaySceneServiceInstaller, UnityArchitect.Platforms.Unity.UINavigation.UnityUINavigationInstaller |

## Routing implementation types

- `Game.ApplicationRouting.ApplicationRoute`
- `Game.ApplicationRouting.ApplicationRouteNavigator`
- `Game.ApplicationRouting.ApplicationRouteTransition`
- `Game.ApplicationRouting.ApplicationRoutingConfig`
- `Game.ApplicationRouting.ApplicationRoutingModule`
- `Game.ApplicationRouting.IApplicationRouteContributor`
- `Game.ApplicationRouting.IApplicationRouteLease`
- `Game.ApplicationRouting.IApplicationRouteNavigator`
- `Game.ApplicationRouting.IApplicationRouteRestart`
- `Game.ApplicationRouting.IApplicationRouteStartup`
- `Game.Bootstrap.ApplicationRoutingFeatureInstaller`
- `Game.Editor.ApplicationRoutingConfigInspector`
- `Game.Tests.ApplicationRouting.ApplicationRouteNavigatorTests`
- `Game.Tests.ApplicationRouting.ApplicationRoutingConfigTests`

## Ownership sequence

1. Keep the source visual owner active.
2. Cover with navigation loading or the shared transition.
3. Load and prepare the target route and ordered feature contributors.
4. Commit target ownership and active scene.
5. Release the exited route according to its retention policy.
6. Reveal the target and release temporary loading ownership.

Failure before commit restores the source and releases partial target ownership. Exact cancellation and rollback claims remain bounded by the ledger evidence.
