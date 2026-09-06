---
document_id: "UA-EVIDENCE-PACK-CHATGPT"
title: "ChatGPT Evidence Pack"
document_type: "evidence-pack"
status: "generated"
verification_level: "repository-evidence"
implementation_state: "mixed"
last_verified_at: "2026-08-29T13:46:17.2568461Z"
project_fingerprint: "a652b6aaf7db5ff7c0aeee46d5eba499517a2c4436674245812cc13bdd58f2e9"
source_scope:
  - "Library/UnityArchitect/Architecture/manifest.json"
  - ".agents/knowledge/foundation-public-api-inventory.json"
  - ".agents/knowledge/foundation-public-api-evidence-candidates.json"
  - ".agents/knowledge/module-public-api-coverage-ledger.md"
---
# ChatGPT Evidence Pack

This bounded pack may be sent to the dedicated ChatGPT project chat. It contains repository-relative evidence only and grants no source mutation authority.

## Snapshot identity

- Unity `6000.3.12f1`, build target `Android`.
- Project fingerprint `a652b6aaf7db5ff7c0aeee46d5eba499517a2c4436674245812cc13bdd58f2e9`.
- API surface fingerprint `aa5d742f2e07eda565af26db867d19e189c1e068e25e050616a5f515491df372`.
- Candidate-map fingerprint `f8ce1af88ad019f6e45f3572021f05c6a96e5154f38314ea03facad425b63446`.
- Manifest: 121 assemblies, 81 composition modules, 907 indexed types, 6 scenes, 13 startup phases, zero manifest validation issues.
- Public API: 3927 entries across 31 owners. API presence and candidate references are not behavioral proof.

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
| Analytics | Evidence Mapping | 132 |
| ApplicationShell | Evidence Mapping | 642 |
| Audio | Inventory Pending | 100 |
| Bootstrap | Integration Complete / Device Pending | 27 |
| Core | Runtime Verified | 102 |
| Diagnostics | Inventory Pending | 12 |
| Events | Inventory Pending | 129 |
| GameFlow | Integration Complete / Device Pending | 162 |
| Haptics | Inventory Pending | 49 |
| IAP | Inventory Pending | 204 |
| Input | Evidence Mapping | 66 |
| Lifecycle | Inventory Pending | 15 |
| LocalNotifications | Inventory Pending | 204 |
| Localization | Inventory Pending | 73 |
| Logging | Runtime Verified | 39 |
| MVP | Runtime Verified | 48 |
| Network | Evidence Mapping | 111 |
| Pooling | Inventory Pending | 31 |
| Presentation | Evidence Mapping | 235 |
| Privacy | Inventory Pending | 154 |
| Quality | Inventory Pending | 48 |
| RemoteConfig | Evidence Mapping | 110 |
| Resource | Evidence Mapping | 44 |
| Save | Inventory Pending | 77 |
| Scene | Evidence Mapping | 110 |
| Scheduling | Inventory Pending | 24 |
| Threading | Inventory Pending | 20 |
| Time | Inventory Pending | 24 |
| Transition | Evidence Mapping | 52 |
| UINavigation | Inventory Pending | 182 |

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
| 5 | Load Settings | Sequential | 1 |
| 6 | Apply Saved Quality | Sequential | 1 |
| 7 | Check Connectivity | Sequential | 1 |
| 8 | Refresh Remote Config and Preload Initial Route | Parallel | 2 |
| 9 | Initialize Privacy | Sequential | 1 |
| 10 | Resolve Analytics Consent | Sequential | 1 |
| 11 | Initialize Analytics and Advertising | Parallel | 2 |
| 12 | Prepare Initial Route | Sequential | 1 |
| 13 | Enter Initial Route | Sequential | 1 |

## Tool surfaces

- 14 literal Editor menu commands were found in current source.
- 10 Game-owned Runtime Debug page providers were found.
- 37 package specifications are present.
- Deterministic tools cover architecture queries, filesystem Unity automation, public API inventory, package export and this documentation export.

## Explicit limits

- Candidate map: 1303 fresh-reference, 278 stale-reference, 548 owning-contract review, 364 provider/device pending, 1434 missing.
- Semantic verification decisions are curated only in the coverage ledger.
- Device performance, visual quality, physical input and provider-console behavior remain pending unless explicitly recorded in that ledger.
- Ask Codex for a new verified Evidence Pack whenever the working tree changes materially.
