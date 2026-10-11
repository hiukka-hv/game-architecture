---
document_id: "UA-EVIDENCE-PACK-CHATGPT"
title: "ChatGPT Evidence Pack"
document_type: "evidence-pack"
status: "generated"
verification_level: "repository-evidence"
implementation_state: "mixed"
last_verified_at: "2026-10-11T15:45:17.6959450Z"
project_fingerprint: "17ac3d329d3e999454f75dbbb83d89eb94ea2d6bcad97fa5fe5840c48bea06ba"
source_scope:
  - "Library/UnityArchitect/Architecture/manifest.json"
  - ".agents/knowledge/foundation-public-api-inventory.json"
  - ".agents/knowledge/foundation-public-api-evidence-candidates.json"
  - ".agents/knowledge/module-public-api-coverage-ledger.md"
---
# ChatGPT Evidence Pack

This bounded pack may be sent to the dedicated ChatGPT project chat. It contains repository-relative evidence only and grants no source mutation authority.

## Snapshot identity

- Unity `6000.3.25f1`, build target `Android`.
- Project fingerprint `17ac3d329d3e999454f75dbbb83d89eb94ea2d6bcad97fa5fe5840c48bea06ba`.
- API surface fingerprint `490dc9630bb0cc48f332ea7a7bdf97cf035b515014fa1288030600a9e64e1cc6`.
- Candidate-map fingerprint `c1c25f350ebddd39faf65451374a529f33bd59549a3af89d625e5a54366fd54b`.
- Manifest: 137 assemblies, 88 composition modules, 1230 indexed types, 6 scenes, 15 startup phases, 0 manifest validation issues.
- Public API: 4381 entries across 34 owners. API presence and candidate references are not behavioral proof.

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
| Advertising | Inventory Pending | 736 |
| Analytics | Evidence Mapping | 157 |
| ApplicationShell | Evidence Mapping | 630 |
| Audio | Inventory Pending | 99 |
| Authentication | Not classified | 97 |
| Bootstrap | Evidence Mapping | 27 |
| Core | Evidence Mapping | 135 |
| Diagnostics | Evidence Mapping | 35 |
| Events | Inventory Pending | 103 |
| GameFlow | Integration Complete / Device Pending | 164 |
| Haptics | Inventory Pending | 49 |
| IAP | Evidence Mapping | 183 |
| Input | Evidence Mapping | 66 |
| Lifecycle | Inventory Pending | 5 |
| LocalNotifications | Inventory Pending | 208 |
| Localization | Inventory Pending | 70 |
| Logging | Runtime Verified | 39 |
| MVP | Runtime Verified | 47 |
| Network | Evidence Mapping | 111 |
| Optimization | Evidence Mapping | 135 |
| PlayerProgress | Not classified | 253 |
| Pooling | Inventory Pending | 15 |
| Presentation | Evidence Mapping | 235 |
| Privacy | Inventory Pending | 161 |
| Quality | Inventory Pending | 38 |
| RemoteConfig | Evidence Mapping | 124 |
| Resource | Evidence Mapping | 44 |
| Save | Evidence Mapping | 67 |
| Scene | Evidence Mapping | 110 |
| Scheduling | Inventory Pending | 20 |
| Threading | Inventory Pending | 15 |
| Time | Inventory Pending | 9 |
| Transition | Evidence Mapping | 52 |
| UINavigation | Inventory Pending | 177 |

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

- 16 literal Editor menu commands were found in current source.
- 14 Game-owned Runtime Debug page providers were found.
- 37 package specifications are present.
- Deterministic tools cover architecture queries, filesystem Unity automation, public API inventory, package export and this documentation export.

## Explicit limits

- Candidate map: 803 fresh-reference, 724 stale-reference, 239 owning-contract review, 1761 provider/device pending, 854 missing.
- Semantic verification decisions are curated only in the coverage ledger.
- Device performance, visual quality, physical input and provider-console behavior remain pending unless explicitly recorded in that ledger.
- Ask Codex for a new verified Evidence Pack whenever the working tree changes materially.
