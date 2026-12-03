# Package Setup

Open `Tools > Unity Architect > Package Setup` and install requirements only
for the modules used by the project. Each module or provider owns a nearby
`package-requirements.json`; the central window discovers those manifests,
validates version and compatibility-group conflicts, deduplicates shared
dependencies, and queues Unity Package Manager operations. The queue is stored
in Editor SessionState as a versioned JSON record containing each package's
source. After an assembly reload, opening Package Setup or choosing Refresh
reloads installed package state and continues queued work, skipping requirements
already satisfied under the same source-aware version policy. This is not an
unattended restart mechanism. Legacy tab-separated queues are migrated only
when each entry matches a current requirement and its source is unambiguous.
Every nonempty queue is checked against current package recommendations and
catalog conflicts before continuing. An Add result must match the queued package
and satisfy its version policy; the entry remains queued until a fresh List
snapshot verifies it. An unverified result stops the queue rather than silently
retrying. A completed queue reports only the queued requirements verified, not
that every module in the project is ready.
Invalid, stale or unsupported queues stop recovery; the rejected record is retained
separately in the current Editor session for diagnosis, and the active queue is
cleared. Review the error and choose Install again to rebuild it from current
requirements. A failed List or Add request clears the remaining queue. New
install requests are rejected while the installer is busy or the installed
package snapshot is unavailable. Refresh remains available for a pending queue
when no UPM request is active and the Editor is ready.

Installed `com.unityarchitect.*` packages can bundle the same manifest at the
package root. After Package Manager registration completes, Core checks only
those adopted package manifests. If an external dependency is missing, it
prompts once per missing set in the current Editor session and opens this
window for explicit review; Git, local archive, and scoped-registry changes are
never installed silently. The prompt also reports unready scoped registry
requirements, including conflicts; source or identifier changes invalidate the
missing-set fingerprint. Evaluation defers while Unity or the installer is
busy, rather than counting that waiting time as a snapshot refresh failure.

The passive missing-dependency prompt reads Unity's already registered package
snapshot and never starts a Package Manager request after a domain reload.
Opening Package Setup or explicitly choosing Refresh, Check Updates, or Install
owns the corresponding List, Search, Resolve, or Add operation. This separation
keeps background dependency discovery from overlapping compilation and focused
Test Runner work. Package Setup builds a display snapshot outside IMGUI rendering
on catalog changes, installer notifications and explicit refresh. Unknown installed
state is displayed as Checking rather than Not installed. File changes outside
Unity's project-change notifications require Refresh; install still checks live
requirements and registry state before making changes.

`Check Updates` queries compatible versions only for registry packages. Git
and local archives stay manifest-managed because their release source and
compatibility must be reviewed explicitly. Installation targets the effective
manifest recommendation only when the installed package does not satisfy it.
Newer installed stable versions may already satisfy minimum-version requirements;
Check Updates does not automatically install the newest online version. Update a module manifest first, validate
the provider, then run `Install / Update to Recommended`.

To declare requirements for a new module, add `package-requirements.json` at
the module or provider root. Schema version `1` remains valid for package-only
requirements. Use schema version `2` when the module also needs a scoped
registry. Declare a stable unique `moduleId`, a user-facing name and
description, then list each package with:

- `packageName`, `displayName`, and `recommendedVersion`;
- `source`: `Registry`, `Git`, or `LocalArchive`;
- the exact Unity Package Manager `installIdentifier`;
- `localArchivePath` for a project-owned archive;
- an optional `compatibilityGroup` for SDK families that must remain aligned;
- an optional `releasePageUrl` for manually reviewing non-registry updates.

Schema version `2` may also declare `scopedRegistries`. Each entry contains an
display `name`, an HTTPS `url`, and one or more reverse-domain `scopes`. Package Setup
shows the exact mutation for confirmation, validates all registry entries, merges missing scopes into an
existing registry with the same URL, preserves unrelated manifest content,
and requests project resolution before continuing its persisted package queue.
The preview shows before/after scoped registry JSON from a single manifest
snapshot. If the manifest bytes or module recommendations change after review,
setup stops and requires a new confirmation. The existing editor-idle heuristic
before refreshing installed packages is not proof that UPM resolution completed.
Different display names for the same URL reuse the existing project registry.
The same display name pointing to different URLs, or malformed existing
manifest data, blocks setup.

When installed modules recommend different stable versions of the same
canonical Registry package, Package Setup uses the higher version and shows
that effective recommendation for every owner. It applies the same minimum
version rule to identical unpinned Git URLs, while keeping the shared URL
unchanged in `Packages/manifest.json`. Pinned Git identifiers, different Git
URLs, Local archives, and unparseable versions remain fail-closed conflicts.
Conflicting sources for the same package are rejected, even when version and
identifier match. Local archive destination conflicts are also rejected.
Local archives must stay inside the project.

