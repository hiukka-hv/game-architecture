---
document_id: "UA-PROJECT-DEPENDENCIES"
title: "Architecture and Dependencies"
document_type: "architecture"
status: "generated"
verification_level: "repository-evidence"
implementation_state: "mixed"
last_verified_at: "2026-08-29T13:46:17.2568461Z"
project_fingerprint: "a652b6aaf7db5ff7c0aeee46d5eba499517a2c4436674245812cc13bdd58f2e9"
source_scope:
  - "Library/UnityArchitect/Architecture/manifest.json"
  - ".agents/unity-architecture.json"
  - "AGENTS.md"
---
# Architecture and Dependencies

Profile order is the canonical permitted layer order. The fresh manifest proves current assembly references are internally resolvable and pass the repository dependency-order validator.

## Assemblies

| Assembly | Scope | Sources | Internal references |
|---|---|---:|---|
| `UnityArchitect.Core` | Runtime | 22 | — |
| `UnityArchitect.Core.AgentInstructions.Editor` | Editor | 1 | — |
| `UnityArchitect.Core.Tests` | Editor | 7 | UnityArchitect.Core |
| `UnityArchitect.Game` | Runtime | 167 | UnityArchitect.Core, UnityArchitect.GameFlow, UnityArchitect.Platforms.Unity.Advertising, UnityArchitect.Platforms.Unity.Analytics, UnityArchitect.Platforms.Unity.Audio, UnityArchitect.Platforms.Unity.Bootstrap, UnityArchitect.Platforms.Unity.Diagnostics, UnityArchitect.Platforms.Unity.Events, UnityArchitect.Platforms.Unity.Input, UnityArchitect.Platforms.Unity.Lifecycle, UnityArchitect.Platforms.Unity.Localization, UnityArchitect.Platforms.Unity.Logging, UnityArchitect.Platforms.Unity.MVP, UnityArchitect.Platforms.Unity.Network, UnityArchitect.Platforms.Unity.Pooling, UnityArchitect.Platforms.Unity.Presentation, UnityArchitect.Platforms.Unity.Privacy, UnityArchitect.Platforms.Unity.Quality, UnityArchitect.Platforms.Unity.RemoteConfig, UnityArchitect.Platforms.Unity.Resource, UnityArchitect.Platforms.Unity.Save, UnityArchitect.Platforms.Unity.Scene, UnityArchitect.Platforms.Unity.Scheduling, UnityArchitect.Platforms.Unity.Threading, UnityArchitect.Platforms.Unity.Time, UnityArchitect.Platforms.Unity.Transition, UnityArchitect.Platforms.Unity.UINavigation, UnityArchitect.Systems.Advertising, UnityArchitect.Systems.Analytics, UnityArchitect.Systems.Audio, UnityArchitect.Systems.Haptics, UnityArchitect.Systems.Input, UnityArchitect.Systems.LocalNotifications, UnityArchitect.Systems.Localization, UnityArchitect.Systems.Logging, UnityArchitect.Systems.Network, UnityArchitect.Systems.Pooling, UnityArchitect.Systems.Presentation, UnityArchitect.Systems.Privacy, UnityArchitect.Systems.Quality, UnityArchitect.Systems.RemoteConfig, UnityArchitect.Systems.Resource, UnityArchitect.Systems.Save, UnityArchitect.Systems.Scene, UnityArchitect.Systems.Scheduling, UnityArchitect.Systems.Threading, UnityArchitect.Systems.Time, UnityArchitect.Systems.UINavigation |
| `UnityArchitect.Game.Editor` | Editor | 11 | UnityArchitect.Core, UnityArchitect.Game, UnityArchitect.GameFlow, UnityArchitect.Platforms.Unity.Audio.Editor, UnityArchitect.Platforms.Unity.Bootstrap, UnityArchitect.Platforms.Unity.Localization, UnityArchitect.Platforms.Unity.MVP, UnityArchitect.Platforms.Unity.Presentation, UnityArchitect.Platforms.Unity.Presentation.MVP, UnityArchitect.Platforms.Unity.Quality, UnityArchitect.Platforms.Unity.Save.Editor, UnityArchitect.Platforms.Unity.Scene, UnityArchitect.Platforms.Unity.Scene.Editor, UnityArchitect.Platforms.Unity.Transition, UnityArchitect.Platforms.Unity.UGUI.Presentation, UnityArchitect.Platforms.Unity.UGUI.Presentation.Localization, UnityArchitect.Systems.Localization |
| `UnityArchitect.Game.Mobile` | Runtime | 3 | UnityArchitect.Core, UnityArchitect.Game, UnityArchitect.Platforms.Unity.Haptics, UnityArchitect.Platforms.Unity.LocalNotifications, UnityArchitect.Platforms.Unity.Scene, UnityArchitect.Systems.Haptics |
| `UnityArchitect.Game.Tests` | Editor | 44 | UnityArchitect.Core, UnityArchitect.Game, UnityArchitect.Game.Editor, UnityArchitect.GameFlow, UnityArchitect.Platforms.Unity.Bootstrap, UnityArchitect.Platforms.Unity.Events, UnityArchitect.Platforms.Unity.Input, UnityArchitect.Platforms.Unity.Lifecycle, UnityArchitect.Platforms.Unity.MVP, UnityArchitect.Platforms.Unity.Pooling, UnityArchitect.Platforms.Unity.Presentation, UnityArchitect.Platforms.Unity.Presentation.MVP, UnityArchitect.Platforms.Unity.Privacy, UnityArchitect.Platforms.Unity.Privacy.AppOwned, UnityArchitect.Platforms.Unity.RemoteConfig, UnityArchitect.Platforms.Unity.Resource, UnityArchitect.Platforms.Unity.Scene, UnityArchitect.Platforms.Unity.Transition, UnityArchitect.Platforms.Unity.UGUI.Presentation, UnityArchitect.Platforms.Unity.UGUI.Presentation.Localization, UnityArchitect.Platforms.Unity.UINavigation, UnityArchitect.Systems.Analytics, UnityArchitect.Systems.Audio, UnityArchitect.Systems.Haptics, UnityArchitect.Systems.Input, UnityArchitect.Systems.Localization, UnityArchitect.Systems.Logging, UnityArchitect.Systems.Network, UnityArchitect.Systems.Presentation, UnityArchitect.Systems.Privacy, UnityArchitect.Systems.Quality, UnityArchitect.Systems.RemoteConfig, UnityArchitect.Systems.Resource, UnityArchitect.Systems.Save, UnityArchitect.Systems.Scene, UnityArchitect.Systems.Scheduling, UnityArchitect.Systems.Threading, UnityArchitect.Systems.Time, UnityArchitect.Systems.UINavigation |
| `UnityArchitect.GameFlow` | Runtime | 15 | UnityArchitect.Core, UnityArchitect.Platforms.Unity.Bootstrap, UnityArchitect.Platforms.Unity.Scene, UnityArchitect.Systems.Scene |
| `UnityArchitect.GameFlow.Editor` | Editor | 4 | UnityArchitect.GameFlow |
| `UnityArchitect.GameFlow.Tests` | Editor | 10 | UnityArchitect.Core, UnityArchitect.GameFlow, UnityArchitect.GameFlow.Editor, UnityArchitect.Platforms.Unity.Bootstrap, UnityArchitect.Platforms.Unity.Scene, UnityArchitect.Systems.Scene |
| `UnityArchitect.IAP.Tests` | Editor | 4 | UnityArchitect.Core, UnityArchitect.Platforms.Unity.IAP, UnityArchitect.Platforms.Unity.IAP.Editor, UnityArchitect.Systems.IAP |
| `UnityArchitect.LocalNotifications.Tests` | Editor | 1 | UnityArchitect.Platforms.Unity.LocalNotifications, UnityArchitect.Systems.LocalNotifications, UnityArchitect.Systems.Save |
| `UnityArchitect.PackageManagement.Editor` | Editor | 6 | — |
| `UnityArchitect.Platforms.Unity.Advertising` | Runtime | 35 | UnityArchitect.Core, UnityArchitect.Systems.Advertising |
| `UnityArchitect.Platforms.Unity.Advertising.Editor` | Editor | 9 | UnityArchitect.PackageManagement.Editor, UnityArchitect.Platforms.Unity.Advertising, UnityArchitect.Systems.Advertising |
| `UnityArchitect.Platforms.Unity.Advertising.MAX` | Runtime | 20 | UnityArchitect.Platforms.Unity.Advertising, UnityArchitect.Platforms.Unity.AppLovinMAX, UnityArchitect.Systems.Advertising |
| `UnityArchitect.Platforms.Unity.Advertising.MAX.Editor` | Editor | 3 | UnityArchitect.Platforms.Unity.Advertising, UnityArchitect.Platforms.Unity.Advertising.Editor, UnityArchitect.Platforms.Unity.Advertising.MAX |
| `UnityArchitect.Platforms.Unity.Advertising.MAX.Tests` | Editor | 2 | UnityArchitect.Platforms.Unity.Advertising.MAX, UnityArchitect.Systems.Advertising |
| `UnityArchitect.Platforms.Unity.Analytics` | Runtime | 9 | UnityArchitect.Core, UnityArchitect.Platforms.Unity.Events, UnityArchitect.Platforms.Unity.Lifecycle, UnityArchitect.Systems.Analytics |
| `UnityArchitect.Platforms.Unity.Analytics.Editor` | Editor | 1 | UnityArchitect.Platforms.Unity.Analytics |
| `UnityArchitect.Platforms.Unity.Analytics.Firebase` | Runtime | 2 | UnityArchitect.Platforms.Unity.Analytics, UnityArchitect.Platforms.Unity.FirebaseIntegration, UnityArchitect.Systems.Analytics |
| `UnityArchitect.Platforms.Unity.Analytics.Firebase.Editor` | Editor | 4 | UnityArchitect.Platforms.Unity.Analytics.Firebase |
| `UnityArchitect.Platforms.Unity.Analytics.Firebase.Tests` | Editor | 1 | UnityArchitect.Core, UnityArchitect.Platforms.Unity.Analytics, UnityArchitect.Platforms.Unity.Analytics.Firebase, UnityArchitect.Systems.Analytics |
| `UnityArchitect.Platforms.Unity.AppLovinMAX` | Runtime | 2 | — |
| `UnityArchitect.Platforms.Unity.Audio` | Runtime | 7 | UnityArchitect.Core, UnityArchitect.Platforms.Unity.Lifecycle, UnityArchitect.Systems.Audio, UnityArchitect.Systems.Resource, UnityArchitect.Systems.Threading |
| `UnityArchitect.Platforms.Unity.Audio.Editor` | Editor | 4 | UnityArchitect.Platforms.Unity.Audio |
| `UnityArchitect.Platforms.Unity.Audio.Tests` | Editor | 1 | UnityArchitect.Platforms.Unity.Audio, UnityArchitect.Platforms.Unity.Audio.Editor |
| `UnityArchitect.Platforms.Unity.Automation.Editor` | Editor | 7 | — |
| `UnityArchitect.Platforms.Unity.Automation.Editor.Tests` | Editor | 5 | UnityArchitect.Platforms.Unity.Automation.Editor |
| `UnityArchitect.Platforms.Unity.Bootstrap` | Runtime | 7 | UnityArchitect.Core |
| `UnityArchitect.Platforms.Unity.Bootstrap.Editor` | Editor | 1 | UnityArchitect.Platforms.Unity.Bootstrap |
| `UnityArchitect.Platforms.Unity.Bootstrap.Tests` | Editor | 4 | UnityArchitect.Core, UnityArchitect.Platforms.Unity.Bootstrap, UnityArchitect.Platforms.Unity.Bootstrap.Editor |
| `UnityArchitect.Platforms.Unity.Diagnostics` | Runtime | 2 | UnityArchitect.Core, UnityArchitect.Platforms.Unity.Bootstrap |
| `UnityArchitect.Platforms.Unity.Events` | Runtime | 26 | — |
| `UnityArchitect.Platforms.Unity.Events.Editor` | Editor | 5 | UnityArchitect.Platforms.Unity.Events |
| `UnityArchitect.Platforms.Unity.Events.PlayModeTests` | Runtime | 1 | UnityArchitect.Platforms.Unity.Events |
| `UnityArchitect.Platforms.Unity.Events.Tests` | Editor | 3 | UnityArchitect.Platforms.Unity.Events, UnityArchitect.Platforms.Unity.Events.Editor |
| `UnityArchitect.Platforms.Unity.FirebaseIntegration` | Runtime | 1 | — |
| `UnityArchitect.Platforms.Unity.Haptics` | Runtime | 4 | UnityArchitect.Core, UnityArchitect.Platforms.Unity.Threading, UnityArchitect.Systems.Haptics, UnityArchitect.Systems.Threading |
| `UnityArchitect.Platforms.Unity.IAP` | Runtime | 10 | UnityArchitect.Core, UnityArchitect.Platforms.Unity.Threading, UnityArchitect.Systems.IAP, UnityArchitect.Systems.Threading |
| `UnityArchitect.Platforms.Unity.IAP.Editor` | Editor | 7 | UnityArchitect.Platforms.Unity.IAP, UnityArchitect.Systems.IAP |
| `UnityArchitect.Platforms.Unity.Input` | Runtime | 8 | UnityArchitect.Core, UnityArchitect.Systems.Input |
| `UnityArchitect.Platforms.Unity.Input.Editor` | Editor | 4 | UnityArchitect.Platforms.Unity.Input |
| `UnityArchitect.Platforms.Unity.Input.Tests` | Editor | 3 | UnityArchitect.Core, UnityArchitect.Platforms.Unity.Input, UnityArchitect.Systems.Input |
| `UnityArchitect.Platforms.Unity.Lifecycle` | Runtime | 4 | UnityArchitect.Core, UnityArchitect.Platforms.Unity.Bootstrap, UnityArchitect.Platforms.Unity.Logging, UnityArchitect.Platforms.Unity.Threading, UnityArchitect.Systems.Logging, UnityArchitect.Systems.Threading |
| `UnityArchitect.Platforms.Unity.LocalNotifications` | Runtime | 6 | UnityArchitect.Core, UnityArchitect.Platforms.Unity.Threading, UnityArchitect.Systems.LocalNotifications, UnityArchitect.Systems.Save, UnityArchitect.Systems.Threading |
| `UnityArchitect.Platforms.Unity.LocalNotifications.Editor` | Editor | 8 | UnityArchitect.Platforms.Unity.LocalNotifications |
| `UnityArchitect.Platforms.Unity.Localization` | Runtime | 3 | UnityArchitect.Core, UnityArchitect.Systems.Localization |
| `UnityArchitect.Platforms.Unity.Localization.Editor` | Editor | 11 | UnityArchitect.Platforms.Unity.Localization, UnityArchitect.Systems.Localization |
| `UnityArchitect.Platforms.Unity.Logging` | Runtime | 3 | UnityArchitect.Core, UnityArchitect.Systems.Logging |
| `UnityArchitect.Platforms.Unity.Logging.Editor` | Editor | 2 | UnityArchitect.Platforms.Unity.Logging, UnityArchitect.Systems.Logging |
| `UnityArchitect.Platforms.Unity.Logging.Tests` | Editor | 4 | UnityArchitect.Core, UnityArchitect.Platforms.Unity.Logging, UnityArchitect.Platforms.Unity.Logging.Editor, UnityArchitect.Systems.Logging |
| `UnityArchitect.Platforms.Unity.MVP` | Runtime | 7 | UnityArchitect.Core |
| `UnityArchitect.Platforms.Unity.MVP.Editor` | Editor | 1 | UnityArchitect.Platforms.Unity.MVP |
| `UnityArchitect.Platforms.Unity.MVP.Tests` | Editor | 4 | UnityArchitect.Core, UnityArchitect.Platforms.Unity.MVP, UnityArchitect.Platforms.Unity.MVP.Editor |
| `UnityArchitect.Platforms.Unity.Network` | Runtime | 9 | UnityArchitect.Core, UnityArchitect.Platforms.Unity.Lifecycle, UnityArchitect.Platforms.Unity.Threading, UnityArchitect.Systems.Network, UnityArchitect.Systems.Threading |
| `UnityArchitect.Platforms.Unity.Network.Editor` | Editor | 1 | UnityArchitect.Platforms.Unity.Network |
| `UnityArchitect.Platforms.Unity.Pooling` | Runtime | 4 | UnityArchitect.Core, UnityArchitect.Platforms.Unity.Bootstrap, UnityArchitect.Platforms.Unity.Resource, UnityArchitect.Platforms.Unity.Scene, UnityArchitect.Platforms.Unity.Threading, UnityArchitect.Systems.Threading |
| `UnityArchitect.Platforms.Unity.Presentation` | Runtime | 1 | UnityArchitect.Core, UnityArchitect.Systems.Presentation |
| `UnityArchitect.Platforms.Unity.Presentation.MVP` | Runtime | 1 | UnityArchitect.Core, UnityArchitect.Platforms.Unity.MVP, UnityArchitect.Systems.Presentation |
| `UnityArchitect.Platforms.Unity.Presentation.MVP.Tests` | Editor | 1 | UnityArchitect.Core, UnityArchitect.Platforms.Unity.MVP, UnityArchitect.Platforms.Unity.Presentation, UnityArchitect.Platforms.Unity.Presentation.MVP, UnityArchitect.Systems.Presentation |
| `UnityArchitect.Platforms.Unity.Privacy` | Runtime | 7 | UnityArchitect.Core, UnityArchitect.Systems.Privacy |
| `UnityArchitect.Platforms.Unity.Privacy.AppOwned` | Runtime | 2 | UnityArchitect.Platforms.Unity.Privacy, UnityArchitect.Systems.Privacy |
| `UnityArchitect.Platforms.Unity.Privacy.Editor` | Editor | 3 | UnityArchitect.Platforms.Unity.Privacy, UnityArchitect.Systems.Privacy |
| `UnityArchitect.Platforms.Unity.Privacy.Tests` | Editor | 4 | UnityArchitect.Platforms.Unity.Privacy, UnityArchitect.Platforms.Unity.Privacy.Editor, UnityArchitect.Systems.Privacy |
| `UnityArchitect.Platforms.Unity.Quality` | Runtime | 4 | UnityArchitect.Core, UnityArchitect.Platforms.Unity.Threading, UnityArchitect.Systems.Quality, UnityArchitect.Systems.Threading |
| `UnityArchitect.Platforms.Unity.Quality.Editor` | Editor | 1 | UnityArchitect.Platforms.Unity.Quality |
| `UnityArchitect.Platforms.Unity.RemoteConfig` | Runtime | 7 | UnityArchitect.Core, UnityArchitect.Platforms.Unity.Events, UnityArchitect.Platforms.Unity.Save, UnityArchitect.Platforms.Unity.Threading, UnityArchitect.Systems.RemoteConfig, UnityArchitect.Systems.Save, UnityArchitect.Systems.Threading |
| `UnityArchitect.Platforms.Unity.RemoteConfig.Editor` | Editor | 3 | UnityArchitect.Platforms.Unity.Events, UnityArchitect.Platforms.Unity.RemoteConfig, UnityArchitect.Systems.RemoteConfig |
| `UnityArchitect.Platforms.Unity.RemoteConfig.Firebase` | Runtime | 2 | UnityArchitect.Platforms.Unity.FirebaseIntegration, UnityArchitect.Platforms.Unity.RemoteConfig, UnityArchitect.Systems.RemoteConfig |
| `UnityArchitect.Platforms.Unity.RemoteConfig.Firebase.Editor` | Editor | 2 | UnityArchitect.Platforms.Unity.RemoteConfig, UnityArchitect.Platforms.Unity.RemoteConfig.Firebase |
| `UnityArchitect.Platforms.Unity.Resource` | Runtime | 11 | UnityArchitect.Core, UnityArchitect.Platforms.Unity.Threading, UnityArchitect.Systems.Resource, UnityArchitect.Systems.Threading |
| `UnityArchitect.Platforms.Unity.Resource.Editor` | Editor | 3 | UnityArchitect.Platforms.Unity.Resource |
| `UnityArchitect.Platforms.Unity.Resource.Tests` | Editor | 3 | UnityArchitect.Core, UnityArchitect.Platforms.Unity.Resource, UnityArchitect.Platforms.Unity.Threading, UnityArchitect.Systems.Resource, UnityArchitect.Systems.Threading |
| `UnityArchitect.Platforms.Unity.Save` | Runtime | 5 | UnityArchitect.Core, UnityArchitect.Systems.Save |
| `UnityArchitect.Platforms.Unity.Save.Editor` | Editor | 3 | UnityArchitect.Platforms.Unity.Save, UnityArchitect.Systems.Save |
| `UnityArchitect.Platforms.Unity.Scene` | Runtime | 13 | UnityArchitect.Core, UnityArchitect.Systems.Scene |
| `UnityArchitect.Platforms.Unity.Scene.Editor` | Editor | 6 | UnityArchitect.Platforms.Unity.Scene |
| `UnityArchitect.Platforms.Unity.Scene.Tests` | Editor | 4 | UnityArchitect.Core, UnityArchitect.Platforms.Unity.Scene, UnityArchitect.Platforms.Unity.Scene.Editor, UnityArchitect.Systems.Scene |
| `UnityArchitect.Platforms.Unity.Scheduling` | Runtime | 3 | UnityArchitect.Core, UnityArchitect.Platforms.Unity.Lifecycle, UnityArchitect.Platforms.Unity.Logging, UnityArchitect.Platforms.Unity.Time, UnityArchitect.Systems.Logging, UnityArchitect.Systems.Scheduling, UnityArchitect.Systems.Time |
| `UnityArchitect.Platforms.Unity.Threading` | Runtime | 3 | UnityArchitect.Core, UnityArchitect.Platforms.Unity.Logging, UnityArchitect.Systems.Logging, UnityArchitect.Systems.Threading |
| `UnityArchitect.Platforms.Unity.Time` | Runtime | 2 | UnityArchitect.Core, UnityArchitect.Platforms.Unity.Lifecycle, UnityArchitect.Systems.Time |
| `UnityArchitect.Platforms.Unity.Transition` | Runtime | 8 | UnityArchitect.Core |
| `UnityArchitect.Platforms.Unity.Transition.Editor` | Editor | 1 | UnityArchitect.Platforms.Unity.Transition |
| `UnityArchitect.Platforms.Unity.Transition.Tests` | Editor | 2 | UnityArchitect.Platforms.Unity.Transition, UnityArchitect.Platforms.Unity.Transition.Editor |
| `UnityArchitect.Platforms.Unity.UGUI.Presentation` | Runtime | 16 | UnityArchitect.Core, UnityArchitect.Platforms.Unity.Presentation, UnityArchitect.Systems.Presentation |
| `UnityArchitect.Platforms.Unity.UGUI.Presentation.Editor` | Editor | 1 | UnityArchitect.Platforms.Unity.UGUI.Presentation |
| `UnityArchitect.Platforms.Unity.UGUI.Presentation.Localization` | Runtime | 3 | UnityArchitect.Core, UnityArchitect.Platforms.Unity.Localization, UnityArchitect.Systems.Localization, UnityArchitect.Systems.Presentation |
| `UnityArchitect.Platforms.Unity.UGUI.Presentation.Localization.Editor` | Editor | 5 | UnityArchitect.Platforms.Unity.Localization, UnityArchitect.Platforms.Unity.Localization.Editor, UnityArchitect.Platforms.Unity.UGUI.Presentation.Localization, UnityArchitect.Systems.Localization |
| `UnityArchitect.Platforms.Unity.UGUI.Presentation.Localization.Tests` | Editor | 2 | UnityArchitect.Core, UnityArchitect.Platforms.Unity.Localization, UnityArchitect.Platforms.Unity.Presentation, UnityArchitect.Platforms.Unity.UGUI.Presentation.Localization, UnityArchitect.Platforms.Unity.UGUI.Presentation.Localization.Editor, UnityArchitect.Systems.Localization, UnityArchitect.Systems.Presentation |
| `UnityArchitect.Platforms.Unity.UINavigation` | Runtime | 18 | UnityArchitect.Core, UnityArchitect.Platforms.Unity.Presentation, UnityArchitect.Platforms.Unity.Resource, UnityArchitect.Platforms.Unity.Scene, UnityArchitect.Systems.Presentation, UnityArchitect.Systems.Resource, UnityArchitect.Systems.UINavigation |
| `UnityArchitect.Platforms.Unity.UINavigation.Editor` | Editor | 18 | UnityArchitect.Platforms.Unity.Presentation, UnityArchitect.Platforms.Unity.Scene, UnityArchitect.Platforms.Unity.UINavigation, UnityArchitect.Systems.UINavigation |
| `UnityArchitect.Platforms.Unity.UINavigation.Tests` | Editor | 6 | UnityArchitect.Core, UnityArchitect.Platforms.Unity.MVP, UnityArchitect.Platforms.Unity.Presentation, UnityArchitect.Platforms.Unity.Presentation.MVP, UnityArchitect.Platforms.Unity.Scene, UnityArchitect.Platforms.Unity.UINavigation, UnityArchitect.Systems.Presentation, UnityArchitect.Systems.Scene, UnityArchitect.Systems.UINavigation |
| `UnityArchitect.RemoteConfig.Firebase.Tests` | Editor | 1 | UnityArchitect.Platforms.Unity.RemoteConfig, UnityArchitect.Platforms.Unity.RemoteConfig.Firebase, UnityArchitect.Systems.RemoteConfig |
| `UnityArchitect.RemoteConfig.Tests` | Editor | 2 | UnityArchitect.Platforms.Unity.Events, UnityArchitect.Platforms.Unity.RemoteConfig, UnityArchitect.Platforms.Unity.RemoteConfig.Editor, UnityArchitect.Systems.RemoteConfig, UnityArchitect.Systems.Save, UnityArchitect.Systems.Threading |
| `UnityArchitect.Systems.Advertising` | Runtime | 27 | UnityArchitect.Core |
| `UnityArchitect.Systems.Advertising.Tests` | Editor | 8 | UnityArchitect.Platforms.Unity.Advertising, UnityArchitect.Systems.Advertising |
| `UnityArchitect.Systems.Analytics` | Runtime | 18 | UnityArchitect.Core |
| `UnityArchitect.Systems.Analytics.Tests` | Editor | 5 | UnityArchitect.Core, UnityArchitect.Platforms.Unity.Analytics, UnityArchitect.Platforms.Unity.Events, UnityArchitect.Platforms.Unity.Lifecycle, UnityArchitect.Systems.Analytics |
| `UnityArchitect.Systems.Audio` | Runtime | 8 | UnityArchitect.Core |
| `UnityArchitect.Systems.Haptics` | Runtime | 6 | UnityArchitect.Core |
| `UnityArchitect.Systems.IAP` | Runtime | 15 | UnityArchitect.Core |
| `UnityArchitect.Systems.Input` | Runtime | 10 | UnityArchitect.Core |
| `UnityArchitect.Systems.LocalNotifications` | Runtime | 11 | UnityArchitect.Core, UnityArchitect.Systems.Save |
| `UnityArchitect.Systems.Localization` | Runtime | 5 | UnityArchitect.Core |
| `UnityArchitect.Systems.Logging` | Runtime | 3 | — |
| `UnityArchitect.Systems.Network` | Runtime | 8 | UnityArchitect.Core |
| `UnityArchitect.Systems.Network.Tests` | Editor | 2 | UnityArchitect.Core, UnityArchitect.Platforms.Unity.Network, UnityArchitect.Systems.Network |
| `UnityArchitect.Systems.Pooling` | Runtime | 4 | UnityArchitect.Core |
| `UnityArchitect.Systems.Presentation` | Runtime | 10 | UnityArchitect.Core |
| `UnityArchitect.Systems.Presentation.Tests` | Editor | 21 | UnityArchitect.Core, UnityArchitect.Platforms.Unity.Presentation, UnityArchitect.Platforms.Unity.UGUI.Presentation, UnityArchitect.Systems.Presentation |
| `UnityArchitect.Systems.Privacy` | Runtime | 13 | UnityArchitect.Core |
| `UnityArchitect.Systems.Quality` | Runtime | 6 | UnityArchitect.Core |
| `UnityArchitect.Systems.RemoteConfig` | Runtime | 8 | UnityArchitect.Core, UnityArchitect.Systems.Save |
| `UnityArchitect.Systems.Resource` | Runtime | 5 | UnityArchitect.Core |
| `UnityArchitect.Systems.Save` | Runtime | 10 | UnityArchitect.Core |
| `UnityArchitect.Systems.Scene` | Runtime | 9 | UnityArchitect.Core |
| `UnityArchitect.Systems.Scheduling` | Runtime | 1 | — |
| `UnityArchitect.Systems.Threading` | Runtime | 1 | — |
| `UnityArchitect.Systems.Time` | Runtime | 3 | UnityArchitect.Core |
| `UnityArchitect.Systems.UINavigation` | Runtime | 12 | UnityArchitect.Core |


See [Assembly Index](../Reference/AssemblyIndex.md) for the compact complete index and [module ownership](../Modules/README.md) for API ownership.
