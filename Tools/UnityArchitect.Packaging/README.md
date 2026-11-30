# Unity Architect Packaging Tools

These tools keep the Core project authoritative for package source, versions,
and exports. Inspection commands are read-only. Starter creation and managed
updates write only their explicit consumer target; reusable fixes always return
to the Core source before another beta is exported.

## Create and distribute a Foundation starter

```powershell
python -B Tools/UnityArchitect.Packaging/create_foundation_starter.py <new-project-path>
# Review the selection, then repeat with --apply.
```

The new path must not exist and must be outside this repository. The default
closure contains Core, Editor UI, Bootstrap, GameFlow, Scene, Logging and
Transition. Packages are embedded: the consumer does not require this checkout
or its local Build directory. Unity Registry/Git dependencies require network
access on first import. Open with the pinned Unity version, run
**Tools > Foundation > Create Starter Scenes**, then play Bootstrap.
Game owns its composition, config, scenes and presentation; packages own reusable
implementation. No production cloud link, saved progress or provider SDK is copied.

To add or upgrade capabilities, close the consumer Editor and run:

```powershell
python -B Tools/UnityArchitect.Packaging/update_foundation_packages.py <project-path> --package save
# Review the dependency closure, then repeat with --apply.
```

The updater rejects locally modified packages, keeps a transaction backup,
preserves Game files and rolls back failed file publication. Reopen Unity and
validate affected workflows. External provider SDK setup and credentials remain
explicit; installing an adapter does not activate its service.

For local player progress, select `--package player-progress`. This adds the
PlayerProgress domain and its Save dependency. Configure Save and the profile
session in the consumer, then register feature-owned typed sections before
opening a profile. Authentication and cloud transports remain separate. Backups preserve
package folders, manifest and release record together; restore only with Unity
closed. Breaking API changes need a separate consumer migration, not blind update.

Updates validate the complete resulting embedded dependency graph, including
packages outside the selected closure, and reject downgrade or dependency cycles.
An OS-held lock prevents concurrent updater/recovery processes. Before moving
packages, the updater records durable intent plus original manifest, release
record and UPM lockfile under the transaction backup. If the process is interrupted,
another update is blocked until recovery:

```powershell
python -B Tools/UnityArchitect.Packaging/update_foundation_packages.py <project-path> --recover
```

Keep Unity closed until recovery completes. Recovery preflights all affected
content and refuses post-interruption user edits. Replaced content is retained
inside the backup, not deleted. This handles tested process interruption and
ordinary write failures; hardware/filesystem corruption is not guaranteed
recoverable. Keep normal version-control/backups. The starter `.gitattributes`
preserves managed package bytes across Git checkouts, including Windows autocrlf.

After authoring, close Unity and validate the exact release content in a new
isolated consumer. The starter owns its tested Unity patch in
`Starter/ProjectSettings/ProjectVersion.txt`; it does not inherit an unverified
patch when the source game's Editor version changes.

```powershell
python -B Tools/UnityArchitect.Packaging/verify_starter_release.py <project-path> --unity <unity-executable> --workspace <new-validation-project>
```

This runs startup/shutdown against a copy of the allowlisted release files and
checks the exact Editor version, test count and content hash. It retains the
isolated project and logs for inspection. A changed file invalidates the proof.
The verification report is not a cryptographic signature or player/device proof.
Then export an artifact:

```powershell
python -B Tools/UnityArchitect.Packaging/export_starter_archive.py <project-path> <new-output.zip>
```

The ZIP contains an explicit content allowlist, pinned dependencies and a
`TemplateManifest.json` of content hashes. It excludes caches and backup folders,
rejects cloud-linked/proof projects and altered package contents, and refuses
existing output files. Identical input bytes produce identical ZIP bytes;
independent Unity scene authoring may assign new GUIDs and is not byte-identical.
Extract into a new directory, keep `.meta` files, open Bootstrap and customize
Game content. Commit Assets, embedded Packages and ProjectSettings in the new
game's own repository; the supplied `.gitignore` excludes machine-generated data.

