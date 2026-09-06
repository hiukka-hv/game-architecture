---
document_id: "UA-FLOW-GAMEPLAY"
title: "Gameplay Reference Flow"
document_type: "flow"
status: "generated"
verification_level: "repository-evidence"
implementation_state: "mixed"
last_verified_at: "2026-08-29T13:46:17.2568461Z"
project_fingerprint: "a652b6aaf7db5ff7c0aeee46d5eba499517a2c4436674245812cc13bdd58f2e9"
source_scope:
  - "Library/UnityArchitect/Architecture/manifest.json"
  - "Assets/Game/README.md"
  - ".agents/knowledge/module-public-api-coverage-ledger.md"
---
# Gameplay Reference Flow

Gameplay is a Game-owned consumer proof, not a genre requirement. The current scene entry is `Scenes/Gameplay` and its lifetime is owned by Application Routing plus route contributors.

The reference slice exercises route loading, local scene composition, input, time/pause, scheduling, pooling, notifications and result presentation. It must not make Foundation depend on one game mode or genre.

## Indexed gameplay types

- `Game.Bootstrap.GameplayFeatureInstaller`
- `Game.Gameplay.EnergyOrbView`
- `Game.Gameplay.GameplayConfig`
- `Game.Gameplay.GameplayInputReader`
- `Game.Gameplay.GameplayPlayerMotor`
- `Game.Gameplay.GameplayPresenter`
- `Game.Gameplay.GameplayPresenterBinder`
- `Game.Gameplay.GameplayRouteContributor`
- `Game.Gameplay.GameplaySceneContext`
- `Game.Gameplay.GameplaySceneServiceInstaller`
- `Game.Gameplay.GameplayView`
- `Game.Gameplay.IGameplayRouteHost`
- `Game.Gameplay.IGameplayView`
- `Game.Gameplay.MissionConfig`
- `Game.Gameplay.MissionNotificationCoordinator`
- `Game.Gameplay.MissionResult`
- `Game.Gameplay.MissionResultRepository`
- `Game.Gameplay.MissionSensoryFeedback`
- `Game.Gameplay.MissionSession`
- `Game.Gameplay.MissionSessionFactory`
- `Game.Gameplay.MissionSnapshot`
- `Game.Gameplay.MissionSnapshotEventChannel`
- `Game.Gameplay.PausePopupPresenter`
- `Game.Gameplay.PausePopupPresenterBinder`
- `Game.Gameplay.PausePopupView`
- `Game.Gameplay.ResultPopupNavigationTarget`
- `Game.Gameplay.ResultPopupPresenter`
- `Game.Gameplay.ResultPopupPresenterBinder`
- `Game.Gameplay.ResultPopupView`
- `Game.Tests.Gameplay.GameplayCompositionTests`
- `Game.Tests.Gameplay.GameplayConfigAuthoringTests`
- `Game.Tests.Gameplay.GameplayEntryPlayModeTests`
- `Game.Tests.Gameplay.GameplayInputMovementTests`
- `Game.Tests.Gameplay.GameplayNotificationIntegrationTests`
- `Game.Tests.Gameplay.GameplayPopupFlowTests`
- `Game.Tests.Gameplay.GameplayRouteContributorTests`
- `Game.Tests.Gameplay.GameplayWorldCompositionTests`
- `Game.Tests.Gameplay.MissionRuntimeIntegrationTests`
- `Game.Tests.Gameplay.MissionSessionTests`

## Extension rule

New game modes contribute route content through explicit contracts and leases. Puzzle, midcore hub, direct-to-gameplay and multi-area games select different initial routes/configuration without changing Bootstrap or GameFlow mechanics.
