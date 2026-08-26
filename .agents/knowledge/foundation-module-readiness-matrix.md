# Foundation Module Readiness Matrix

## Purpose and Evidence Boundary

This matrix is the Campaign 0B2A adoption and execution-readiness review for
the 27 reusable modules. It determines whether a module can enter its planned
real task, what minimum setup and tooling it needs, and which blocker must be
resolved first. It does not verify API behavior or mark a module complete.

The matrix is bound to the current deterministic evidence:

- API-surface fingerprint:
  `0c083704319cf3bb9cb0b5283ea0207a481de912c81c91b4df3bfcfa4c4ba9c6`;
- candidate-map fingerprint:
  `52a60fc9d69699f0d409f611b1fddc763eb6c73acb0e66c55ac3db02afac5808`;
- evidence-source fingerprint:
  `cba73aed4f65dc9aeca52fc1acba3a1f5c2717d14b3ed2ce18faad6606a034f7`;
- 3,637 API entries, 1,264 fresh compiled-reference candidates, 662 passive
  owning-contract review candidates, 86 provider-pending entries, and 1,625
  entries with no compiled-reference candidate;
- zero stale evidence assemblies and zero automatic semantic, verified, or
  not-applicable decisions;
- Architecture Doctor 9/9 checks with no error or warning;
- 37 package definitions, no dependency cycle, and 44/44 packaging tests.

Compiled references are navigation evidence only. The `Candidate split` column
uses disjoint `primaryOwner` counts and `R/P/X/M` for fresh reference, passive
owning-contract review, provider-pending, and missing candidates. Integration
APIs may also name secondary owners for coverage responsibility; those shared
owner summaries intentionally overlap and are not added to inventory totals.
None of these counts is a semantic verification decision.

## Classification and Gate Meanings

Adoption categories follow the repository standard:

- **Zero-configuration infrastructure** works after composition with useful
  defaults and should not gain a custom tool without a recurring workflow.
- **Configured system** needs an explicit config or composition choice, but a
  normal Inspector is preferred when setup is small.
- **Content-authoring workflow** owns catalogs, prefabs, keys, or other content
  where focused Editor assistance prevents repeated cross-asset mistakes.
- **Provider/platform adapter** keeps optional SDK, store, operating-system, or
  device behavior behind a provider-neutral boundary.

Gate labels mean:

- **Ready for real task**: no known foundation or composition blocker prevents
  the campaign from using the module; evidence gaps remain campaign work.
- **Foundation blocker**: a reusable contract or adapter required by the real
  task is absent.
- **Composition blocker**: the reusable capability exists, but the Game-owned
  application flow has not composed it at the required boundary.
- **Provider/device pending**: local provider-neutral work can proceed, while a
  real SDK, store, platform, visual, performance, or target-device claim stays
  explicitly unverified.
- **Stable-release blocker**: the module can be exercised locally, but the
  missing beta package definition blocks stable rollout.

## Campaign 1 — Settings and UI

| # | Module | Adoption category | Candidate split R/P/X/M | Gate |
| ---: | --- | --- | ---: | --- |
| 1 | Audio | Content-authoring | 29/12/0/59 | Ready |
| 2 | Haptics | Provider/platform | 12/18/0/19 | Device pending |
| 3 | Localization | Content-authoring | 33/2/0/38 | Ready |
| 4 | Logging | Configured system | 25/11/0/3 | Ready |
| 5 | MVP | Content-authoring | 29/4/0/15 | Ready |
| 6 | Presentation | Content-authoring | 142/35/0/40 | Ready |
| 7 | Quality | Configured system | 19/11/0/18 | Ready |
| 8 | Save | Configured system | 29/14/0/30 | Ready |
| 9 | UINavigation | Content-authoring | 43/40/0/99 | Ready |

Adoption and tooling decisions:

- **Audio:** compose `UnityAudioHost` and Audio services. Use Audio Manager for
  Addressable content and the existing small Runtime Debug workflow. It is
  ready for Settings; audio output and performance remain device-pending.
- **Haptics:** supply `HapticsConfig` and a provider module. The default
  Inspector is sufficient, and device diagnostics stay in the existing shared
  debug path. Physical effects and unsupported-device behavior remain pending.