Use `--proof` only for an isolated test project. It includes an explicit probe
package and two Play Mode tests. `verify_consumer_upgrade.py` upgrades that probe
from beta.1 to beta.2 and checks Game hashes; rerun the same Unity tests afterward.
Never distribute a proof project as the starter. The campaign evidence and
remaining mobile/provider gates are in `Documentation/History/FoundationDistributionPlan.md`.

PR source checks run tool tests, catalog, source dependency audit and isolated
export verification. Unity consumer startup/upgrade tests remain a separate
licensed-host gate; source CI does not claim device, rendering or AOT coverage.

## Create a module boundary

```powershell
python -B Tools/UnityArchitect.Packaging/scaffold_module.py Inventory --unity --editor --tests
# Inspect the preview, then repeat with --apply to create the selected files.
```

The default is Domain only. Optional parts are explicit; `--provider Example`
requires `--unity` and creates a provider boundary without installing an SDK.
Creation refuses every existing target before writing. Add real behavior and
declare its dependencies before publishing. No Manager, interface, service stub,
configuration, startup registration or Diagnostics page is generated automatically.
The concrete counter under `Proof` is a consumer test fixture, not product code.

The PowerShell `validate-catalog`, `export` and `bump-beta` commands additionally
run `audit_package_boundaries.py`. It checks actual exported assembly references
against declared transitive package dependencies and project-owned text-YAML
asset references. It rejects missing source mappings instead of relying only on
the declared catalog graph. SDK/binary asset resolution and Unity compilation
remain consumer gates. Direct Python export is a low-level operation; run the
audit separately before using it in a batch.

The shared `editor-ui` package supplies Editor-only controls. Current authoring
package revisions declare that dependency explicitly, including the restored
Input, Resource and UGUI Presentation Editor mappings. No runtime composition
changes are required by this packaging correction.

Run `python -B Tools/UnityArchitect.Packaging/verify_package_exports.py` to stage
all packages in a temporary workspace, verify copied/generated bytes and check
metadata coverage and GUID uniqueness across outputs. It does not update the
normal package output or interrupt projects consuming that output. It does not
compile Unity assemblies or run starter scenes.

Run commands from the repository root with PowerShell:

```powershell
.\Tools\UnityArchitect.Packaging\package.ps1 validate-catalog
.\Tools\UnityArchitect.Packaging\package.ps1 export core
.\Tools\UnityArchitect.Packaging\package.ps1 verify core
.\Tools\UnityArchitect.Packaging\package.ps1 bump-beta core `
  -ExpectedVersion 0.1.0-beta.7
.\Tools\UnityArchitect.Packaging\package.ps1 inspect-consumer core `
  -Project "C:\Projects\Puzzle Foundation"
.\Tools\UnityArchitect.Packaging\package.ps1 export bootstrap
.\Tools\UnityArchitect.Packaging\package.ps1 verify bootstrap
.\Tools\UnityArchitect.Packaging\package.ps1 inspect-consumer bootstrap `
  -Project "C:\Projects\Puzzle Foundation"
.\Tools\UnityArchitect.Packaging\package.ps1 export scene
.\Tools\UnityArchitect.Packaging\package.ps1 verify scene
.\Tools\UnityArchitect.Packaging\package.ps1 inspect-consumer scene `
  -Project "C:\Projects\Puzzle Foundation"
.\Tools\UnityArchitect.Packaging\package.ps1 export gameflow
.\Tools\UnityArchitect.Packaging\package.ps1 verify gameflow
.\Tools\UnityArchitect.Packaging\package.ps1 inspect-consumer gameflow `
  -Project "C:\Projects\Puzzle Foundation"
.\Tools\UnityArchitect.Packaging\package.ps1 export mvp
.\Tools\UnityArchitect.Packaging\package.ps1 verify mvp
.\Tools\UnityArchitect.Packaging\package.ps1 inspect-consumer mvp `
  -Project "C:\Projects\Puzzle Foundation"
.\Tools\UnityArchitect.Packaging\package.ps1 export logging
.\Tools\UnityArchitect.Packaging\package.ps1 verify logging
.\Tools\UnityArchitect.Packaging\package.ps1 inspect-consumer logging `
  -Project "C:\Projects\Puzzle Foundation"
