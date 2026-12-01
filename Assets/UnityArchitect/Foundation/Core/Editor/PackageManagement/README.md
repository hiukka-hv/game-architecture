# Package Setup

Open `Tools > Unity Architect > Package Setup` and install requirements only
for the modules used by the project. Each module or provider owns a nearby
`package-requirements.json`; the central window discovers those manifests,
validates version and compatibility-group conflicts, deduplicates shared
dependencies, and queues Unity Package Manager operations. The queue is stored
in Editor SessionState. After an assembly reload, opening Package Setup or
choosing Refresh reloads installed package state and continues queued work,
skipping requirements already satisfied. This is not an unattended restart
mechanism. A failed List or Add request clears the remaining queue; review the
reported error and choose Install again to rebuild it from current requirements.

Installed `com.unityarchitect.*` packages can bundle the same manifest at the
package root. After Package Manager registration completes, Core checks only
those adopted package manifests. If an external dependency is missing, it
prompts once per missing set in the current Editor session and opens this
window for explicit review; Git, local archive, and scoped-registry changes are
never installed silently.

The passive missing-dependency prompt reads Unity's already registered package
snapshot and never starts a Package Manager request after a domain reload.
Opening Package Setup or explicitly choosing Refresh, Check Updates, or Install
owns the corresponding List, Search, Resolve, or Add operation. This separation
keeps background dependency discovery from overlapping compilation and focused
Test Runner work.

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
shows the exact mutation for confirmation, merges missing scopes into an
existing registry with the same URL, preserves unrelated manifest content,
and resolves the project before continuing its persisted package queue.
Different display names for the same URL reuse the existing project registry.
The same display name pointing to different URLs, or malformed existing
manifest data, blocks setup.

When installed modules recommend different stable versions of the same
canonical Registry package, Package Setup uses the higher version and shows
that effective recommendation for every owner. It applies the same minimum
version rule to identical unpinned Git URLs, while keeping the shared URL
unchanged in `Packages/manifest.json`. Pinned Git identifiers, different Git
URLs, Local archives, and unparseable versions remain fail-closed conflicts.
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
copies, and transactionally places them at their declared project paths without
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
