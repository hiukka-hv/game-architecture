---
document_id: "UA-FLOW-STARTUP"
title: "Startup and Shutdown"
document_type: "flow"
status: "generated"
verification_level: "repository-evidence"
implementation_state: "mixed"
last_verified_at: "2026-11-28T05:33:57.0381910Z"
project_fingerprint: "a96c4f715cdfffa03dc2d16b5ac9a09448cc9a0470cd5482f8f88aeac1c342b3"
source_scope:
  - "Library/UnityArchitect/Architecture/manifest.json"
  - "AGENTS.md"
  - "Assets/UnityArchitect/Foundation/GameFlow/README.md"
---
# Startup and Shutdown

The phase and step table below is asset evidence from the fresh architecture manifest. Runtime guarantees must still be read from the coverage ledger.

## Startup pipeline

### 1. Splash

Mode: `Sequential` · Weight: `0.0`
Condition: `Game.Flow.SplashEnabledGameFlowCondition`

| Step | Type | Failure | Retry | Timeout | Scenes |
|---:|---|---|---:|---:|---|
| 1 | `Game.Flow.EnterSplashGameFlowStep` | RetryThenAbort | 1 | 30.0s | splash |
| 2 | `Game.Flow.PlaySplashEnterGameFlowStep` | Abort | 0 | 15.0s | — |

### 2. Prepare Loading

Mode: `Sequential` · Weight: `0.0`

| Step | Type | Failure | Retry | Timeout | Scenes |
|---:|---|---|---:|---:|---|
| 1 | `UnityArchitect.GameFlow.LoadSceneGameFlowStep` | RetryThenAbort | 2 | 30.0s | loading |

### 3. Enter Loading

Mode: `Sequential` · Weight: `0.0`

| Step | Type | Failure | Retry | Timeout | Scenes |
|---:|---|---|---:|---:|---|
| 1 | `Game.Flow.EnterLoadingGameFlowStep` | Abort | 0 | 20.0s | loading, splash |
| 2 | `Game.Flow.ReleaseInitialSceneGameFlowStep` | Abort | 0 | 0.0s | — |

### 4. Initialize Persistent

Mode: `Sequential` · Weight: `0.15000000596046448`

| Step | Type | Failure | Retry | Timeout | Scenes |
|---:|---|---|---:|---:|---|
| 1 | `UnityArchitect.GameFlow.LoadSceneGameFlowStep` | RetryThenAbort | 2 | 30.0s | persistent |

### 5. Load Local Guest Profile

Mode: `Sequential` · Weight: `0.05000000074505806`

| Step | Type | Failure | Retry | Timeout | Scenes |
|---:|---|---|---:|---:|---|
| 1 | `Game.Flow.LoadLocalGuestProfileGameFlowStep` | Abort | 0 | 0.0s | — |

### 6. Initialize Player Account

Mode: `Sequential` · Weight: `0.05000000074505806`

| Step | Type | Failure | Retry | Timeout | Scenes |
|---:|---|---|---:|---:|---|
| 1 | `Game.Flow.InitializePlayerAccountGameFlowStep` | Abort | 0 | 0.0s | — |

### 7. Load Settings

Mode: `Sequential` · Weight: `0.05000000074505806`

| Step | Type | Failure | Retry | Timeout | Scenes |
|---:|---|---|---:|---:|---|
| 1 | `Game.Flow.LoadSettingsGameFlowStep` | RetryThenContinue | 1 | 5.0s | — |

### 8. Apply Saved Quality

Mode: `Sequential` · Weight: `0.019999999552965164`

| Step | Type | Failure | Retry | Timeout | Scenes |
|---:|---|---|---:|---:|---|
| 1 | `Game.Flow.ApplyQualityGameFlowStep` | Abort | 0 | 2.0s | — |

### 9. Check Connectivity

Mode: `Sequential` · Weight: `0.05000000074505806`

| Step | Type | Failure | Retry | Timeout | Scenes |
|---:|---|---|---:|---:|---|
| 1 | `Game.Flow.CheckConnectivityGameFlowStep` | Abort | 0 | 0.0s | — |

### 10. Refresh Remote Config and Preload Initial Route

Mode: `Parallel` · Weight: `0.7000000476837158`

| Step | Type | Failure | Retry | Timeout | Scenes |
|---:|---|---|---:|---:|---|
| 1 | `Game.Flow.RefreshRemoteConfigGameFlowStep` | Continue | 0 | 5.0s | — |
| 2 | `Game.Flow.LoadInitialRouteGameFlowStep` | RetryThenAbort | 2 | 30.0s | — |

### 11. Initialize Privacy

Mode: `Sequential` · Weight: `0.019999999552965164`

| Step | Type | Failure | Retry | Timeout | Scenes |
|---:|---|---|---:|---:|---|
| 1 | `Game.Flow.InitializePrivacyConsentGameFlowStep` | Abort | 0 | 0.0s | — |

### 12. Resolve Analytics Consent

Mode: `Sequential` · Weight: `0.019999999552965164`

| Step | Type | Failure | Retry | Timeout | Scenes |
|---:|---|---|---:|---:|---|
| 1 | `Game.Flow.ResolveAnalyticsConsentGameFlowStep` | Abort | 0 | 0.0s | — |

### 13. Prepare Initial Route

Mode: `Sequential` · Weight: `0.20000000298023224`

| Step | Type | Failure | Retry | Timeout | Scenes |
|---:|---|---|---:|---:|---|
| 1 | `Game.Flow.PrepareInitialRouteGameFlowStep` | RetryThenAbort | 1 | 20.0s | — |

### 14. Enter Initial Route

Mode: `Sequential` · Weight: `0.0`

| Step | Type | Failure | Retry | Timeout | Scenes |
|---:|---|---|---:|---:|---|
| 1 | `Game.Flow.EnterInitialRouteGameFlowStep` | Abort | 0 | 20.0s | — |

### 15. Start Optional Services

Mode: `Sequential` · Weight: `0.0`

| Step | Type | Failure | Retry | Timeout | Scenes |
|---:|---|---|---:|---:|---|
| 1 | `Game.Flow.StartOptionalServicesGameFlowStep` | Abort | 0 | 0.0s | — |

## Shutdown ownership

Application shutdown runs through the Core application owner. Scene/route/UI resources release through their owning scopes and leases. Repeated shutdown, cancellation and failure cleanup are normal lifecycle paths; exact behavioral coverage remains classified in the ledger.