.\Tools\UnityArchitect.Packaging\package.ps1 export threading
.\Tools\UnityArchitect.Packaging\package.ps1 verify threading
.\Tools\UnityArchitect.Packaging\package.ps1 inspect-consumer threading `
  -Project "C:\Projects\Puzzle Foundation"
.\Tools\UnityArchitect.Packaging\package.ps1 export resource
.\Tools\UnityArchitect.Packaging\package.ps1 verify resource
.\Tools\UnityArchitect.Packaging\package.ps1 inspect-consumer resource `
  -Project "C:\Projects\Puzzle Foundation"
.\Tools\UnityArchitect.Packaging\package.ps1 export presentation
.\Tools\UnityArchitect.Packaging\package.ps1 verify presentation
.\Tools\UnityArchitect.Packaging\package.ps1 export presentation-ugui
.\Tools\UnityArchitect.Packaging\package.ps1 verify presentation-ugui
.\Tools\UnityArchitect.Packaging\package.ps1 export presentation-localization-ugui
.\Tools\UnityArchitect.Packaging\package.ps1 verify presentation-localization-ugui
.\Tools\UnityArchitect.Packaging\package.ps1 export presentation-mvp
.\Tools\UnityArchitect.Packaging\package.ps1 verify presentation-mvp
.\Tools\UnityArchitect.Packaging\package.ps1 export uinavigation
.\Tools\UnityArchitect.Packaging\package.ps1 verify uinavigation
.\Tools\UnityArchitect.Packaging\package.ps1 inspect-consumer uinavigation `
  -Project "C:\Projects\Puzzle Foundation"
.\Tools\UnityArchitect.Packaging\package.ps1 export transition
.\Tools\UnityArchitect.Packaging\package.ps1 verify transition
.\Tools\UnityArchitect.Packaging\package.ps1 inspect-consumer transition `
  -Project "C:\Projects\Puzzle Foundation"
.\Tools\UnityArchitect.Packaging\package.ps1 export lifecycle
.\Tools\UnityArchitect.Packaging\package.ps1 verify lifecycle
.\Tools\UnityArchitect.Packaging\package.ps1 inspect-consumer lifecycle `
  -Project "C:\Projects\Puzzle Foundation"
.\Tools\UnityArchitect.Packaging\package.ps1 export time
.\Tools\UnityArchitect.Packaging\package.ps1 verify time
.\Tools\UnityArchitect.Packaging\package.ps1 inspect-consumer time `
  -Project "C:\Projects\Puzzle Foundation"
.\Tools\UnityArchitect.Packaging\package.ps1 export events
.\Tools\UnityArchitect.Packaging\package.ps1 verify events
.\Tools\UnityArchitect.Packaging\package.ps1 inspect-consumer events `
  -Project "C:\Projects\Puzzle Foundation"
.\Tools\UnityArchitect.Packaging\package.ps1 export scheduling
.\Tools\UnityArchitect.Packaging\package.ps1 verify scheduling
.\Tools\UnityArchitect.Packaging\package.ps1 inspect-consumer scheduling `
  -Project "C:\Projects\Puzzle Foundation"
.\Tools\UnityArchitect.Packaging\package.ps1 export pooling
.\Tools\UnityArchitect.Packaging\package.ps1 verify pooling
.\Tools\UnityArchitect.Packaging\package.ps1 inspect-consumer pooling `
  -Project "C:\Projects\Puzzle Foundation"
.\Tools\UnityArchitect.Packaging\package.ps1 export save
.\Tools\UnityArchitect.Packaging\package.ps1 verify save
.\Tools\UnityArchitect.Packaging\package.ps1 inspect-consumer save `
  -Project "C:\Projects\Puzzle Foundation"
.\Tools\UnityArchitect.Packaging\package.ps1 export input
.\Tools\UnityArchitect.Packaging\package.ps1 verify input
.\Tools\UnityArchitect.Packaging\package.ps1 inspect-consumer input `
  -Project "C:\Projects\Puzzle Foundation"
.\Tools\UnityArchitect.Packaging\package.ps1 export haptics
.\Tools\UnityArchitect.Packaging\package.ps1 verify haptics
.\Tools\UnityArchitect.Packaging\package.ps1 inspect-consumer haptics `
  -Project "C:\Projects\Puzzle Foundation"
