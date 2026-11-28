# Foundation Distribution Plan

## Authority and outcome

Approved by the user on 2026-10-13: execute phases 0-6 sequentially without
repeated step approvals; validate each phase and commit completed phases.
The approval covers local tooling, packages, starter content, isolated consumer
projects and relevant Unity checks. It excludes remote publication, cloud writes,
credentials, destructive changes to user work and unrelated gameplay migration.
This task-specific approval supersedes repeated per-file approval requests for
this campaign only; it does not change the repository's general approval policy.

Deliver versioned reusable packages plus a thin copied starter owned by each
consumer game. Do not clone all source project content or make all SDKs mandatory.
Preserve public APIs, serialized identities and the existing source repository.

## Phases and gates

| Phase | Deliverable | Completion gate | State |
| --- | --- | --- | --- |
| 0 | Source/package ownership map | Assemblies inventoried; starter and asset boundary reviewed | Complete |
| 1 | Package dependency and export integrity | Missing edges, GUID/reference errors and collisions rejected | Complete (source/export gates) |
| 2 | Minimal module scaffold | Generated module compiles and exports in a consumer | Complete |
| 3 | Foundation starter | Clean configuration; startup reaches entry in a new project | Complete (Editor host) |
| 4 | Optional module/provider adoption | Add capabilities without editing Foundation source | Complete (SDK setup remains external) |
| 5 | Consumer and upgrade proof | Custom game code survives package upgrade | Complete (Editor host) |
| 6 | Release workflow and enforcement | Reproducible artifacts, CI gates and operational documentation | Complete (local gates; remote CI not run) |

## Source evidence, 2026-10-13

The existing catalog has 37 definitions and no declared package cycles. This is
not compilation or consumer evidence. The new read-only assembly audit compares
actual mapped asmdefs with the transitive declared package graph, resolving
project assembly names and GUID references. External SDK resolution, asset GUID
closure and actual Unity startup remain separate gates.

Initial audit found 29 exported assembly references to the unmapped
`UnityArchitect.Platforms.Unity.EditorUi` assembly. One shared packaging omission
causes these repeated symptoms; do not patch each Editor implementation.

Unmapped non-test assemblies and disposition:

| Area | Distribution responsibility | Next action |
| --- | --- | --- |
| EditorUi | Shared Editor-only dependency | Package once; declare consumer edges |
| Input Editor | Input adoption workflow | Review and include owning package mapping |
| Resource Editor | Resource adoption workflow | Review and include owning package mapping |
| UGUI Presentation Editor | UGUI presentation authoring | Review and include owning package mapping |
| Authentication Domain/Unity | Optional identity capability | Separate readiness review; not starter mandatory |
| PlayerProgress Domain/Unity | Optional progress capability | Preserve unfinished cloud gates; not starter mandatory |
| Diagnostics Unity | Optional debug capability | Review Game-owned page/shell coupling before distribution |
| Privacy AppOwned | Optional provider | Catalog already records pending release requirement |
| Optimization Editor | Optional engineering tool | Not required for minimal startup |
| Automation Editor | Repository/consumer verification tool | Explicit opt-in; not a gameplay dependency |

Existing provider package boundaries for Firebase, MAX and AdMob are preserved.
Package tests are not assumed to be runtime dependencies. Unmapped test assemblies
are inventory, not automatically defects.

## Starter boundary

Required capability candidates: Core, Bootstrap, GameFlow, Scene, Resource and
Transition, plus logging/presentation dependencies actually used by startup.
Resolve the final closure from the starter consumer, not a blanket module list.

Copied project-owned content: composition, startup steps, bootstrap/persistent/
presentation/entry scenes, runtime/routing configs and minimal catalogs. Current
Game composition explicitly configures Debug and CoreInfrastructure installers.
CoreInfrastructure includes pooling and scheduling, while GameFlow depends on
Game-owned optional-service startup and failure handling. Copying those classes
wholesale would enlarge the minimal starter. Preserve their lifecycle contracts,
but select the starter composition explicitly during phase 3.