- **Localization:** supply localization configuration and use the existing
  manager, key picker, font tools, and scoped UI migration window. The
  migration workflow scans project-owned folders, prefabs, or scenes, previews
  literal-to-key changes, adds fallback copy without automatic translation or
  overwrite, and leaves dynamic/conflicting rows for explicit review.
  Whole-project and selected-folder scope actions are explicit and idempotent;
  scan results are cached for responsive review. The obsolete Game-only font
  batch tool is removed so adoption has one reusable migration path.
  Language selection belongs to Settings; live locale and font behavior still
  needs focused and device evidence.
- **Logging:** compose Unity logging with optional `LogConfig`. Use its preset
  Inspector and Service Health signal, not a duplicate log-history window. The
  remaining small API gap is Campaign 1 evidence work.
- **MVP:** compose views, presenters, binders, and `ViewRoot`. Use the focused
  Inspector and optional Presentation integration, with no standalone runtime
  page. Activation, rollback, and listener cleanup need semantic evidence.
- **Presentation:** keep the base package neutral; UGUI and optional
  Localization/MVP integrations remain separate, while Game owns styling.
  Slice A added reusable Slider/Toggle contracts, separate UGUI adapters, and
  Game-owned neutral prefab atoms. The Game prefab taxonomy now separates
  `Controls`, `Text`, `Screens/<Feature>`, and `Popups/<Feature>` while
  preserving asset GUIDs. Labeled consumers nest the shared localized-text
  prefab. Composite controls such as ActionButton keep that nested renderer but
  own the effective localization binding on their root so screen/popup prefab
  variants can override keys directly. The optional Localization integration
  owns the batch-migration Editor workflow; Presentation base still needs no
  extra Editor or Runtime Debug surface. `UGuiSwitchView` reuses the neutral
  Toggle contract while Game owns switch styling, so a future UI adapter can be
  packaged separately without changing Settings or Foundation contracts.
- **Quality:** supply `QualityConfig`, compose the module and apply step, and
  use its focused Inspector. It is ready after the common UI controls exist;
  target-build frame pacing remains device-pending.
- **Save:** supply `SaveConfig`, compose the Save modules, and use Save Manager
  for authoring and inspection. Do not expose raw save mutation as permanent
  Runtime Debug. Concurrency, failure, and shutdown evidence remain open.
- **UINavigation:** the Menu now composes a local scene scope, auto-discovering
  installer, one resident screen, and shared UI scope. Its catalog-owned
  Settings popup proves Addressable acquisition, KeepAlive reuse, scope
  enter/exit, and shutdown release. Explicit Additional Targets remain
  available for targets outside normal same-root discovery. The Persistent
  application scene owns the single shared `EventSystem` and Input System UI
  module; transient UI scenes and Addressable popups do not create competing
  input bridges. The existing route and popup authoring workflow is sufficient;
  no separate Runtime Debug page is justified.

Campaign 1 subtotal: 829 entries = 361 fresh-reference + 147 passive-review,
0 provider-pending, and 321 missing candidates.

## Campaign 2 — Gameplay Entry and Scene Handoff

| # | Module | Adoption category | Candidate split R/P/X/M | Gate |
| ---: | --- | --- | ---: | --- |
| 10 | Input | Content-authoring | 41/10/0/2 | Device pending |
| 11 | Resource | Provider/platform | 30/3/0/3 | Provider pending |
| 12 | Scene | Content-authoring | 74/6/0/30 | Evidence mapping |
| 13 | Transition | Content-authoring | 31/5/0/16 | Device pending |

Adoption and tooling decisions:

- **Input:** supply an Input Action asset and compose the module. Use Unity's
  official Input Actions editor rather than duplicating it. Project settings
  and device input evidence remain open. Campaign 2 / Slice A now supplies one
  Game-owned action asset, validates both required maps/actions at composition,
  gives each presenter a map lease, and suppresses both maps with the shared
  suspension handle during handoff. No additional Editor tool is justified.
- **Resource:** configure Addressables and compose the resource provider. Use
  Addressables tooling plus only feature-specific address helpers.
  Slice A preloads and instantiates a catalog-backed level address, transfers
  one instance handle only after commit, and proves release on return. Wider
  cache, warm-instance, retry, and provider paths remain evidence gaps.