.\Tools\UnityArchitect.Packaging\package.ps1 export quality
.\Tools\UnityArchitect.Packaging\package.ps1 verify quality
.\Tools\UnityArchitect.Packaging\package.ps1 inspect-consumer quality `
  -Project "C:\Projects\Puzzle Foundation"
.\Tools\UnityArchitect.Packaging\package.ps1 export audio
.\Tools\UnityArchitect.Packaging\package.ps1 verify audio
.\Tools\UnityArchitect.Packaging\package.ps1 inspect-consumer audio `
  -Project "C:\Projects\Puzzle Foundation"
.\Tools\UnityArchitect.Packaging\package.ps1 export network
.\Tools\UnityArchitect.Packaging\package.ps1 verify network
.\Tools\UnityArchitect.Packaging\package.ps1 inspect-consumer network `
  -Project "C:\Projects\Puzzle Foundation"
.\Tools\UnityArchitect.Packaging\package.ps1 export localization
.\Tools\UnityArchitect.Packaging\package.ps1 verify localization
.\Tools\UnityArchitect.Packaging\package.ps1 inspect-consumer localization `
  -Project "C:\Projects\Puzzle Foundation"
.\Tools\UnityArchitect.Packaging\package.ps1 export privacy
.\Tools\UnityArchitect.Packaging\package.ps1 verify privacy
.\Tools\UnityArchitect.Packaging\package.ps1 inspect-consumer privacy `
  -Project "C:\Projects\Puzzle Foundation"
.\Tools\UnityArchitect.Packaging\package.ps1 export advertising
.\Tools\UnityArchitect.Packaging\package.ps1 verify advertising
.\Tools\UnityArchitect.Packaging\package.ps1 inspect-consumer advertising `
  -Project "C:\Projects\Puzzle Foundation"
.\Tools\UnityArchitect.Packaging\package.ps1 export advertising-applovin-max
.\Tools\UnityArchitect.Packaging\package.ps1 verify advertising-applovin-max
.\Tools\UnityArchitect.Packaging\package.ps1 inspect-consumer advertising-applovin-max `
  -Project "C:\Projects\Puzzle Foundation"
.\Tools\UnityArchitect.Packaging\package.ps1 export advertising-admob
.\Tools\UnityArchitect.Packaging\package.ps1 verify advertising-admob
.\Tools\UnityArchitect.Packaging\package.ps1 inspect-consumer advertising-admob `
  -Project "C:\Projects\Puzzle Foundation"
```

`export` transactionally replaces only the configured package output, supports
explicit Runtime/Editor content mappings and package-root files, owns
deterministic `.meta` files for generated content, and then verifies every
generated and copied file. Mappings may target nested package directories;
source `.meta` files own mapped directories, while shared parent folders receive
deterministic generated `.meta` files. Multiple mappings may merge into the same
package directory only when they produce at most one assembly definition there,
and export fails before writing output if mapped files collide or multiple
`.asmdef` files would share one directory. On Windows, staging output inherits
the `UnityArchitectPackages` directory permissions recursively before publish,
so an already-open local UPM consumer can continue reading `package.json`; a
permission-normalization failure blocks publish instead of exposing an
unreadable package. `verify` is
read-only. A mapping may declare exact `excludedFiles` when operational
metadata is stored beside its assembly owner but exported separately through
`rootFiles`; every excluded source path must exist. `bump-beta` requires the exact
current version, updates `0.1.0-beta.N` to the next beta, and exports it; a stale
expected version fails without changing files. `inspect-consumer` reads the
Unity version, manifest, lockfile, local package, all package assemblies,
package/consumer `AGENTS.md` hashes, and relevant project logs without writing
the consumer. It also compares compiled DLL timestamps with the latest source
inside each assembly boundary so a new local package version cannot appear
healthy while Unity still has an older assembly loaded. Its report
distinguishes an Editor assembly still awaiting
compilation from instructions that remain missing or mismatched after the
Editor assembly compiled, and reports whether the one-time backup exists.

`validate-catalog` validates every package definition as one release graph. It
rejects duplicate package identities or output directories, unknown internal
dependencies, cycles, future internal dependency versions, Unity target drift,
and invalid documentation or root-file mappings. The catalog policy treats a
lower internal dependency version as the package's declared minimum-compatible
contract, not as an automatic request to bump that dependency. Compatibility
with that minimum remains a release-test obligation. Packages listed as
pending in `catalog-policy.json` must receive definitions before a stable
release, but do not make the current beta catalog invalid.

Mapped package content may include C# and assembly definitions, prefabs,
Markdown, and UI Toolkit `.uxml`/`.uss` assets. Every Unity asset must keep its
source `.meta` file so GUID references remain stable after local UPM export.

Package definitions own their Runtime/Editor mappings, documentation templates,
UPM package dependencies, project-level consumer requirements, and any
`package-requirements.json` copied to the package root. Only
dependencies that Unity supports in a package manifest are emitted to
`package.json`. Bootstrap records its pinned UniTask Git dependency as a
consumer requirement because Unity requires Git dependencies to be declared by
the consuming project's `Packages/manifest.json`.

Git consumer dependencies keep two separate URLs: `releasePageUrl` is the
human-facing repository or Releases page, while `installIdentifier` is the UPM
Git URL. Prefer an immutable, human-readable release tag such as `#2.5.11` in
the install identifier. Use a commit SHA only when the provider has no trusted
immutable release tag, and never export a beta package against an unpinned
branch or repository HEAD without an explicit product decision. EDM4U is the
approved exception: its official `?path=upm` URL stays clean in the consumer
manifest, `recommendedVersion` is a validated minimum, and Unity records the
resolved revision in `packages-lock.json`. Existing SHA-pinned dependencies
migrate when their owning package next receives a beta version; do not cascade
unrelated package exports solely for display cleanup.