Existing Bootstrap, Persistent, Splash, Loading, NavigationLoading and Menu scenes
are source references, not approved copy-all content. ApplicationRoutingConfig
contains two routes and a route override; the new starter must own its own entry
route and must not inherit the gameplay route. Text-YAML asset references in
currently mapped package content have no detected project-owned closure gaps.
This scan does not establish binary/external asset or scene readiness.

The bounded path scan found Game paths in authoring defaults and tests, not proof
of a forbidden runtime dependency. Authentication loads UnityPlayerAccountSettings
through Resources and needs explicit provider setup; keep it optional.

Exclude gameplay/mission/economy content, saved player data, cloud project links,
advertising identifiers, credentials, caches and personal paths. The current
project manifest includes optional SDKs and local Firebase archives; it is not a
safe starter manifest. Generate an explicit pinned consumer manifest.

## Resume

Phase 1 adds the Editor-only `com.unityarchitect.editor-ui` package, explicit
dependencies in 27 authoring packages, and restores Input, Resource and UGUI
Presentation Editor mappings. Changed package definitions have a new beta version;
unchanged package minimum-compatible dependency versions are preserved. Source
runtime code, asmdefs, scenes, serialized identities and SDK versions are unchanged.

Validation on 2026-10-13:

- 52 packaging tests pass, including missing mapping/edge, GUID assembly reference,
  YAML asset gap and external-SDK evidence-boundary cases.
- Catalog: 38 definitions, zero declared cycles/errors; two existing pending packages.
- Source-to-package audit: no missing assembly edges or project YAML asset gaps.
- Isolated export: 38 packages verified against source; 1,142 unique exported GUIDs,
  no missing metadata. The temporary workspace was removed after verification.
- Exact-path authoring checks pass. No live package output was replaced.

Use
`python -B Tools/UnityArchitect.Packaging/audit_package_boundaries.py` for fresh
assembly evidence and `verify_package_exports.py` for isolated full export checks.
The PowerShell export/bump/catalog entry points now require the source audit.
Direct Python export remains a documented low-level operation requiring preflight.
Phase 2 provides `scaffold_module.py`: preview by default, no-overwrite creation,
optional Unity/Editor/test/provider boundaries, deterministic unique metadata and
an export definition. It intentionally generates no business C# or empty service
registration. Five focused tests cover structure, names, identities and safe writes.
The concrete DistributionProbe counter is a verification fixture, not a mandatory
starter capability. The generated package compiled in a clean Unity 6000.3.12f1
consumer and its Play Mode consumer assertion passed (2026-10-13).

Phase 3 consumer authoring compiles and creates four scenes. First authoring run
exposed a scene-change asset-lifetime defect; descriptors are now persisted and
reacquired after switching scenes. A second clean consumer completed creation.
The initial Play Mode run passed the scaffold assertion; startup reached the final
assertion but the test incorrectly rejected ordinary SceneTiming informational
logs. Removed that overbroad assertion; Unity Test Runner still rejects error logs.
The corrected run finished 2026-10-13 13:28:51 UTC: 2/2 Play Mode tests passed,
zero skipped/inconclusive. It verifies Persistent/Presentation/Entry initialization,
active Entry, reveal completion and application shutdown through package APIs.
The starter uses seven packages; the test-only probe is an eighth package only
with `--proof`. Splash/loading is one covered startup presentation rather than
two redundant scenes. It is kept visible until the entry scene is prepared.
Device/visual and release-player behavior remain separate.
Keep the earlier PlayerProgress campaign separate.

Phase 4 adds preview-first managed package updates with hash checks, closed-Editor
guard, retained backups and rollback on failed manifest publication. No Game file
is replaced. External SDK conflicts fail rather than selecting a new version.
Save, Resource and Firebase Analytics adapter packages were added to the verified
consumer with their internal dependency closure. The same two Play Mode tests
passed after import. Firebase SDK/server setup remains intentionally absent; this
proves optional SDK-gated adoption does not break the starter, not Firebase calls.
The original production project and live local package exports are unchanged.

Phase 5 changes the consumer-owned transition policy and Entry presentation, then
upgrades the generated probe from beta.1 to beta.2 through the same managed update
tool. All 70 Game files remain byte-identical across the update; the retained
backup contains the previous package. The same two Play Mode tests pass after
Unity reimports the upgrade. This verifies additive package evolution with copied
Game customization, not arbitrary breaking API migrations or genre replacement.