- **Scene:** supply the scene catalog and scene roots/scopes. The existing
  catalog window and wizard are justified for cross-asset setup. Load,
  activation, rollback, unload, and shutdown paths remain campaign work. Slice
  A proves the authored Gameplay registration, additive preparation, local
  scope initialization, active-scene commit, previous-owner unload, inverse
  return, resource-failure rollback, pre-cancel no-op, and shutdown-during-load
  barrier for the real Game consumer. A local scene service scope owns only
  lifetimes registered into its own collection; parent Persistent lifetimes
  remain owned by the parent provider during scene shutdown. Startup Loading
  and Navigation Loading now have separate scene/catalog/Addressable identities;
  `GameplayConfig` selects the navigation owner without reusing startup content.
- **Transition:** add `UnityTransitionSetup` and config through its
  create/repair/validate Inspector workflow. No extra window or runtime page is
  needed. Slice A keeps Menu or Navigation Loading as a valid visual owner and covers
  before each scene commit; the pointer Play Mode round trip proves local
  execution across both directions. Transition owns only cover/reveal; Loading
  owns progress and remains visible until the destination commits. Visual
  quality, timing, and performance require device evidence.

Campaign 2 subtotal: 251 entries = 176 fresh-reference + 24 passive-review,
0 provider-pending, and 51 missing candidates.

Campaign 2 / Slice A is implemented and locally validated. Slice B local
assurance adds dedicated Input and Resource test assemblies plus expanded Scene
and Transition fixtures; 35/35 focused Edit Mode cases pass at current source.
The remaining candidate gaps are explicitly reconciled to owning-contract,
Editor-mutation, provider, physical-input, visual-quality, or device evidence
rather than treated as automatic failures. This remains Foundation Phase 1A
verification, not Phase 1B module attachment.

## Campaign 3 — Gameplay Runtime Loop

| # | Module | Adoption category | Candidate split R/P/X/M | Gate |
| ---: | --- | --- | ---: | --- |
| 14 | Events | Content-authoring | 43/21/0/65 | Ready |
| 15 | Lifecycle | Zero-configuration | 5/2/0/8 | Device pending |
| 16 | Pooling | Configured system | 8/1/0/22 | Ready |
| 17 | Scheduling | Zero-configuration | 5/4/0/15 | Ready |
| 18 | Threading | Zero-configuration | 5/2/0/13 | Ready |
| 19 | Time | Zero-configuration | 19/2/0/3 | Ready |

Adoption and tooling decisions:

- **Events:** author ScriptableObject channels and variables with existing
  create actions and inspectors. No service registration or runtime page is
  required. Ordering, listener mutation, failure, and disposal remain open.
- **Lifecycle:** compose the Unity lifecycle module after Logging and
  Threading. Its host is automatic and needs no dedicated tool. Focus, pause,
  resume, and quit callbacks need Play Mode or device evidence.
- **Pooling:** compose the pool module or Unity GameObject adapter and use
  scene-scoped helpers. Expose only useful health counts in shared diagnostics.
  Foreign/repeated release and scene-exit cleanup remain open.
- **Scheduling:** compose the scheduler with useful defaults and optional
  limits. No custom Editor or Runtime Debug page is justified. Timing,
  callback failure, cancellation, and shutdown semantics remain open.
- **Threading:** compose the main-thread module with default or explicit
  budgets. No standalone authoring/runtime tool is justified. Queue,
  backpressure, cancellation, failure, and shutdown semantics remain open.
- **Time:** compose system and Unity time modules. No module config tool is
  needed; Game may expose a project-owned time debug control. Pause policy and
  device timing boundaries remain campaign work.

Local integration evidence now covers the complete mission spine: a real Game
consumer prewarms and rents pooled objects, plans work off-thread and applies it
on the main thread, schedules scaled respawn, publishes typed snapshots,
acquires focus/manual pause handles, and releases every route-owned instance on
exit. The current-source contract and consumer groups pass 19/19 and 22/22;
the Menu-to-Gameplay-to-Menu Play Mode case passes 1/1 with the resource count
returning from `2 + ActiveOrbCount` to zero. These results complete the local
Campaign 3 adoption gate without changing the candidate split or claiming the
still-open member-level, physical-device, visual, allocation, or performance
evidence.