`scene` exports the engine-independent contracts, Unity Addressables adapter,
scene-scoped services, catalog assets, and Editor authoring workflow as one
adoption unit while preserving their separate assembly boundaries. Scene
lifecycle participants use the Core contract, so the package does not require
MVP; `ViewRoot` participates automatically when MVP is also installed.

`gameflow` exports its Runtime and Editor pipeline authoring together. It
depends directly on Core, Bootstrap, and Scene, and adds a reusable installer
that validates and registers the selected pipeline while requiring the runtime
runner. Project-specific steps, services, and failure handlers remain outside
the package.

`mvp` exports its Runtime and focused `ViewRoot` Editor inspector together. It
depends only on Core and keeps Scene integration optional through the shared
scope lifecycle participant contract; it has no external package requirement
or package-owned configuration asset.

`logging` exports its engine-independent contract, Unity console adapter, and
focused `LogConfig` Editor tooling together. It depends only on Core and has no
external package requirement. The parameterless `UnityLoggingModule` is the
zero-configuration path; a `LogConfig` asset optionally adds data-driven level
filtering, presets, prefixes, and non-blocking release-build validation.

`threading` exports its engine-independent main-thread dispatch contract and
bounded Unity PlayerLoop implementation together. It depends on Core and
Logging, and declares pinned UniTask as a consumer requirement because Git
dependencies cannot be resolved transitively. Its default module path needs no
asset or Editor tool; custom immutable queue and frame-budget options remain a
code-level, measurement-driven choice.

`resource` exports its engine-independent ownership contracts and Unity
Addressables adapter together. It depends on Core, Threading, and Addressables,
and declares pinned UniTask as a consumer requirement. Generic authoring stays
in Addressables Groups and Analyze; feature-specific tools remain responsible
for stable addresses and cross-asset validation.

`presentation` exports engine-independent UI contracts and the shared
`UnityUIScope` lifecycle coordinator without a concrete rendering technology.
It depends only on Core and remains independent of UI Navigation, Localization,
MVP, Audio, Haptics, and Game composition. Its text-content contract lets
controls delegate literal copy without knowing the renderer or localization
owner.

`presentation-ugui` exports the current ActionButton, motion, sensory-feedback,
text-content, loading, and safe-area adapters plus their focused Editor tests.
It depends on Presentation, Core, and Unity UI. Future rendering adapters remain
separate packages over the same Presentation contracts.

`presentation-localization-ugui` exports the optional TextMeshPro localization
binding, searchable Inspector, and UI-scope participant tests. It depends on
Presentation and Localization in one direction; Presentation remains unaware
of Localization, and UI roots require no manual participant registration.

