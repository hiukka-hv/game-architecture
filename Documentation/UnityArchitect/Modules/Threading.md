---
document_id: "UA-MODULE-THREADING"
title: "Threading"
document_type: "module"
status: "generated-current"
verification_level: "mixed-curated-and-inventory"
implementation_state: "Inventory Pending"
last_verified_at: "2026-11-28T20:16:01.6641190Z"
project_fingerprint: "e81cb0772f3a63090b46275f18b715853d72b90687853fef73940ebfdf50b0a2"
source_scope:
  - ".agents/knowledge/foundation-public-api-inventory.json"
  - ".agents/knowledge/foundation-public-api-evidence-candidates.json"
  - ".agents/knowledge/module-public-api-coverage-ledger.md"
  - "Library/UnityArchitect/Architecture/manifest.json"
  - "Assets/UnityArchitect/Modules/Threading/README.md"
---
# Threading

Bounded worker-to-main-thread dispatch, cancellation-safe async invocation, backpressure, and configurable PlayerLoop budgets for Unity Architect projects.

## Evidence classification

- Curated ledger status: **Inventory Pending**.
- Inventory campaign: `3`.
- Public types: **3**.
- Public API entries: **20**.
- API inventory proves surface identity only. Candidate references below are navigation evidence, not behavioral verification.
- Canonical operational guide: [Assets/UnityArchitect/Modules/Threading/README.md](../../../Assets/UnityArchitect/Modules/Threading/README.md).
- Coverage ledger: [module-public-api-coverage-ledger.md](../../../.agents/knowledge/module-public-api-coverage-ledger.md).

## Runtime composition records

| Module type | Assembly | Layer | Declared module dependencies | Status |
|---|---|---|---|---|
| `UnityArchitect.Platforms.Unity.Threading.UnityMainThreadModule` | `UnityArchitect.Platforms.Unity.Threading` | Unity Adapter | UnityArchitect.Platforms.Unity.Logging.UnityLoggingModule | Captured |

## Assemblies and dependency boundary

| Assembly | Owner kind | Source mode | Types | APIs |
|---|---|---|---:|---:|
| `UnityArchitect.Platforms.Unity.Threading` | module | compiled-metadata | 2 | 14 |
| `UnityArchitect.Systems.Threading` | module | compiled-metadata | 1 | 6 |

Internal assembly references outside this owner:

- `UnityArchitect.Core`
- `UnityArchitect.Platforms.Unity.Logging`
- `UnityArchitect.Systems.Logging`

## Source and package adoption

Project-authored source boundaries observed in the inventory:

- `Assets/UnityArchitect/Modules/Threading/Runtime`

Package specifications that include this owner's source:

| Package | Version | Description | Dependencies |
|---|---|---|---|
| `com.unityarchitect.threading` | `0.1.0-beta.2` | Bounded worker-to-main-thread dispatch, cancellation-safe async invocation, backpressure, and configurable PlayerLoop budgets for Unity Architect projects. | com.unityarchitect.core, com.unityarchitect.logging |

## Validation and lifecycle review boundary

| Candidate class | Count | Meaning |
|---|---:|---|
| `fresh-reference-candidate` | 12 | Fresh reference candidate |
| `missing` | 1 | No compiled-reference candidate |
| `passive-owning-contract-review` | 7 | Owning-contract review candidate |
| `provider-pending` | 0 | Provider/device review pending |
| `stale-reference-candidate` | 0 | Stale reference candidate |

Lifecycle-related types found by name (review candidates, not proof):

- `UnityArchitect.Systems.Threading.IMainThreadDispatcher`

## Public API inventory

Each `api:<sha256>` value is a stable inventory identifier. Readiness is only a pointer to possible evidence.