Campaign 3 subtotal: 243 entries = 85 fresh-reference + 32 passive-review,
0 provider-pending, and 126 missing candidates.

## Campaign 4 — Online Configuration and Telemetry

| # | Module | Adoption category | Candidate split R/P/X/M | Gate |
| ---: | --- | --- | ---: | --- |
| 20 | Analytics | Provider/platform | 51/40/0/61 | Provider pending |
| 21 | Network | Provider/platform | 9/4/0/98 | Device pending |
| 22 | RemoteConfig | Provider/platform | 33/23/3/49 | Provider pending |

Adoption and tooling decisions:

- **Analytics:** supply `AnalyticsConfig`, a provider factory, installer, and
  GameFlow initialization. Keep vendor adapters optional and consent-aware.
  Local fake-provider work is ready; real provider/device behavior is pending.
- **Network:** `UnityNetworkConfig` is assigned in Persistent and composes the
  Unity adapter. A Game-owned gate separates technical snapshots from
  `OfflineCapable`, `OnlinePreferred`, and `OnlineRequired` access policy;
  startup and Persistent Application UI consume that gate without giving the
  package presentation ownership. The configured development endpoint returned
  HTTP 204 and current source compiles cleanly. Focused NUnit execution is
  pending because two Unity requests stalled in the global Performance Testing
  prebuild before executing any test; the Editor required a manual restart.
  Transport variability and target-device availability remain device-pending.
- **RemoteConfig:** supply defaults, config, provider source, variables, and a
  GameFlow refresh step. No permanent Runtime Debug page is justified. Three
  entries and Firebase refresh behavior remain provider/device-pending.

Campaign 4 subtotal: 371 entries = 93 fresh-reference + 67 passive-review,
3 provider-pending, and 208 missing candidates.

## Campaign 5 — Consent, Monetization, and Engagement

| # | Module | Adoption category | Candidate split R/P/X/M | Gate |
| ---: | --- | --- | ---: | --- |
| 23 | Advertising | Content-authoring | 90/169/83/394 | Provider pending |
| 24 | IAP | Content-authoring | 54/69/0/81 | Provider pending |
| 25 | LocalNotifications | Content-authoring | 69/62/0/73 | Device pending |
| 26 | Privacy | Provider/platform | 45/23/0/83 | Stable-release blocker |

Adoption and tooling decisions:

- **Advertising:** author provider-neutral placements/catalogs through
  Advertising Manager and use the Editor simulator before an optional SDK.
  Provider entries, AdMob compilation, and device behavior remain pending.
- **IAP:** author config/catalog data through IAP Manager and keep project-owned
  fulfillment behind a store adapter. Sandbox, store callbacks, recovery, and
  backend validation remain pending.
- **LocalNotifications:** supply mobile config and use the existing manager for
  schedules, payloads, and platform validation. Permission, delivery,
  reboot/timezone, tap, and device behavior remain pending.
- **Privacy:** author consent purposes/catalog through Privacy Manager and
  compose an explicit provider without hard vendor dependencies. The
  `com.unityarchitect.privacy.app-owned` package is a stable-release blocker;
  legal, provider, and device evidence also remains pending.

Campaign 5 subtotal: 1,295 entries = 258 fresh-reference + 323
passive-review + 83 provider-pending + 631 missing candidates.

## Campaign 6 — Diagnostics

| # | Module | Adoption category | Candidate split R/P/X/M | Gate |
| ---: | --- | --- | ---: | --- |
| 27 | Diagnostics | Configured system | 5/4/0/3 | Stable-release blocker |

Adoption and tooling decision:

- **Diagnostics:** supply `RuntimeDebugConfig`, compose the host, and add small
  Game-owned page providers. The default Inspector is sufficient and no Editor
  window is needed. The `com.unityarchitect.diagnostics` package blocks stable
  release; device usability, security, and performance remain pending.