`presentation-mvp` exports the optional adapter that lets the nearest
`UnityUIScope` drive one colocated MVP `ViewRoot`. It depends on Presentation
and MVP in one direction; both base packages stay independent, and non-MVP UI
objects receive no additional component or registration surface.

`uinavigation` exports its Domain, Unity Runtime, and focused catalog/popup
Editor authoring together. It depends directly on Core, Presentation, Scene,
Resource, Addressables, and Unity UI, while pinned UniTask remains a consumer
requirement. It uses the base Presentation scope lifecycle without requiring
the Presentation UGUI, MVP, or Presentation MVP packages. MVP authoring detects
those optional packages and adds the scope adapter only for an MVP popup.
Popup creation and registration are transactional; runtime ownership remains
scene-scoped and rollback-safe.

`transition` exports its persistent Unity Runtime and focused Setup Inspector
together. It depends directly on Core and Unity UI but not on a particular
Bootstrap, Animator, or Spine implementation, while pinned UniTask remains a
consumer requirement. Setup creates only missing config, visual-driver, blocker,
and overlay objects; runtime composition validates first-frame coverage plus
real input blocking before startup continues.

`lifecycle` exports its Unity Runtime callback service and host driver together.
It depends directly on Core, Unity Bootstrap, Logging, and Threading, has no
external package requirement, and needs no configuration asset or Editor tool.
Module-owned composition validation resolves the service during application
construction so fresh consumers receive the driver without hidden
project-specific registration.

`time` exports its engine-independent wall/monotonic clock and Unity game clock
together. It depends directly on Core and Lifecycle, has no external package
requirement, and needs no configuration asset or Editor tool. Pause ownership
is handle-based and nested; optional Runtime Debug controls remain project-owned
because they depend on the consuming game's debug shell.

`events` exports its engine-independent synchronous event bus as one
runtime-only assembly. It depends only on Core, has no external package
requirement, and needs no configuration asset or Editor tool. Subscriptions are
scope-owned; optional runtime counters remain project-owned so normal dispatch
does not retain or record generic payloads.

`scheduling` exports its engine-independent scheduling contracts and Unity
update-thread implementation together. It depends directly on Core, Logging,
Lifecycle, and Time, has no external package requirement, and needs no package
Editor tool. The default module is zero-configuration; optional scoped
installers and budget fields remain owned by the consuming project.

`pooling` exports its engine-independent object pool and ownership-safe Unity
GameObject pool together. It depends directly on Core, Bootstrap, Threading,
Resource, and Scene, while pinned UniTask remains a consumer requirement.
Application composition uses the module; scene composition uses one explicit
scene-scoped helper that registers lifecycle cleanup. Generic Addressables
authoring remains in Unity's existing tools, so no package Editor window is
added.

`save` exports its engine-independent save and migration contracts, Unity JSON
and atomic file-storage adapters, and focused Save Manager together. It depends
only on Core and has no external package requirement. Save Manager owns the
path-selectable `SaveConfig` creation and development-file workflow; payload
schema, migration registration, shutdown flush, and any real data-protection
provider remain explicit responsibilities of the consuming project.

`input` exports its engine-independent maps, typed actions, reference-counted
ownership and suspension together with an isolated Unity Input System adapter.
It depends directly on Core and Input System `1.19.0`; its root requirements
manifest lets Package Setup report the Registry dependency after import. Input
Actions authoring stays in Unity's existing editor, while action assets,
bindings, rebinding persistence, and character movement remain project-owned.

`haptics` exports semantic feedback contracts, enable/rate-limit policy, and a
main-thread-safe Unity vibration provider together. It depends directly on Core
and Threading, while pinned UniTask remains a consumer requirement. Application
composition uses the two declared modules; scene scopes use the focused
`AddUnityHaptics` extension so Domain services are registered exactly once. The
default Inspector is sufficient for the two-field config, and physical output
remains an Android/iOS device-validation responsibility.

`quality` exports stable preset contracts, Unity quality-level/frame-rate
application, and a focused config Inspector together. It depends directly on
Core and Threading, while pinned UniTask remains a consumer requirement.
Application composition uses the two declared modules; scene scopes use
`AddUnityQuality` so Domain services are registered exactly once. The Inspector
selects level names from current Project Settings, while platform stripping,
visible change cost, frame pacing, and thermal behavior remain device-build
validation responsibilities.

