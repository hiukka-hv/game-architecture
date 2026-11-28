---
document_id: "UA-EVIDENCE-PACK-CHATGPT"
title: "ChatGPT Evidence Pack"
document_type: "evidence-pack"
status: "generated"
verification_level: "repository-evidence"
implementation_state: "mixed"
last_verified_at: "2026-11-28T13:45:03.3712790Z"
project_fingerprint: "6dc4a987f2a05cdfe995d22985cffc8be7ada379faf1c350529e119a710b26cb"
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
- Project fingerprint `6dc4a987f2a05cdfe995d22985cffc8be7ada379faf1c350529e119a710b26cb`.
- API surface fingerprint `edfe22349bf01eaff955d3142435be994acebfe34ede4ae4dc7a664502c0ffc2`.
- Candidate-map fingerprint `16e7ff1c253cb7fbdc1d86b0bb4a8d711cde264468bd31ef881042a707ab6bd4`.
- Manifest: 138 assemblies, 68 composition modules, 1241 indexed types, 6 scenes, 15 startup phases, 0 manifest validation issues.
- Public API: 4951 entries across 34 owners. API presence and candidate references are not behavioral proof.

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
| ApplicationShell | Evidence Mapping | 983 |
| Audio | Inventory Pending | 102 |
| Authentication | Not classified | 126 |
| Bootstrap | Evidence Mapping | 27 |
| Core | Evidence Mapping | 135 |
| Diagnostics | Evidence Mapping | 38 |
| Events | Inventory Pending | 129 |
| GameFlow | Integration Complete / Device Pending | 164 |
| Haptics | Inventory Pending | 49 |
| IAP | Evidence Mapping | 218 |
| Input | Evidence Mapping | 66 |
| Lifecycle | Inventory Pending | 15 |
| LocalNotifications | Inventory Pending | 208 |
| Localization | Inventory Pending | 73 |
| Logging | Runtime Verified | 39 |
| MVP | Runtime Verified | 48 |
| Network | Evidence Mapping | 111 |
| Optimization | Evidence Mapping | 139 |
| PlayerProgress | Not classified | 269 |
| Pooling | Inventory Pending | 33 |
| Presentation | Evidence Mapping | 235 |
| Privacy | Inventory Pending | 168 |
| Quality | Inventory Pending | 48 |
| RemoteConfig | Evidence Mapping | 125 |
| Resource | Evidence Mapping | 44 |
| Save | Evidence Mapping | 88 |
| Scene | Evidence Mapping | 110 |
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

- Candidate map: 2324 fresh-reference, 15 stale-reference, 913 owning-contract review, 86 provider/device pending, 1613 missing.
- Semantic verification decisions are curated only in the coverage ledger.
- Device performance, visual quality, physical input and provider-console behavior remain pending unless explicitly recorded in that ledger.
- Ask Codex for a new verified Evidence Pack whenever the working tree changes materially.
