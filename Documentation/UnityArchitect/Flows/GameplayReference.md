---
document_id: "UA-FLOW-GAMEPLAY"
title: "Gameplay Reference Flow"
document_type: "flow"
status: "generated"
verification_level: "repository-evidence"
implementation_state: "mixed"
last_verified_at: "2026-11-30T15:31:35.8769130Z"
project_fingerprint: "a540e37557cc688d1ad21f3eb5877c13f4833c5212f7a8746d87349e4642ebf0"
source_scope:
  - "Library/UnityArchitect/Architecture/manifest.json"
  - "Assets/Game/README.md"
  - ".agents/knowledge/module-public-api-coverage-ledger.md"
---
# Gameplay Reference Flow

Gameplay is a Game-owned consumer proof, not a genre requirement. The current scene entry is `Scenes/Gameplay` and its lifetime is owned by Application Routing plus route contributors.

The reference slice exercises route loading, local scene composition, input, time/pause, scheduling, pooling, notifications and result presentation. It must not make Foundation depend on one game mode or genre.

## Indexed gameplay types

- `Game.Gameplay.EnergyOrbView`
- `Game.Gameplay.GameplayConfig`
- `Game.Gameplay.GameplayFeatureInstaller`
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
- `Game.Gameplay.MissionCommitRetryConfig`
- `Game.Gameplay.MissionConfig`
- `Game.Gameplay.MissionLegacyProgressImporter`
- `Game.Gameplay.MissionNotificationCoordinator`
- `Game.Gameplay.MissionPlayerProgressDefinitionContributor`
- `Game.Gameplay.MissionProgressDefinitions`
- `Game.Gameplay.MissionResult`
- `Game.Gameplay.MissionResultData`
- `Game.Gameplay.MissionResultRepository`
- `Game.Gameplay.MissionRewardClaimResult`
- `Game.Gameplay.MissionRewardData`
- `Game.Gameplay.MissionRewardRepository`
- `Game.Gameplay.MissionRewardedAdClaimService`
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
- `Game.Tests.Gameplay.MissionRewardedAdClaimServiceTests`
- `Game.Tests.Gameplay.MissionRuntimeIntegrationTests`
- `Game.Tests.Gameplay.MissionSessionTests`

## Extension rule

New game modes contribute route content through explicit contracts and leases. Puzzle, midcore hub, direct-to-gameplay and multi-area games select different initial routes/configuration without changing Bootstrap or GameFlow mechanics.