`audio` exports engine-independent playback contracts, lifecycle-safe Unity
music/SFX ownership, pooled sources, and focused Addressables authoring. It
depends directly on Core, Resource, Threading, Lifecycle, and Addressables,
while pinned UniTask remains a consumer requirement. Music and SFX have
separate option types; Audio Manager registers one clip or recursively scans a
folder with previewed existing-entry policies and stable relative addresses.
`AudioAddress` fields select valid entries instead of typing addresses.

`network` exports engine-independent local-interface, retry, connectivity probe,
and monitor contracts with a lifecycle-aware UnityWebRequest adapter plus a
focused mode-aware config Inspector. It depends directly on Core, Lifecycle,
Threading, and UnityWebRequest; Threading continues to own its pinned UniTask
consumer requirement. A stable `UnityNetworkModule(config)` registration can
select Disabled, Local Interface, or Backend Connectivity without changing
composition code. Loading, popup, global notification, backend endpoint values,
and online-feature policy remain owned by the consuming game; Disabled mode
registers no observer or monitor and generates no probe traffic.

`localization` exports immutable localization tables, config-driven runtime
composition, and the Localization Manager. The Editor workflow owns locale and
key authoring, reviewed CSV exchange, and optional preview-first Google Cloud
translation. Google credentials are session/environment input only; runtime
localization has no network or external consumer dependency.

Core exports its Package Management Editor workflow beside the agent-instruction
installer. Unity Registry dependencies declared in a package manifest resolve
through UPM normally. Git and local requirements that cannot be transitive are
described by a module's root `package-requirements.json`, allowing Core to
detect them after import and present the explicit setup workflow.
Schema-2 requirement manifests may also declare HTTPS scoped registries.
Package Setup previews and confirms the exact registry mutation, merges scopes
by URL without losing existing entries, waits for UPM resolution, and then
resumes its persisted exact-version install queue. Online checks report newer
compatible versions, but only a provider package update changes the validated
recommended SDK version.

Identical unpinned Git requirements are also shared by package name and exact
URL. Package Setup selects their highest stable `recommendedVersion` as the
minimum, writes the unchanged Git URL to the consumer manifest, and accepts an
installed stable package version equal to or higher than that minimum. It does
not query Git for updates; Unity owns the resolved commit in
`packages-lock.json`.

For `LocalArchive` requirements, Package Setup can import declared `.tgz`
files from a downloaded vendor SDK folder. Discovery runs only after an
explicit folder selection, validates the package name and exact recommended
version stored in each archive, previews the copy plan, never overwrites an
existing archive, and rolls back a partial multi-file copy. It does not
download SDKs, accept credentials, or install packages silently.

Core beta packages include a canonical `AGENTS.md` and an Editor-only installer.
After Unity imports and compiles the package, the installer creates or replaces
the consumer project's root `AGENTS.md`. When the root file differs from the
last synchronized copy (local edits), it is backed up first:
`AGENTS.md.pre-unityarchitect` the first time, then a timestamped
`AGENTS.md.<UTC>.bak`, with a warning in the Console. The last synchronized hash
is kept in `Library`, so a fresh clone backs up the existing file once. A root
`CLAUDE.md` that loads `AGENTS.md` is created when missing and never
overwritten.
Only the Core package owns this root instruction contract. Optional module
packages must not install competing root instructions.

The installer subscribes to Unity Package Manager's registered-packages event
and performs a bounded retry when registration is still settling. If automatic
synchronization cannot finish, use `Tools > Unity Architect > Synchronize Agent
Instructions` in the consumer Editor and inspect the actionable Console error.

The wrapper uses `UNITY_ARCHITECT_PYTHON` when set, then a working `python` or
`py -3`, then Codex's bundled Python runtime when available. It never stores a
user-specific executable path in repository configuration.

Run tool tests with:

```powershell
$python = $env:UNITY_ARCHITECT_PYTHON
& $python -m unittest discover `
  -s Tools\UnityArchitect.Packaging\tests `
  -p "test_*.py" -v
```
