# Unity Architect Packaging Tools

These tools keep the Core project authoritative for package source, versions,
and exports. Inspection commands are read-only. Starter creation and managed
updates write only their explicit consumer target; reusable fixes always return
to the Core source before another beta is exported.

## Contents

- [Bundles over git (what games install)](#bundles-over-git-what-games-install)
- [Local package registry](#local-package-registry)
- [Create and distribute a Foundation starter](#create-and-distribute-a-foundation-starter)
- [Create a module boundary](#create-a-module-boundary)
- [Export, verify and inspect packages](#export-verify-and-inspect-packages)
- [Package definitions and consumer requirements](#package-definitions-and-consumer-requirements)
- [Package notes](#package-notes)
- [Package Setup (Core)](#package-setup-core)
- [Wrapper and tests](#wrapper-and-tests)

## Bundles over git (what games install)

Games install a few bundles from git. The repository is public, so any machine can install them without signing in:

| Bundle | Parts (definitions in `packages/`) |
|---|---|
| `com.unityarchitect.core` | Every module and the shell |
| `com.unityarchitect.levelbase` | The level-base template (defined on `template/level-base`) |
| `com.unityarchitect.applovin-max` | `advertising-applovin-max` |
| `com.unityarchitect.admob` | `advertising-admob` |
| `com.unityarchitect.firebase` | `firebase-integration`, `analytics-firebase`, `remote-config-firebase` |
| `com.unityarchitect.adjust` | `adjust` |

A bundle (`bundles/<key>.json`) lists its parts. Each part goes into its own PascalCase folder, dependencies between
parts of one bundle are dropped, and a part that needs another bundle's part requires that bundle in the bundle's
`dependencies`. A part belongs to exactly one bundle.

Releases live on the `upm` branch, checked out as a worktree next to the repository:

```powershell
git worktree add --orphan -b upm ..\game-architecture-upm                     # once
python -B Tools/UnityArchitect.Packaging/bundle_packages.py bump core --expected-version 1.0.0-beta.1
python -B Tools/UnityArchitect.Packaging/bundle_packages.py release core --worktree ..\game-architecture-upm
git -C ..\game-architecture-upm push origin upm --tags                         # publishing is a manual step
python -B Tools/UnityArchitect.Packaging/bundle_packages.py manifest core levelbase applovin-max firebase
```

### Releasing

1. Commit the change and its bundle changelog entry (`templates/<bundle>-bundle-CHANGELOG.md`, newest under
   `{{VERSION}}`).
2. `bump <bundle> --expected-version <current version>`: the flag is the version the bundle has now, not the new one.
   Commit `bundles/<bundle>.json` as `-chore: <bundle> bundle <new version>`.
3. `release` copies files from the working tree, uncommitted edits included. Before it, `git status` must show no
   change inside the bundle's parts; stash or leave out other work, then read the release commit's file list.
4. Push `main` (or the template branch), then `upm` and the new tag, only when asked.
5. Update each game's `Packages/manifest.json` and `packages-lock.json` (tag and hash), run its tests, commit.

`release` exports the bundle, commits it on `upm` and tags it `upm/<bundle>/<version>`; it refuses a tag that exists,
so bump first. `manifest` prints the lines a game puts in `Packages/manifest.json`. Unity does not follow git
dependencies, so a game lists every bundle it uses, the core included, plus UniTask and the SDKs its providers need
(Firebase from `https://hiukka-hv.github.io/unityarchitect-sdk-catalog`).

A new project needs no manual setup: on the first editor load the core puts its Bootstrap scene first in Build
Settings, imports TMP Essential Resources and then syncs Addressables (`ShellProjectSetup`), and Play starts the
game. Each game still supplies its own Firebase files (`google-services.json`, `GoogleService-Info.plist`); without
them Firebase logs errors and the game runs on defaults.

When a game moves from the per-module packages to the bundles, open it once with the editor closed beforehand, or
the editor may drop Addressables entries and create a new URP Global Settings asset while the bundle is still
downloading. Discard those changes in `Assets/AddressableAssetsData/AssetGroups`, `ProjectSettings/GraphicsSettings.asset`
and the new `Assets/UniversalRenderPipelineGlobalSettings.asset` and `Assets/DefaultVolumeProfile.asset`, then reopen.
The build scene path changes from `Packages/com.unityarchitect.shell/` to `Packages/com.unityarchitect.core/`; keep that.

### Testing a game on an unreleased change

Run a game's tests on a core or template change before releasing it:

1. `python -B Tools/UnityArchitect.Packaging/bundle_packages.py export core` (or `levelbase`) writes the bundle to
   `Build/UnityArchitectPackages/Bundles/<package>` from the working tree, in about a minute.
2. In the game's `Packages/manifest.json`, point the package at it:
   `"com.unityarchitect.core": "file:../../game-architecture/Build/UnityArchitectPackages/Bundles/com.unityarchitect.core"`
   (relative to the game's `Packages` folder).
3. With the game's Editor open, run a `compile` through [Automation](../UnityArchitect.Automation/README.md); Unity
   resolves the package again. `packages-lock.json` then shows the package with `"source": "local"`.
4. Run the game's fixtures that `find_tests.py --since <ref> --also <game>` lists, with the game's `unity_automation.py`.
5. Put back `manifest.json` and `packages-lock.json` (`git checkout -- Packages/manifest.json Packages/packages-lock.json`)
   and compile once more, so the game is on its released tag again. Never commit the `file:` path.

## Local package registry

Legacy: the per-module packages were published to a Verdaccio registry on this machine (`http://127.0.0.1:4873`, scope
`com.unityarchitect`). Its data, config and publish token live in `~/.unityarchitect-registry`, outside the repository.

```powershell
npm install -g verdaccio@6                                        # once
python -B Tools/UnityArchitect.Packaging/registry.py start        # keep it running
python -B Tools/UnityArchitect.Packaging/registry.py login        # once: creates the local publish account
.\Tools\UnityArchitect.Packaging\package.ps1 export core          # then publish the exported version
python -B Tools/UnityArchitect.Packaging/registry.py publish core # or --all
python -B Tools/UnityArchitect.Packaging/registry.py status
```

A version already in the registry is skipped, never overwritten: bump the version to publish a change. A consumer
project adds the registry to `Packages/manifest.json`, then lists packages by version as usual:

```json
"scopedRegistries": [
  { "name": "Unity Architect (local)", "url": "http://127.0.0.1:4873", "scopes": ["com.unityarchitect"] }
]
```

The registry holds only the versions published to it, so every internal pin must name a version it has. When a
package's version goes up, run `python -B Tools/UnityArchitect.Packaging/align_dependencies.py` to preview and
`--apply` to pin every dependent to it; each package whose pins change gets the next beta, repeating until nothing
changes. Then export and publish them. `publish` refuses a package that pins a version the registry will not have.

UniTask stays a consumer dependency (a Git URL the project adds itself), because a registry package cannot depend on
a Git package. A package that uses a built-in Unity module (Audio, Physics, ...) declares `com.unity.modules.*`, so a
project with that module disabled still compiles.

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
Never distribute a proof project as the starter.

Two more proofs under `Proof` are run by hand; no script copies them. Copy the file
into a disposable starter's `Assets/Game/Editor` and run it with Unity's
`-executeMethod`:

- `Game.Foundation.Editor.StarterAuthoringRecoveryProof.Run`, in a starter without
  scenes: injects a failure at two creation stages, checks that rollback leaves a
  fresh project, then creates the starter.
- `Game.Foundation.Editor.ConsumerCustomizationProof.Apply`, in a starter with
  scenes: changes a project-owned transition setting and the entry label, so an
  upgrade run can check that consumer edits survive.

`Tools/UnityArchitect.Validation/check_source.py` runs the catalog check and the
tool tests. Unity consumer startup/upgrade tests remain a separate licensed-host
gate; source checks do not claim device, rendering or AOT coverage.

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

## Export, verify and inspect packages

The PowerShell wrapper takes a command and a package name from
`Tools/UnityArchitect.Packaging/packages` (for example `core`, `scene`, `save`,
`advertising-admob`). Run it from the repository root:

```powershell
.\Tools\UnityArchitect.Packaging\package.ps1 validate-catalog
.\Tools\UnityArchitect.Packaging\package.ps1 export core
.\Tools\UnityArchitect.Packaging\package.ps1 verify core
.\Tools\UnityArchitect.Packaging\package.ps1 bump-beta core -ExpectedVersion 0.1.0-beta.15
.\Tools\UnityArchitect.Packaging\package.ps1 inspect-consumer core `
  -Project "C:\Projects\MyGame"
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
`rootFiles`; every excluded source path must exist. `excludedDirectories` leaves
out whole folders of a mapping, with their `.meta`, such as `Tests`. A definition
may list `consumerAssets`: repository folders the consumer project imports itself
(such as `Assets/TextMesh Pro`); the boundary audit accepts asset references into
them, and the package README must say how to import them. A definition (or a bundle part) may list
`samples` (`displayName`, `description`, `path`): Package Manager samples a game imports with its Import button.
Each `path` is `Samples~/<Name>`, the `targetDirectory` of a mapping that copies the example folder there (with
its `.meta` files, so an imported sample keeps its GUIDs); the main mapping leaves that folder out with
`excludedDirectories`. A mapping into `Samples~` that no sample names is refused, and `Samples~` gets no `.meta`.
A mapping's `files` picks what it copies: `all` (default), `code` (`.cs`, `.asmdef`, `.asmref`, `.md` and
everything in an `Editor` folder) or `content` (the rest: scenes, prefabs, configs, art). Two mappings of one
source, `code` into the package and `content` into `Samples~/<Name>`, ship a part's scripts in the package and its
content as a sample a game moves into its own folder; `content` leaves out folder `.meta` files, so the sample's
folders get GUIDs of their own while every file keeps its GUID.
`bump-beta` requires the exact
current version, updates `0.1.0-beta.N` to the next beta, and exports it; a stale
expected version fails without changing files. `inspect-consumer` reads the
Unity version, manifest, lockfile, local package, all package assemblies and
relevant project logs without writing the consumer. It also compares compiled
DLL timestamps with the latest source inside each assembly boundary so a new
local package version cannot appear healthy while Unity still has an older
assembly loaded.

`validate-catalog` validates every package definition as one release graph. It
rejects duplicate package identities or output directories, unknown internal
dependencies, cycles, future internal dependency versions, Unity target drift,
and invalid documentation or root-file mappings. The catalog policy treats a
lower internal dependency version as the package's declared minimum-compatible
contract, not as an automatic request to bump that dependency. Compatibility
with that minimum remains a release-test obligation. Packages listed as
pending in `catalog-policy.json` must receive definitions before a stable
release, but do not make the current beta catalog invalid.

## Package definitions and consumer requirements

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

## Package notes

### `scene`

`scene` exports the engine-independent contracts, Unity Addressables adapter,
scene-scoped services, catalog assets, and Editor authoring workflow as one
adoption unit while preserving their separate assembly boundaries. Scene
lifecycle participants use the Core contract, so the package does not require
MVP; `ViewRoot` participates automatically when MVP is also installed.

### `gameflow`

`gameflow` exports its Runtime and Editor pipeline authoring together. It
depends directly on Core, Bootstrap, and Scene, and adds a reusable installer
that validates and registers the selected pipeline while requiring the runtime
runner. Project-specific steps, services, and failure handlers remain outside
the package.

### `mvp`

`mvp` exports its Runtime and focused `ViewRoot` Editor inspector together. It
depends only on Core and keeps Scene integration optional through the shared
scope lifecycle participant contract; it has no external package requirement
or package-owned configuration asset.

### `logging`

`logging` exports its engine-independent contract, Unity console adapter, and
focused `LogConfig` Editor tooling together. It depends only on Core and has no
external package requirement. The parameterless `UnityLoggingModule` is the
zero-configuration path; a `LogConfig` asset optionally adds data-driven level
filtering, presets, prefixes, and non-blocking release-build validation.

### `threading`

`threading` exports its engine-independent main-thread dispatch contract and
bounded Unity PlayerLoop implementation together. It depends on Core and
Logging, and declares pinned UniTask as a consumer requirement because Git
dependencies cannot be resolved transitively. Its default module path needs no
asset or Editor tool; custom immutable queue and frame-budget options remain a
code-level, measurement-driven choice.

### `resource`

`resource` exports its engine-independent ownership contracts and Unity
Addressables adapter together. It depends on Core, Threading, and Addressables,
and declares pinned UniTask as a consumer requirement. Generic authoring stays
in Addressables Groups and Analyze; feature-specific tools remain responsible
for stable addresses and cross-asset validation.

### `presentation`

`presentation` exports engine-independent UI contracts and the shared
`UnityUIScope` lifecycle coordinator without a concrete rendering technology.
It depends only on Core and remains independent of UI Navigation, Localization,
MVP, Audio, Haptics, and Game composition. Its text-content contract lets
controls delegate literal copy without knowing the renderer or localization
owner.

### `presentation-ugui`

`presentation-ugui` exports the current ActionButton, motion, sensory-feedback,
text-content, loading, and safe-area adapters plus their focused Editor tests.
It depends on Presentation, Core, and Unity UI. Future rendering adapters remain
separate packages over the same Presentation contracts.

### `presentation-localization-ugui`

`presentation-localization-ugui` exports the optional TextMeshPro localization
binding, searchable Inspector, and UI-scope participant tests. It depends on
Presentation and Localization in one direction; Presentation remains unaware
of Localization, and UI roots require no manual participant registration.

### `presentation-mvp`

`presentation-mvp` exports the optional adapter that lets the nearest
`UnityUIScope` drive one colocated MVP `ViewRoot`. It depends on Presentation
and MVP in one direction; both base packages stay independent, and non-MVP UI
objects receive no additional component or registration surface.

### `uinavigation`

`uinavigation` exports its Domain, Unity Runtime, and focused catalog/popup
Editor authoring together. It depends directly on Core, Presentation, Scene,
Resource, Addressables, and Unity UI, while pinned UniTask remains a consumer
requirement. It uses the base Presentation scope lifecycle without requiring
the Presentation UGUI, MVP, or Presentation MVP packages. MVP authoring detects
those optional packages and adds the scope adapter only for an MVP popup.
Popup creation and registration are transactional; runtime ownership remains
scene-scoped and rollback-safe.

### `transition`

`transition` exports its persistent Unity Runtime and focused Setup Inspector
together. It depends directly on Core and Unity UI but not on a particular
Bootstrap, Animator, or Spine implementation, while pinned UniTask remains a
consumer requirement. Setup creates only missing config, visual-driver, blocker,
and overlay objects; runtime composition validates first-frame coverage plus
real input blocking before startup continues.

### `lifecycle`

`lifecycle` exports its Unity Runtime callback service and host driver together.
It depends directly on Core, Unity Bootstrap, Logging, and Threading, has no
external package requirement, and needs no configuration asset or Editor tool.
Module-owned composition validation resolves the service during application
construction so fresh consumers receive the driver without hidden
project-specific registration.

### `time`

`time` exports its engine-independent wall/monotonic clock and Unity game clock
together. It depends directly on Core and Lifecycle, has no external package
requirement, and needs no configuration asset or Editor tool. Pause ownership
is handle-based and nested; optional Runtime Debug controls remain project-owned
because they depend on the consuming game's debug shell.

### `events`

`events` exports its engine-independent synchronous event bus as one
runtime-only assembly. It depends only on Core, has no external package
requirement, and needs no configuration asset or Editor tool. Subscriptions are
scope-owned; optional runtime counters remain project-owned so normal dispatch
does not retain or record generic payloads.

### `scheduling`

`scheduling` exports its engine-independent scheduling contracts and Unity
update-thread implementation together. It depends directly on Core, Logging,
Lifecycle, and Time, has no external package requirement, and needs no package
Editor tool. The default module is zero-configuration; optional scoped
installers and budget fields remain owned by the consuming project.

### `pooling`

`pooling` exports its engine-independent object pool and ownership-safe Unity
GameObject pool together. It depends directly on Core, Bootstrap, Threading,
Resource, and Scene, while pinned UniTask remains a consumer requirement.
Application composition uses the module; scene composition uses one explicit
scene-scoped helper that registers lifecycle cleanup. Generic Addressables
authoring remains in Unity's existing tools, so no package Editor window is
added.

### `save`

`save` exports its engine-independent save and migration contracts, Unity JSON
and atomic file-storage adapters, and focused Save Manager together. It depends
only on Core and has no external package requirement. Save Manager owns the
path-selectable `SaveConfig` creation and development-file workflow; payload
schema, migration registration, shutdown flush, and any real data-protection
provider remain explicit responsibilities of the consuming project.

### `input`

`input` exports its engine-independent maps, typed actions, reference-counted
ownership and suspension together with an isolated Unity Input System adapter.
It depends directly on Core and Input System `1.19.0`; its root requirements
manifest lets Package Setup report the Registry dependency after import. Input
Actions authoring stays in Unity's existing editor, while action assets,
bindings, rebinding persistence, and character movement remain project-owned.

### `haptics`

`haptics` exports semantic feedback contracts, enable/rate-limit policy, and a
main-thread-safe Unity vibration provider together. It depends directly on Core
and Threading, while pinned UniTask remains a consumer requirement. Application
composition uses the two declared modules; scene scopes use the focused
`AddUnityHaptics` extension so Domain services are registered exactly once. The
default Inspector is sufficient for the two-field config, and physical output
remains an Android/iOS device-validation responsibility.

### `quality`

`quality` exports stable preset contracts, Unity quality-level/frame-rate
application, and a focused config Inspector together. It depends directly on
Core and Threading, while pinned UniTask remains a consumer requirement.
Application composition uses the two declared modules; scene scopes use
`AddUnityQuality` so Domain services are registered exactly once. The Inspector
selects level names from current Project Settings, while platform stripping,
visible change cost, frame pacing, and thermal behavior remain device-build
validation responsibilities.

### `audio`

`audio` exports engine-independent playback contracts, lifecycle-safe Unity
music/SFX ownership, pooled sources, and focused Addressables authoring. It
depends directly on Core, Resource, Threading, Lifecycle, and Addressables,
while pinned UniTask remains a consumer requirement. Music and SFX have
separate option types; Audio Manager registers one clip or recursively scans a
folder with previewed existing-entry policies and stable relative addresses.
`AudioAddress` fields select valid entries instead of typing addresses.

### `network`

`network` exports engine-independent local-interface, retry, connectivity probe,
and monitor contracts with a lifecycle-aware UnityWebRequest adapter plus a
focused mode-aware config Inspector. It depends directly on Core, Lifecycle,
Threading, and UnityWebRequest; Threading continues to own its pinned UniTask
consumer requirement. A stable `UnityNetworkModule(config)` registration can
select Disabled, Local Interface, or Backend Connectivity without changing
composition code. Loading, popup, global notification, backend endpoint values,
and online-feature policy remain owned by the consuming game; Disabled mode
registers no observer or monitor and generates no probe traffic.

### `localization`

`localization` exports immutable localization tables, config-driven runtime
composition, and the Localization Manager. The Editor workflow owns locale and
key authoring, reviewed CSV exchange, and optional preview-first Google Cloud
translation. Google credentials are session/environment input only; runtime
localization has no network or external consumer dependency.

## Package Setup (Core)

Core exports its Package Management Editor workflow (Package Setup). Unity Registry dependencies declared in a package manifest resolve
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

## Wrapper and tests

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
