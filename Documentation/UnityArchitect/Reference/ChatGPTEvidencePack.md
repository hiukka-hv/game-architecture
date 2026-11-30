---
document_id: "UA-EVIDENCE-PACK-CHATGPT"
title: "ChatGPT Evidence Pack"
document_type: "evidence-pack"
status: "generated"
verification_level: "repository-evidence"
implementation_state: "mixed"
last_verified_at: "2026-11-30T15:15:38.1305310Z"
project_fingerprint: "a120ebdb10a23896f92b7d237fb67b19f8376f5b92f63f74a0709421502349f2"
source_scope:
  - "Library/UnityArchitect/Architecture/manifest.json"
  - ".agents/knowledge/foundation-public-api-inventory.json"
  - ".agents/knowledge/foundation-public-api-evidence-candidates.json"
  - ".agents/knowledge/module-public-api-coverage-ledger.md"
---
# ChatGPT Evidence Pack

This bounded pack may be sent to the dedicated ChatGPT project chat. It contains repository-relative evidence only and grants no source mutation authority.

## Snapshot identity

- Unity `6000.3.25f1`, build target `StandaloneOSX`.
- Project fingerprint `a120ebdb10a23896f92b7d237fb67b19f8376f5b92f63f74a0709421502349f2`.
- API surface fingerprint `0fd987d1bb3bdc31e8abcb574f814697a54b11b6b1c076d0d0b9a9f9424a026a`.
- Candidate-map fingerprint `ea1a8a085e8c6f925a6493b88a851405625123b987f86cd749a1035e6c9213e4`.
- Manifest: 140 assemblies, 68 composition modules, 1263 indexed types, 6 scenes, 15 startup phases, 0 manifest validation issues.
- Public API: 4913 entries across 34 owners. API presence and candidate references are not behavioral proof.

## Architecture invariants

- Dependency direction: `Core -> Systems -> Platforms.Unity -> GameFlow -> Genres -> Game`.
- Bootstrap constructs the application and starts GameFlow.
- Persistent owns shared cross-route services; Game owns final composition and product policy.
- Routes and scopes own cleanup through explicit leases/lifecycle contracts.
- A valid visual owner remains active until the next route commits.
- Base Presentation stays independent from Localization, MVP, Audio, Haptics and Game through optional integrations/adapters.

## Module evidence status

| Owner | Curated ledger status | API entries |
|---|---|---:|
| Advertising | Inventory Pending | 692 |
| Analytics | Evidence Mapping | 157 |
| ApplicationShell | Evidence Mapping | 1018 |
| Audio | Inventory Pending | 108 |
| Authentication | Not classified | 126 |
| Bootstrap | Evidence Mapping | 19 |
| Core | Evidence Mapping | 139 |
| Diagnostics | Evidence Mapping | 38 |
| Events | Inventory Pending | 103 |
| GameFlow | Integration Complete / Device Pending | 171 |
| Haptics | Inventory Pending | 49 |
| IAP | Evidence Mapping | 218 |
| Input | Evidence Mapping | 66 |
| Lifecycle | Inventory Pending | 15 |
| LocalNotifications | Inventory Pending | 208 |
| Localization | Inventory Pending | 73 |
| Logging | Runtime Verified | 41 |
| MVP | Runtime Verified | 48 |
| Network | Evidence Mapping | 111 |
| Optimization | Evidence Mapping | 139 |
| PlayerProgress | Not classified | 269 |
| Pooling | Inventory Pending | 33 |
| Presentation | Evidence Mapping | 235 |
| Privacy | Inventory Pending | 168 |
| Quality | Inventory Pending | 48 |
| RemoteConfig | Evidence Mapping | 125 |
| Resource | Evidence Mapping | 46 |
| Save | Evidence Mapping | 88 |
| Scene | Evidence Mapping | 94 |
| Scheduling | Inventory Pending | 24 |
| Threading | Inventory Pending | 20 |
| Time | Inventory Pending | 24 |
| Transition | Evidence Mapping | 52 |
| UINavigation | Inventory Pending | 183 |

## Scenes

| ID | Address | Lifetime | Scope |
|---|---|---|---|
| `menu` | `Scenes/Menu` | route/local | `UnityArchitect.Platforms.Unity.Scene.UnityLocalSceneServiceScope` |
| `splash` | `Scenes/Splash` | route/local | `None` |
| `loading` | `Scenes/Loading` | route/local | `None` |
| `navigation-loading` | `Scenes/NavigationLoading` | route/local | `None` |
| `persistent` | `Scenes/Persistent` | persistent | `UnityArchitect.Platforms.Unity.Scene.UnitySharedSceneServiceScope` |
| `gameplay` | `Scenes/Gameplay` | route/local | `UnityArchitect.Platforms.Unity.Scene.UnityLocalSceneServiceScope` |

## Startup phases

| # | Phase | Mode | Steps |
|---:|---|---|---:|
| 1 | Splash | Sequential | 2 |
| 2 | Prepare Loading | Sequential | 1 |
| 3 | Enter Loading | Sequential | 2 |
| 4 | Initialize Persistent | Sequential | 1 |
| 5 | Load Local Guest Profile | Sequential | 1 |
| 6 | Initialize Player Account | Sequential | 1 |
| 7 | Load Settings | Sequential | 1 |
| 8 | Apply Saved Quality | Sequential | 1 |
| 9 | Check Connectivity | Sequential | 1 |
| 10 | Refresh Remote Config and Preload Initial Route | Parallel | 2 |
| 11 | Initialize Privacy | Sequential | 1 |
| 12 | Resolve Analytics Consent | Sequential | 1 |
| 13 | Prepare Initial Route | Sequential | 1 |
| 14 | Enter Initial Route | Sequential | 1 |
| 15 | Start Optional Services | Sequential | 1 |

## Tool surfaces

- 23 literal Editor menu commands were found in current source.
- 14 Game-owned Runtime Debug page providers were found.
- 38 package specifications are present.
- Deterministic tools cover architecture queries, filesystem Unity automation, public API inventory, package export and this documentation export.

## Explicit limits

- Candidate map: 2095 fresh-reference, 105 stale-reference, 737 owning-contract review, 530 provider/device pending, 1446 missing.
- Semantic verification decisions are curated only in the coverage ledger.
- Device performance, visual quality, physical input and provider-console behavior remain pending unless explicitly recorded in that ledger.
- Ask Codex for a new verified Evidence Pack whenever the working tree changes materially.
