---
document_id: "UA-MODULE-LIFECYCLE"
title: "Lifecycle"
document_type: "module"
status: "generated-current"
verification_level: "mixed-curated-and-inventory"
implementation_state: "Inventory Pending"
last_verified_at: "2026-10-11T15:45:17.6959450Z"
project_fingerprint: "17ac3d329d3e999454f75dbbb83d89eb94ea2d6bcad97fa5fe5840c48bea06ba"
source_scope:
  - ".agents/knowledge/foundation-public-api-inventory.json"
  - ".agents/knowledge/foundation-public-api-evidence-candidates.json"
  - ".agents/knowledge/module-public-api-coverage-ledger.md"
  - "Library/UnityArchitect/Architecture/manifest.json"
  - "Assets/UnityArchitect/Modules/Lifecycle/README.md"
---
# Lifecycle

Unity application callbacks, thread-safe lifecycle subscriptions, low-memory signaling, and deterministic shutdown for Unity Architect projects.

## Evidence classification

- Curated ledger status: **Inventory Pending**.
- Inventory campaign: `3`.
- Public types: **2**.
- Public API entries: **5**.
- API inventory proves surface identity only. Candidate references below are navigation evidence, not behavioral verification.
- Canonical operational guide: [Assets/UnityArchitect/Modules/Lifecycle/README.md](../../../Assets/UnityArchitect/Modules/Lifecycle/README.md).
- Coverage ledger: [module-public-api-coverage-ledger.md](../../../.agents/knowledge/module-public-api-coverage-ledger.md).

## Runtime composition records

| Module type | Assembly | Layer | Declared module dependencies | Status |
|---|---|---|---|---|
| `UnityArchitect.Platforms.Unity.Lifecycle.UnityLifecycleModule` | `UnityArchitect.Platforms.Unity.Lifecycle` | Unity Adapter | — | Requires runtime composition |

## Assemblies and dependency boundary

| Assembly | Owner kind | Source mode | Types | APIs |
|---|---|---|---:|---:|
| `UnityArchitect.Platforms.Unity.Lifecycle` | module | source-fallback | 2 | 5 |

Internal assembly references outside this owner:

- `UnityArchitect.Core`
- `UnityArchitect.Platforms.Unity.Bootstrap`
- `UnityArchitect.Platforms.Unity.Logging`
- `UnityArchitect.Platforms.Unity.Threading`
- `UnityArchitect.Systems.Logging`
- `UnityArchitect.Systems.Threading`

## Source and package adoption

Project-authored source boundaries observed in the inventory:

- `Assets/UnityArchitect/Modules/Lifecycle/Runtime`

Package specifications that include this owner's source:

| Package | Version | Description | Dependencies |
|---|---|---|---|
| `com.unityarchitect.lifecycle` | `0.1.0-beta.1` | Unity application callbacks, thread-safe lifecycle subscriptions, low-memory signaling, and deterministic shutdown for Unity Architect projects. | com.unityarchitect.core, com.unityarchitect.logging, com.unityarchitect.platforms.unity.bootstrap, com.unityarchitect.threading |

## Validation and lifecycle review boundary

| Candidate class | Count | Meaning |
|---|---:|---|
| `fresh-reference-candidate` | 0 | Fresh reference candidate |
| `missing` | 0 | No compiled-reference candidate |
| `passive-owning-contract-review` | 0 | Owning-contract review candidate |
| `provider-pending` | 5 | Provider/device review pending |
| `stale-reference-candidate` | 0 | Stale reference candidate |

Lifecycle-related types found by name (review candidates, not proof):

- None found by the bounded naming scan.

## Public API inventory

Each `api:<sha256>` value is a stable inventory identifier. Readiness is only a pointer to possible evidence.

| Stable API ID | Assembly | Declaring type | Kind | Visibility | Signature | Source | Readiness |
|---|---|---|---|---|---|---|---|
| `api:5dfb60e4724b14ddf1a46df8873d6a67764552a07eff03bcedade3d5804fafcb` | `UnityArchitect.Platforms.Unity.Lifecycle` | `UnityArchitect.Platforms.Unity.Lifecycle.IUnityLifecycle` | type | public | `public interface UnityArchitect.Platforms.Unity.Lifecycle.IUnityLifecycle` | `Assets/UnityArchitect/Modules/Lifecycle/Runtime/Unity/IUnityLifecycle.cs` | `provider-pending` |
| `api:64083487da86638742bc3e8b251323a52b6bde028723c7d7bd270b497b5edcb0` | `UnityArchitect.Platforms.Unity.Lifecycle` | `UnityArchitect.Platforms.Unity.Lifecycle.UnityLifecycleModule` | constructor | public | `public ctor(UnityApplicationContext context)` | `Assets/UnityArchitect/Modules/Lifecycle/Runtime/Unity/UnityLifecycleModule.cs` | `provider-pending` |
| `api:c95991f384cba5d21d720496ab7b83add3a8aa7f4bb23e9f7f129596a807b008` | `UnityArchitect.Platforms.Unity.Lifecycle` | `UnityArchitect.Platforms.Unity.Lifecycle.UnityLifecycleModule` | method | public | `public void ConfigureServices(ServiceCollection services)` | `Assets/UnityArchitect/Modules/Lifecycle/Runtime/Unity/UnityLifecycleModule.cs` | `provider-pending` |
| `api:ad9e77f192cb7dbfeb003cb35736b4bafe7061be2424cfd29500f224a450e13e` | `UnityArchitect.Platforms.Unity.Lifecycle` | `UnityArchitect.Platforms.Unity.Lifecycle.UnityLifecycleModule` | property | public | `public IReadOnlyList&lt;Type&gt; Dependencies { get; }` | `Assets/UnityArchitect/Modules/Lifecycle/Runtime/Unity/UnityLifecycleModule.cs` | `provider-pending` |
| `api:2318db41e92921153c6cdc95d2856be09ae61289b9f6dd7dc0e15e724d87d91e` | `UnityArchitect.Platforms.Unity.Lifecycle` | `UnityArchitect.Platforms.Unity.Lifecycle.UnityLifecycleModule` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Lifecycle.UnityLifecycleModule : IModule` | `Assets/UnityArchitect/Modules/Lifecycle/Runtime/Unity/UnityLifecycleModule.cs` | `provider-pending` |

## Deferred work

Promote individual APIs or this module only after the canonical coverage ledger records the owning contract and current evidence. Provider/device boundaries and missing candidates remain explicit; this generated file never changes those semantic decisions.