| Stable API ID | Assembly | Declaring type | Kind | Visibility | Signature | Source | Readiness |
|---|---|---|---|---|---|---|---|
| `api:4af39483c6fc089506e709030f4901da2b37cac5b2b696d8927e2b12e44e0aa2` | `UnityArchitect.Platforms.Unity.Threading` | `UnityArchitect.Platforms.Unity.Threading.UnityMainThreadDispatcherOptions` | constructor | public | `public ctor(System.Int32 maximumPendingOperations = 1024, System.Int32 maximumOperationsPerUpdate = 64, System.Double maximumMillisecondsPerUpdate = 1)` | `Assets/UnityArchitect/Modules/Threading/Runtime/Unity/UnityMainThreadDispatcherOptions.cs` | `fresh-reference-candidate` |
| `api:deb671efbbf897931b7b42207257b4c54e915a54cae61170ffdfdea9e57331c6` | `UnityArchitect.Platforms.Unity.Threading` | `UnityArchitect.Platforms.Unity.Threading.UnityMainThreadDispatcherOptions` | field | public | `public static const System.Double DefaultMaximumMillisecondsPerUpdate = 1` | `Assets/UnityArchitect/Modules/Threading/Runtime/Unity/UnityMainThreadDispatcherOptions.cs` | `passive-owning-contract-review` |
| `api:88643042e24c12d02d7047d8357de43179e210ad868b879aaee156ac8f51ecf3` | `UnityArchitect.Platforms.Unity.Threading` | `UnityArchitect.Platforms.Unity.Threading.UnityMainThreadDispatcherOptions` | field | public | `public static const System.Int32 DefaultMaximumOperationsPerUpdate = 64` | `Assets/UnityArchitect/Modules/Threading/Runtime/Unity/UnityMainThreadDispatcherOptions.cs` | `passive-owning-contract-review` |
| `api:2833780d078d61f7e1c579c63ef23d09513380868d22073ccf6f903beea965ed` | `UnityArchitect.Platforms.Unity.Threading` | `UnityArchitect.Platforms.Unity.Threading.UnityMainThreadDispatcherOptions` | field | public | `public static const System.Int32 DefaultMaximumPendingOperations = 1024` | `Assets/UnityArchitect/Modules/Threading/Runtime/Unity/UnityMainThreadDispatcherOptions.cs` | `passive-owning-contract-review` |
| `api:9ebf7cda261c5b18f5718cd8e12cb452022c8283febff11836d0002cce878483` | `UnityArchitect.Platforms.Unity.Threading` | `UnityArchitect.Platforms.Unity.Threading.UnityMainThreadDispatcherOptions` | property | public | ` staticUnityArchitect.Platforms.Unity.Threading.UnityMainThreadDispatcherOptions Default { public get; }` | `Assets/UnityArchitect/Modules/Threading/Runtime/Unity/UnityMainThreadDispatcherOptions.cs` | `fresh-reference-candidate` |
| `api:4241d618587414e00cd40afac397f9ed3b773c8f7373ac5b8cb035d685119374` | `UnityArchitect.Platforms.Unity.Threading` | `UnityArchitect.Platforms.Unity.Threading.UnityMainThreadDispatcherOptions` | property | public | `System.Double MaximumMillisecondsPerUpdate { public get; }` | `Assets/UnityArchitect/Modules/Threading/Runtime/Unity/UnityMainThreadDispatcherOptions.cs` | `passive-owning-contract-review` |
| `api:b3ae78cc32fdfa35688bacdc3c01e729970a2e5bedcf0d657bc2aa7f4430bbc9` | `UnityArchitect.Platforms.Unity.Threading` | `UnityArchitect.Platforms.Unity.Threading.UnityMainThreadDispatcherOptions` | property | public | `System.Int32 MaximumOperationsPerUpdate { public get; }` | `Assets/UnityArchitect/Modules/Threading/Runtime/Unity/UnityMainThreadDispatcherOptions.cs` | `passive-owning-contract-review` |
| `api:b6b01d20e91df83f572601da55e747b51cb7ccc47db55ac374fdac716cb3ff01` | `UnityArchitect.Platforms.Unity.Threading` | `UnityArchitect.Platforms.Unity.Threading.UnityMainThreadDispatcherOptions` | property | public | `System.Int32 MaximumPendingOperations { public get; }` | `Assets/UnityArchitect/Modules/Threading/Runtime/Unity/UnityMainThreadDispatcherOptions.cs` | `passive-owning-contract-review` |
| `api:25e8aac91e700272eaebe817f1daa828227a82cbf9af2af3930cd7df4a9f926f` | `UnityArchitect.Platforms.Unity.Threading` | `UnityArchitect.Platforms.Unity.Threading.UnityMainThreadDispatcherOptions` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Threading.UnityMainThreadDispatcherOptions` | `Assets/UnityArchitect/Modules/Threading/Runtime/Unity/UnityMainThreadDispatcherOptions.cs` | `fresh-reference-candidate` |
| `api:9b7677bba813c9d6069719e7cc11e52434186f9b24ccd33a3c91daf8adc2352b` | `UnityArchitect.Platforms.Unity.Threading` | `UnityArchitect.Platforms.Unity.Threading.UnityMainThreadModule` | constructor | public | `public ctor()` | `Assets/UnityArchitect/Modules/Threading/Runtime/Unity/UnityMainThreadModule.cs` | `missing` |
| `api:6c534091d7cc0dc628bc240433c7e3e1b330858f64bce55c2d438852e72e6b80` | `UnityArchitect.Platforms.Unity.Threading` | `UnityArchitect.Platforms.Unity.Threading.UnityMainThreadModule` | constructor | public | `public ctor(UnityArchitect.Platforms.Unity.Threading.UnityMainThreadDispatcherOptions options)` | `Assets/UnityArchitect/Modules/Threading/Runtime/Unity/UnityMainThreadModule.cs` | `fresh-reference-candidate` |
| `api:98e803f24f3e687368f645a13429ddcc836056281125bb17bde80a2c9e74bd07` | `UnityArchitect.Platforms.Unity.Threading` | `UnityArchitect.Platforms.Unity.Threading.UnityMainThreadModule` | method | public | `public sealed override System.Void ConfigureServices(UnityArchitect.Core.DependencyInjection.ServiceCollection services)` | `Assets/UnityArchitect/Modules/Threading/Runtime/Unity/UnityMainThreadModule.cs` | `fresh-reference-candidate` |
| `api:8a964c9bc7cefdd29a71a688ff6a712c283c141fd041f7e3de20e7c346ada478` | `UnityArchitect.Platforms.Unity.Threading` | `UnityArchitect.Platforms.Unity.Threading.UnityMainThreadModule` | property | public | ` sealed overrideSystem.Collections.Generic.IReadOnlyList&lt;System.Type&gt; Dependencies { public get; }` | `Assets/UnityArchitect/Modules/Threading/Runtime/Unity/UnityMainThreadModule.cs` | `passive-owning-contract-review` |
| `api:2dd045c0a033dfaf490c92ce2fab42495688ac9a0f364f6cf3af9ab19d65ea39` | `UnityArchitect.Platforms.Unity.Threading` | `UnityArchitect.Platforms.Unity.Threading.UnityMainThreadModule` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Threading.UnityMainThreadModule : UnityArchitect.Core.Modules.IModule` | `Assets/UnityArchitect/Modules/Threading/Runtime/Unity/UnityMainThreadModule.cs` | `fresh-reference-candidate` |
| `api:19f028d976cc0657003b379f912ad949dd892369c0d11ce407bde1159308cddb` | `UnityArchitect.Systems.Threading` | `UnityArchitect.Systems.Threading.IMainThreadDispatcher` | method | public | `public abstract System.Boolean TryPost(System.Action action)` | `Assets/UnityArchitect/Modules/Threading/Runtime/Domain/IMainThreadDispatcher.cs` | `fresh-reference-candidate` |
| `api:93045b8b4fb0da81ad8bba12c06a33fe160e847829afb6b749a81710cd46c05d` | `UnityArchitect.Systems.Threading` | `UnityArchitect.Systems.Threading.IMainThreadDispatcher` | method | public | `public abstract System.Threading.Tasks.Task InvokeAsync(System.Action action, System.Threading.CancellationToken cancellationToken = null)` | `Assets/UnityArchitect/Modules/Threading/Runtime/Domain/IMainThreadDispatcher.cs` | `fresh-reference-candidate` |
| `api:83e31cb961ae695784d4271e2ac4317b1fe597371562c83ccbdbfed763eb6aa0` | `UnityArchitect.Systems.Threading` | `UnityArchitect.Systems.Threading.IMainThreadDispatcher` | method | public | `public abstract System.Threading.Tasks.Task&lt;!!0&gt; InvokeAsync&lt;TResult&gt;(System.Func&lt;!!0&gt; function, System.Threading.CancellationToken cancellationToken = null)` | `Assets/UnityArchitect/Modules/Threading/Runtime/Domain/IMainThreadDispatcher.cs` | `fresh-reference-candidate` |
| `api:ef81171e11d1e29a0b769b04f30eb3db2df296311cc92162fd21ad6b516af5bb` | `UnityArchitect.Systems.Threading` | `UnityArchitect.Systems.Threading.IMainThreadDispatcher` | method | public | `public abstract System.Void Post(System.Action action)` | `Assets/UnityArchitect/Modules/Threading/Runtime/Domain/IMainThreadDispatcher.cs` | `fresh-reference-candidate` |
| `api:2442f4b6ba5674618a243b2acffcfb0aeeb5fd733898ffc8e8bbd9547e327a55` | `UnityArchitect.Systems.Threading` | `UnityArchitect.Systems.Threading.IMainThreadDispatcher` | property | public | ` abstractSystem.Boolean IsMainThread { public get; }` | `Assets/UnityArchitect/Modules/Threading/Runtime/Domain/IMainThreadDispatcher.cs` | `fresh-reference-candidate` |
| `api:cffee6e676f90b201c446f730d71b7d8424ac7e033478d2cc360495c4472d0d3` | `UnityArchitect.Systems.Threading` | `UnityArchitect.Systems.Threading.IMainThreadDispatcher` | type | public | `public abstract interface UnityArchitect.Systems.Threading.IMainThreadDispatcher` | `Assets/UnityArchitect/Modules/Threading/Runtime/Domain/IMainThreadDispatcher.cs` | `fresh-reference-candidate` |

## Deferred work

Promote individual APIs or this module only after the canonical coverage ledger records the owning contract and current evidence. Provider/device boundaries and missing candidates remain explicit; this generated file never changes those semantic decisions.