Campaign 6 primary-module subtotal: 12 entries = 5 fresh-reference + 4
passive-review + 0 provider-pending + 3 missing candidates.

## Count Reconciliation

The 27 primary module rows contain 2,969 disjoint primary-owner entries:

| Scope | API entries | Fresh reference | Passive review | Provider pending | Missing |
| --- | ---: | ---: | ---: | ---: | ---: |
| 27 reusable modules | 2,969 | 958 | 596 | 86 | 1,329 |
| Core | 103 | 87 | 3 | 0 | 13 |
| Bootstrap | 27 | 19 | 0 | 0 | 8 |
| GameFlow | 162 | 116 | 25 | 0 | 21 |
| Application shell | 376 | 84 | 38 | 0 | 254 |
| **Inventory total** | **3,637** | **1,264** | **662** | **86** | **1,625** |

The four Foundation/application rows reconcile the inventory total but are not
additional reusable modules and do not change the 27-module campaign count.

## Campaign 1 Entry Gate

Current source and manifest evidence originally exposed two prerequisites
before the Settings feature could be a valid consumer proof:

1. **Reusable control foundation — complete:** Presentation now provides public
   Slider and Toggle contracts, separate UGUI adapters including the animated
   switch view, and Game-owned neutral
   prefab atoms without adding hard Localization, MVP, Audio, Haptics,
   UINavigation, or Game dependencies. Labeled Settings composites will nest
   the shared `LocalizedText.prefab`.
2. **Menu composition — complete:** the Menu scene owns one local scene service
   scope and one UI Navigation installer. Its Game-owned `MenuScreen.prefab`
   supplies the resident screen, lifecycle bridge, shared UI scope, localization
   scope, MVP participant, nested shared `LocalizedText.prefab`, and shared
   Settings ActionButton. Slice C replaced the title literal with the approved
   localization key and connected the button to popup navigation.

After those gates, Campaign 1 can build the Settings popup and verify the full
flow. These are slices inside the current Foundation **Phase 1A module
verification**, not the later Phase 1B module-attachment stage. The execution
order is:

1. Campaign 1 / Slice A — complete: reusable Slider and Toggle contracts,
   separate UGUI adapters, and Game-owned neutral prefab atoms;
2. Campaign 1 / Slice B — complete: Game-owned Menu UI Navigation, resident
   screen, UI scope, localization scope, and automatic same-root discovery;
3. Campaign 1 / Slice C — complete: Game-owned Addressable Settings popup,
   presenter/binder, persistence notification, localized shared-prefab content,
   and KeepAlive navigation integration;
4. Campaign 1 / Slice D — complete locally, device checkpoints deferred:
   semantic prefab organization and hierarchy,
   application-level UI input ownership, clear Settings value/status naming,
   remaining focused contract and lifecycle coverage, and a verified headless
   Play Mode pointer/KeepAlive flow. Generated Game runtime and test projects
   compile with 0 warnings and 0 errors, 22/22 focused Edit Mode cases pass,
   and the exact pointer-driven Play Mode case passes 1/1 against current
   source. Physical touch, visual quality, allocation, audio/haptic output,
   and target-device frame budget remain separate Slice D checkpoints.

Each slice needs its own exact-path Work Order and approval fingerprint. This
matrix does not authorize any of those mutations.

## Naming, Dependency, and Tooling Decision

The current inventory, package catalog, module README paths, and focused source
review do not justify a broad module or API rename. Naming remains part of each
owning real-task review; any compatibility or serialized migration must be a
separate exact change list.

The 37-package catalog currently has no dependency cycle. Preserve these
boundaries during the campaigns:

- Presentation base owns lifecycle and UI contracts only;
- UGUI is the current adapter, not a permanent hard requirement for every UI
  integration;
- Localization, MVP, Audio, Haptics, UINavigation, provider SDKs, and Game
  composition remain optional, one-way integrations;
- a new Editor or Runtime Debug surface is added only when it supports a
  recurring authoring or device workflow described above.

The only cross-campaign stable-package blockers found in this review are the
missing Diagnostics package and Privacy AppOwned package. Provider, sandbox,
store, legal, visual, performance, and device checkpoints remain explicit and
cannot be promoted by compilation or candidate mapping.