Phase 6 supplies an allowlisted, hash-verified ZIP exporter and a starter Git ignore
file. PR checks add actual package-source boundary and isolated-export validation
after the existing tool tests/catalog checks. Normal starter authoring (without
the probe) completed with Unity exit code 0. The locally exported beta ZIP has
461 files and SHA-256
`c154928802e4371527f3a8e31b27082a25c71d8ea1111440b5d5c0bbe194e751`.
All 70 packaging tests pass, and all 38 isolated exports preserve 1,142 unique
GUIDs. The initial source check failed the documentation-input freshness gate:
the existing architecture manifest predated authored C# source. A fresh Unity
export, API inventory/candidate regeneration and documentation export resolved
the drift. Full documentation check passes for 55 pages and 4,951 API entries;
candidate references remain navigation, not behavioral certification. Source CI
has not run remotely. Generated binaries and incidental font/lockfile changes
from validation were restored, not included in the release changes.

The available verification Editor was Unity 6000.3.12f1. The distributed ZIP
records that tested version. The source repository's 6000.3.25f1 pin is preserved;
this campaign does not establish execution on that newer patch. A future starter
created by the tool copies the source pin and must pass its own Unity host gate
before being advertised as verified on that patch.

Mobile builds, touch/visual inspection, AOT, provider SDK/backend operations and
device frame-time measurements remain separate release gates. This artifact is
an Editor-verified Foundation beta, not a claim that every optional module or
mobile platform is production-certified. No remote publication is authorized.

## Approved hardening follow-up

The user approved the follow-up review: strengthen update/recovery, cross-machine
use and starter release evidence without redesigning runtime or packaging new
Authentication/PlayerProgress/Diagnostics modules. Continue within the existing
campaign authority; preserve unrelated live Editor settings changes.

- Implemented: full resulting embedded graph check, downgrade/cycle rejection,
  durable package-update journal, OS operation lock and explicit `--recover`.
  Focused tests cover hard process exit, interrupted file publication, later
  user edits, and concurrent calls. UPM lockfile is included in recovery evidence.
- Implemented: byte-preserving package Git attributes, a real autocrlf clone/update
  test, an explicit three-file Game config list, and a starter-owned Unity
  6000.3.12f1 pin. This supersedes the source-pin copying described above.
- Implemented and Unity-verified: scene authoring rollback on ordinary
  exceptions, checked scene saves, fresh Addressables preflight and retry proof.
  This is not a crash-recovery mechanism for killed Editor processes.
- Implemented and workflow-verified: exact-content release validation
  in a copied Unity consumer, snapshot-bound NUnit evidence and stale-proof export
  rejection. The verified beta.2 artifact replaces the earlier permissive release gate.
- Deferred: breaking API/serialized migrations, independent pending-module adoption,
  player/device/provider evidence and remote publication remain separate gates.

Follow-up results on 2026-10-13:

- 83 packaging tests pass, including the real Git clone and subprocess hard-exit
  workflows. Source checks pass; authoring and diff hygiene pass.
- Unity recovery proof injected two creation failures, verified cleanup, then
  created the starter successfully (exit 0). Its first launch failed at local UPM
  connection, before authoring; retry completed. No user Editor was restarted.
- Normal starter authoring exits 0. The first isolated release-test compilation
  found an ambiguous NUnit/Unity Property attribute in the new test fixture;
  qualification fixed it. The current copied-release run passes exactly 1/1
  startup/shutdown test, with identical pre/post content and exact Editor version.
- Verified content fingerprint:
  `1aca63a23bbc0d8df3a728e7315aea37918fa8da15e08479537656e93958974c`.
- Beta.2 ZIP: 463 files, SHA-256
  `e60fa12f844899ac4d3f12eb73906be9fe27c3b9a567f2d34f39d45e4ae9f9d1`.
  The ZIP includes verification evidence and a per-file archive hash manifest;
  decompressed bytes were checked against that manifest. The earlier beta remains
  available but is superseded. No provider, mobile or breaking-migration gate is
  closed by these results.
