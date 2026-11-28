# {{DISPLAY_NAME}}

{{DESCRIPTION}}

This package contains the engine-independent `UnityArchitect.Core` assembly,
the Editor-only agent-instructions installer, and the Package Setup workflow.
Runtime code has no UnityEngine or third-party package dependency.

## Installation

During beta development, reference the exported folder from the consuming
project's `Packages/manifest.json` with a local `file:` dependency. The same
package layout can later be published from Git or a registry without changing
its package name or public assembly boundary.

## Minimal usage

Core is zero-configuration infrastructure. Compose services and modules from
game-owned code, then keep the returned application as the root lifetime owner:

```csharp
var builder = new ApplicationBuilder();
builder.Services.AddSingleton<IMyService, MyService>();
builder.Modules.Add(new MyModule());

IApplication application = builder.Build();
IMyService service = application.Services.GetRequiredService<IMyService>();

try
{
    // A later Bootstrap package starts GameFlow and owns this lifetime.
}
finally
{
    await application.ShutdownAsync();
    application.Dispose();
}
```

`MyModule` implements `IModule` and declares every module dependency through
its `Dependencies` property. Module order is resolved from those declarations,
not registration or Inspector order. A caller cancellation token passed to
`ShutdownAsync` cancels only that caller's wait; the shared shutdown continues
through every handler in reverse registration order. Always await shutdown
before disposing the application.

Implementations of `IScopeLifecycleParticipant` must make disposal safe before,
during, and after initialization. A containing scope disposes the participant
whose initialization throws, followed by earlier participants in reverse order.

## Version

`{{VERSION}}` targets Unity {{UNITY_VERSION}}. After Unity imports the package,
its Editor assembly synchronizes the package-owned `AGENTS.md` to the consumer
project root. Before replacing a root file with local edits it saves a backup
(`AGENTS.md.pre-unityarchitect` the first time, then a timestamped
`AGENTS.md.<UTC>.bak`) and logs a warning. It also creates a root `CLAUDE.md`
that loads `AGENTS.md` when that file is missing, and never overwrites it. Package Setup discovers external requirements
published by Unity Architect modules so Git or local dependencies that UPM
cannot resolve transitively remain actionable after import.

Schema-2 requirement manifests can also declare scoped registries. Package
Setup previews the exact HTTPS registry and scopes, requires explicit
confirmation, merges scopes without duplicating a registry, waits for Unity
Package Manager resolution, and then resumes its exact-version install queue.
`Check Updates` reports newer compatible registry versions but does not adopt
an SDK version until its provider package recommends and validates it.
Shared dependencies declared with the same unpinned Git URL also converge on
the highest recommended minimum version. Install keeps the clean Git URL in
`Packages/manifest.json`; Unity owns its resolved revision in
`packages-lock.json`.

When an imported provider declares missing local `.tgz` archives, use `Import
SDK Archives…` in Package Setup and select the downloaded vendor SDK folder.
The tool validates exact package names and versions, previews the destination
paths, and copies only missing archives into the project without overwriting
existing files. Package installation remains an explicit follow-up action.
Once the declared package name is installed, Package Setup treats a local
archive dependency as Ready regardless of its installed version and no longer
requires the original `.tgz`. Update archive-installed SDKs explicitly through
Unity Package Manager when needed.
