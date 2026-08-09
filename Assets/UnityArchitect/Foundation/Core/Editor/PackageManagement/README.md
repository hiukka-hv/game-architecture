# Package Setup

Open `Tools > Unity Architect > Package Setup` and install requirements only
for the modules used by the project. Each module or provider owns a nearby
`package-requirements.json`; the central window discovers those manifests,
validates version and compatibility-group conflicts, deduplicates shared
dependencies, queues Unity Package Manager operations, and resumes its queue
after an assembly reload.

Installed `com.unityarchitect.*` packages can bundle the same manifest at the
package root. After Package Manager registration completes, Core checks only
those adopted package manifests. If an external dependency is missing, it
prompts once per missing set in the current Editor session and opens this
window for explicit review; Git, local archive, and scoped-registry changes are
never installed silently.

`Check Updates` queries compatible versions only for registry packages. Git
and local archives stay manifest-managed because their release source and
compatibility must be reviewed explicitly. Installation always converges on
the manifest's `recommendedVersion`; it never upgrades a production project
blindly to the newest online version. Update a module manifest first, validate
the provider, then run `Install / Update to Recommended`.

To declare requirements for a new module, add `package-requirements.json` at
the module or provider root. Use schema version `1`, a stable unique
`moduleId`, a user-facing name and description, then list each package with:

- `packageName`, `displayName`, and `recommendedVersion`;
- `source`: `Registry`, `Git`, or `LocalArchive`;
- the exact Unity Package Manager `installIdentifier`;
- `localArchivePath` for a project-owned archive;
- an optional `compatibilityGroup` for SDK families that must remain aligned;
- an optional `releasePageUrl` for manually reviewing non-registry updates.

Git identifiers should be pinned to a tag or commit. Local archives must stay
inside the project. Conflicting recommendations block installation until the
owning module manifests agree.

Firebase Unity archives live under `GooglePackages` and remain explicit local
artifacts. AppLovin MAX requires its official scoped registry in
`Packages/manifest.json`. Provider credentials, store-console configuration,
and Firebase platform configuration files are intentionally not automated.

Future UPM distributions should also declare mandatory registry dependencies
in each module's `package.json`, allowing Unity Package Manager to resolve
packages such as Addressables automatically. This Editor workflow remains
necessary for Git dependencies, local archives, scoped-registry setup,
optional provider adapters, and vendor archive validation.