Canonical Registry and identical unpinned Git recommendations are minimum
compatible versions: an installed stable version equal to or higher than the
effective recommendation is Ready. A lower version remains actionable, while
a newer compatible Registry version discovered by Check Updates is
informational and is never installed automatically. Unity records an unpinned
Git URL in `Packages/manifest.json` and locks its resolved revision in
`packages-lock.json`; Package Setup does not query Git for newer releases.
Pinned Git, non-canonical, and unparseable version identifiers remain
exact-match requirements. Local archives are presence-managed: once the
declared package name is installed, Package Setup reports it Ready regardless
of the installed version and no longer requires the source `.tgz`. Updating or
replacing an archive-installed SDK remains an explicit Package Manager
workflow.

Firebase Unity archives live under `GooglePackages` and remain explicit local
artifacts. When an imported module declares a missing `LocalArchive`, Package
Setup shows `Import SDK Archives…`. Select the downloaded vendor SDK folder;
the tool scans only on that explicit action, finds the exact declared `.tgz`
filenames, validates each archive's package name and version, previews the
copies, revalidates each staged archive identity, and transactionally places them at their declared project paths without
overwriting existing files. Already installed package names are excluded from
the import request even when their original archive is no longer present.
Installation remains a separate explicit Package Setup action. Provider
credentials, store-console configuration, App IDs, and Firebase platform
configuration files are intentionally not automated.

Future UPM distributions should also declare mandatory registry dependencies
in each module's `package.json`, allowing Unity Package Manager to resolve
packages such as Addressables automatically. This Editor workflow remains
necessary for Git dependencies, local archives, scoped-registry setup,
optional provider adapters, and vendor archive validation.

Archive import uses exclusively created staging files. A failed copy or commit
reports any files that could not be removed during rollback; it does not claim
complete rollback when cleanup fails. Created directories may remain. Scoped
registry commits use unique temporary and backup files and compare the original
manifest bytes immediately before atomic replacement. This check is not a lock
against external writers. An unconfirmed replacement reports the backup path
and requires inspection before retry; cleanup never restores an unrelated or
stale backup. Failed backup cleanup after a successful commit is logged without
undoing the committed manifest.

## Architecture and verification

- Catalog discovers module requirements and delegates compatibility and shared
  recommendation resolution to the version policy.
- Installer orchestrates explicit UPM requests; installation queue handles
  session persistence, serialization, migration and current-catalog validation.
- Archive identity reader validates package identity. Archive import transaction
  stages, revalidates, commits and rolls back files; importer owns user review.
- Scoped registry manifest previews changes and compares reviewed bytes before
  committing; it does not lock out external writers.
- Setup snapshot captures catalog, installed versions, registry and archive
  state outside normal IMGUI rendering. The window renders this state and
  handles explicit actions. Missing dependency prompt remains passive.

### Edit Mode regression tests

Test assembly: `UnityArchitect.PackageManagement.Editor.Tests`, under
`Foundation/Core/Tests/Editor/PackageManagement`.

| Suite | Authored cases |
| --- | ---: |
| PackageVersionPolicyTests | 20 |
| PackageInstallationQueueTests | 15 |
| ArchiveIdentityReaderTests | 9 |
| ArchiveImportTransactionTests | 7 |
| ScopedRegistryManifestTests | 9 |
| PackageSetupSnapshotTests | 12 |
| Total | 72 |

Tests use controlled catalog input and isolated temporary file fixtures.
They do not install SDKs, modify the real project manifest or write the live
installation queue. Test execution is deferred; all authored cases are Not Run.
Source readback and captured Console checks do not establish a passing compile
or test run.

Integration verification remains required on a disposable Unity project:
domain reload during queue recovery and between Add and List, UPM request
serialization and registry Resolve completion, actual window interaction,
and passive prompt behavior. Registry wait currently uses an editor-idle
heuristic rather than a verified UPM completion signal. Installed package
verification checks name and version under the declared policy, not independent
Git revision or SDK provenance. Filesystem tests do not establish immunity to
concurrent external writers, symbolic-link traversal or hostile archive inputs.

## Example manifest

This is the manifest of the Bootstrap package (`Platforms/Unity/Bootstrap/Runtime/package-requirements.json`):

```json
{
  "schemaVersion": 1,
  "moduleId": "foundation.core.bootstrap",
  "displayName": "Foundation / Unity Bootstrap",
  "description": "Unity bootstrap integration for the engine-independent core.",
  "packages": [
    {
      "packageName": "com.cysharp.unitask",
      "displayName": "UniTask",
      "recommendedVersion": "2.5.11",
      "source": "Git",
      "installIdentifier": "https://github.com/Cysharp/UniTask.git?path=src/UniTask/Assets/Plugins/UniTask#2.5.11",
      "releasePageUrl": "https://github.com/Cysharp/UniTask/releases"
    }
  ]
}
```

Package Setup lists it under the module name, installs UniTask from the Git identifier and verifies the installed version
against `recommendedVersion`.
