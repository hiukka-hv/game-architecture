---
document_id: "UA-MODULE-THREADING"
title: "Threading"
document_type: "module"
status: "generated-current"
verification_level: "mixed-curated-and-inventory"
implementation_state: "Inventory Pending"
last_verified_at: "2026-10-11T17:43:14.1110060Z"
project_fingerprint: "030550025a001cdbec2779b89d0eabdd0bc4cc4f9b558f66d7b7a6716f2808c6"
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
- Public API entries: **15**.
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
| `UnityArchitect.Platforms.Unity.Threading` | module | source-fallback | 2 | 14 |
| `UnityArchitect.Systems.Threading` | module | source-fallback | 1 | 1 |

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
| `fresh-reference-candidate` | 0 | Fresh reference candidate |
| `missing` | 0 | No compiled-reference candidate |
| `passive-owning-contract-review` | 0 | Owning-contract review candidate |
| `provider-pending` | 15 | Provider/device review pending |
| `stale-reference-candidate` | 0 | Stale reference candidate |

Lifecycle-related types found by name (review candidates, not proof):

- None found by the bounded naming scan.

## Public API inventory

Each `api:<sha256>` value is a stable inventory identifier. Readiness is only a pointer to possible evidence.

| Stable API ID | Assembly | Declaring type | Kind | Visibility | Signature | Source | Readiness |
|---|---|---|---|---|---|---|---|
| `api:2000cb54750cd3578f471024e8404b14c8697a4bd8395e893aa25958b8728a76` | `UnityArchitect.Platforms.Unity.Threading` | `UnityArchitect.Platforms.Unity.Threading.UnityMainThreadDispatcherOptions` | constructor | public | `public ctor(int maximumPendingOperations = DefaultMaximumPendingOperations, int maximumOperationsPerUpdate = DefaultMaximumOperationsPerUpdate, double maximumMillisecondsPerUpdate = DefaultMaximumMillisecondsPerUpdate)` | `Assets/UnityArchitect/Modules/Threading/Runtime/Unity/UnityMainThreadDispatcherOptions.cs` | `provider-pending` |
| `api:6cc7f0edae8272614d454c5c7a73ae4370b71eb4cc415bc59fa87c6534b60e4d` | `UnityArchitect.Platforms.Unity.Threading` | `UnityArchitect.Platforms.Unity.Threading.UnityMainThreadDispatcherOptions` | field | public | `public const double DefaultMaximumMillisecondsPerUpdate = 1d` | `Assets/UnityArchitect/Modules/Threading/Runtime/Unity/UnityMainThreadDispatcherOptions.cs` | `provider-pending` |
| `api:6e0f1b9c7d31ae9b9ec929b77a165718684cc0da745f567bf320b2f34ba310da` | `UnityArchitect.Platforms.Unity.Threading` | `UnityArchitect.Platforms.Unity.Threading.UnityMainThreadDispatcherOptions` | field | public | `public const int DefaultMaximumOperationsPerUpdate = 64` | `Assets/UnityArchitect/Modules/Threading/Runtime/Unity/UnityMainThreadDispatcherOptions.cs` | `provider-pending` |
| `api:66403665ed64b86d1f67a6f11a1fd5d96499c5afbc894d7b5aea1e364a0fd2b3` | `UnityArchitect.Platforms.Unity.Threading` | `UnityArchitect.Platforms.Unity.Threading.UnityMainThreadDispatcherOptions` | field | public | `public const int DefaultMaximumPendingOperations = 1024` | `Assets/UnityArchitect/Modules/Threading/Runtime/Unity/UnityMainThreadDispatcherOptions.cs` | `provider-pending` |
| `api:3f5bcb755d44a6ea79d5074f6b6b30c01d6ac6b30c36d0bd4b2f0501a767d197` | `UnityArchitect.Platforms.Unity.Threading` | `UnityArchitect.Platforms.Unity.Threading.UnityMainThreadDispatcherOptions` | property | public | `public double MaximumMillisecondsPerUpdate { get; }` | `Assets/UnityArchitect/Modules/Threading/Runtime/Unity/UnityMainThreadDispatcherOptions.cs` | `provider-pending` |
| `api:5a2e1407813621545395eaa808a91f12f08e07d41b476ed6162f26b6bf165d7c` | `UnityArchitect.Platforms.Unity.Threading` | `UnityArchitect.Platforms.Unity.Threading.UnityMainThreadDispatcherOptions` | property | public | `public int MaximumOperationsPerUpdate { get; }` | `Assets/UnityArchitect/Modules/Threading/Runtime/Unity/UnityMainThreadDispatcherOptions.cs` | `provider-pending` |
| `api:2d4c90d5590702acc2e189ce9863b921de80428d78900154ab5391fbfaa89b6e` | `UnityArchitect.Platforms.Unity.Threading` | `UnityArchitect.Platforms.Unity.Threading.UnityMainThreadDispatcherOptions` | property | public | `public int MaximumPendingOperations { get; }` | `Assets/UnityArchitect/Modules/Threading/Runtime/Unity/UnityMainThreadDispatcherOptions.cs` | `provider-pending` |
| `api:60292afa216ba02346cc122e28426bfe269aaeb55bb63c645248af74282625bc` | `UnityArchitect.Platforms.Unity.Threading` | `UnityArchitect.Platforms.Unity.Threading.UnityMainThreadDispatcherOptions` | property | public | `public static UnityMainThreadDispatcherOptions Default { get; }` | `Assets/UnityArchitect/Modules/Threading/Runtime/Unity/UnityMainThreadDispatcherOptions.cs` | `provider-pending` |
| `api:25e8aac91e700272eaebe817f1daa828227a82cbf9af2af3930cd7df4a9f926f` | `UnityArchitect.Platforms.Unity.Threading` | `UnityArchitect.Platforms.Unity.Threading.UnityMainThreadDispatcherOptions` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Threading.UnityMainThreadDispatcherOptions` | `Assets/UnityArchitect/Modules/Threading/Runtime/Unity/UnityMainThreadDispatcherOptions.cs` | `provider-pending` |
| `api:9b7677bba813c9d6069719e7cc11e52434186f9b24ccd33a3c91daf8adc2352b` | `UnityArchitect.Platforms.Unity.Threading` | `UnityArchitect.Platforms.Unity.Threading.UnityMainThreadModule` | constructor | public | `public ctor()` | `Assets/UnityArchitect/Modules/Threading/Runtime/Unity/UnityMainThreadModule.cs` | `provider-pending` |
| `api:32dcb9920e8ee99ace99cf955c1af127ee9b9ffb3e1b0b8b248a0637f659b6f8` | `UnityArchitect.Platforms.Unity.Threading` | `UnityArchitect.Platforms.Unity.Threading.UnityMainThreadModule` | constructor | public | `public ctor(UnityMainThreadDispatcherOptions options)` | `Assets/UnityArchitect/Modules/Threading/Runtime/Unity/UnityMainThreadModule.cs` | `provider-pending` |
| `api:6b8d47e719b9d4fbd4df0de1931668e8fef3aca61951a48f63d096e479173755` | `UnityArchitect.Platforms.Unity.Threading` | `UnityArchitect.Platforms.Unity.Threading.UnityMainThreadModule` | method | public | `public void ConfigureServices(ServiceCollection services)` | `Assets/UnityArchitect/Modules/Threading/Runtime/Unity/UnityMainThreadModule.cs` | `provider-pending` |
| `api:75a91f00e9ac60b0f0ef5b44020132540d532425428f7cc0236f613f6028287b` | `UnityArchitect.Platforms.Unity.Threading` | `UnityArchitect.Platforms.Unity.Threading.UnityMainThreadModule` | property | public | `public IReadOnlyList&lt;Type&gt; Dependencies { get; }` | `Assets/UnityArchitect/Modules/Threading/Runtime/Unity/UnityMainThreadModule.cs` | `provider-pending` |
| `api:1df02f868f82ce378ed05e0d96664fdd829e377af8e85b92b979413f788b2dfc` | `UnityArchitect.Platforms.Unity.Threading` | `UnityArchitect.Platforms.Unity.Threading.UnityMainThreadModule` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Threading.UnityMainThreadModule : IModule` | `Assets/UnityArchitect/Modules/Threading/Runtime/Unity/UnityMainThreadModule.cs` | `provider-pending` |
| `api:217497eabd3c8114c70dccedce3f5a8b2b465532f71f1d6d1ba99a19ebc8d36d` | `UnityArchitect.Systems.Threading` | `UnityArchitect.Systems.Threading.IMainThreadDispatcher` | type | public | `public interface UnityArchitect.Systems.Threading.IMainThreadDispatcher` | `Assets/UnityArchitect/Modules/Threading/Runtime/Domain/IMainThreadDispatcher.cs` | `provider-pending` |

## Deferred work

Promote individual APIs or this module only after the canonical coverage ledger records the owning contract and current evidence. Provider/device boundaries and missing candidates remain explicit; this generated file never changes those semantic decisions.
