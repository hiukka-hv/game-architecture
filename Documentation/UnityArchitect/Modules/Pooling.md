---
document_id: "UA-MODULE-POOLING"
title: "Pooling"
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
  - "Assets/UnityArchitect/Modules/Pooling/README.md"
---
# Pooling

Engine-independent object pools and ownership-safe Addressables GameObject pooling with explicit scene or application lifecycle integration for Unity Architect projects.

## Evidence classification

- Curated ledger status: **Inventory Pending**.
- Inventory campaign: `3`.
- Public types: **6**.
- Public API entries: **15**.
- API inventory proves surface identity only. Candidate references below are navigation evidence, not behavioral verification.
- Canonical operational guide: [Assets/UnityArchitect/Modules/Pooling/README.md](../../../Assets/UnityArchitect/Modules/Pooling/README.md).
- Coverage ledger: [module-public-api-coverage-ledger.md](../../../.agents/knowledge/module-public-api-coverage-ledger.md).

## Runtime composition records

| Module type | Assembly | Layer | Declared module dependencies | Status |
|---|---|---|---|---|
| `UnityArchitect.Platforms.Unity.Pooling.UnityGameObjectPoolModule` | `UnityArchitect.Platforms.Unity.Pooling` | Unity Adapter | — | Requires runtime composition |
| `UnityArchitect.Systems.Pooling.PoolingModule` | `UnityArchitect.Systems.Pooling` | Engine Independent | — | Captured |

## Assemblies and dependency boundary

| Assembly | Owner kind | Source mode | Types | APIs |
|---|---|---|---:|---:|
| `UnityArchitect.Platforms.Unity.Pooling` | module | source-fallback | 3 | 9 |
| `UnityArchitect.Systems.Pooling` | module | source-fallback | 3 | 6 |

Internal assembly references outside this owner:

- `UnityArchitect.Core`
- `UnityArchitect.Platforms.Unity.Bootstrap`
- `UnityArchitect.Platforms.Unity.Resource`
- `UnityArchitect.Platforms.Unity.Scene`
- `UnityArchitect.Platforms.Unity.Threading`
- `UnityArchitect.Systems.Threading`

## Source and package adoption

Project-authored source boundaries observed in the inventory:

- `Assets/UnityArchitect/Modules/Pooling/Runtime`

Package specifications that include this owner's source:

| Package | Version | Description | Dependencies |
|---|---|---|---|
| `com.unityarchitect.pooling` | `0.1.0-beta.2` | Engine-independent object pools and ownership-safe Addressables GameObject pooling with explicit scene or application lifecycle integration for Unity Architect projects. | com.unityarchitect.core, com.unityarchitect.platforms.unity.bootstrap, com.unityarchitect.resource, com.unityarchitect.scene, com.unityarchitect.threading |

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
| `api:67559cc4ab1d74aafa6bd49fa2eda571e762ff15460b5156d957cb5b33c1e0be` | `UnityArchitect.Platforms.Unity.Pooling` | `UnityArchitect.Platforms.Unity.Pooling.IUnityGameObjectPoolService` | field | public | `public const int DefaultMaximumRetained = 32` | `Assets/UnityArchitect/Modules/Pooling/Runtime/Unity/IUnityGameObjectPoolService.cs` | `provider-pending` |
| `api:fd4f26c608cf6a497eccc2be5de40d09c4c74a5361a7e30dc600b525d2d09d4d` | `UnityArchitect.Platforms.Unity.Pooling` | `UnityArchitect.Platforms.Unity.Pooling.IUnityGameObjectPoolService` | type | public | `public interface UnityArchitect.Platforms.Unity.Pooling.IUnityGameObjectPoolService` | `Assets/UnityArchitect/Modules/Pooling/Runtime/Unity/IUnityGameObjectPoolService.cs` | `provider-pending` |
| `api:8efa7fabb6401cb414c3d90b3411ecfc87b137db89ff602dd31c72a169192acf` | `UnityArchitect.Platforms.Unity.Pooling` | `UnityArchitect.Platforms.Unity.Pooling.UnityGameObjectPoolModule` | constructor | public | `public ctor(UnityApplicationContext context)` | `Assets/UnityArchitect/Modules/Pooling/Runtime/Unity/UnityGameObjectPoolModule.cs` | `provider-pending` |
| `api:97805f72e82207a3d7ed8baba16c8ada2efff4e099d3dbab2e417a784ed0d51e` | `UnityArchitect.Platforms.Unity.Pooling` | `UnityArchitect.Platforms.Unity.Pooling.UnityGameObjectPoolModule` | method | public | `public void ConfigureServices(ServiceCollection services)` | `Assets/UnityArchitect/Modules/Pooling/Runtime/Unity/UnityGameObjectPoolModule.cs` | `provider-pending` |
| `api:2ca31da35c6e9bff6112b3c00fb1d10380fb2b1ed5aee2d323e6783697154740` | `UnityArchitect.Platforms.Unity.Pooling` | `UnityArchitect.Platforms.Unity.Pooling.UnityGameObjectPoolModule` | property | public | `public IReadOnlyList&lt;Type&gt; Dependencies { get; }` | `Assets/UnityArchitect/Modules/Pooling/Runtime/Unity/UnityGameObjectPoolModule.cs` | `provider-pending` |
| `api:07dfc0b60f4086b936cc0f1053aa8da51d84bd896612016039080bafb397e513` | `UnityArchitect.Platforms.Unity.Pooling` | `UnityArchitect.Platforms.Unity.Pooling.UnityGameObjectPoolModule` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Pooling.UnityGameObjectPoolModule : IModule` | `Assets/UnityArchitect/Modules/Pooling/Runtime/Unity/UnityGameObjectPoolModule.cs` | `provider-pending` |
| `api:fcc5b4bf6f9605647a836ae56d46c213c183d2e066a08c5edbf707dc56e4e283` | `UnityArchitect.Platforms.Unity.Pooling` | `UnityArchitect.Platforms.Unity.Pooling.UnityGameObjectPoolServiceCollectionExtensions` | method | public | `public static ServiceCollection AddSceneScopedUnityGameObjectPooling(this ServiceCollection services, Transform root)` | `Assets/UnityArchitect/Modules/Pooling/Runtime/Unity/UnityGameObjectPoolServiceCollectionExtensions.cs` | `provider-pending` |
| `api:804c78a6b48f267e0ad94f19220883e36c6d12467699a9374780ad674c0ee8bc` | `UnityArchitect.Platforms.Unity.Pooling` | `UnityArchitect.Platforms.Unity.Pooling.UnityGameObjectPoolServiceCollectionExtensions` | method | public | `public static ServiceCollection AddUnityGameObjectPooling(this ServiceCollection services, Transform root)` | `Assets/UnityArchitect/Modules/Pooling/Runtime/Unity/UnityGameObjectPoolServiceCollectionExtensions.cs` | `provider-pending` |
| `api:8dd21dfe88d08347f744b2f1614d2e46bd1ff17de779d01e45f46eb12933d461` | `UnityArchitect.Platforms.Unity.Pooling` | `UnityArchitect.Platforms.Unity.Pooling.UnityGameObjectPoolServiceCollectionExtensions` | type | public | `public static class UnityArchitect.Platforms.Unity.Pooling.UnityGameObjectPoolServiceCollectionExtensions` | `Assets/UnityArchitect/Modules/Pooling/Runtime/Unity/UnityGameObjectPoolServiceCollectionExtensions.cs` | `provider-pending` |
| `api:4df40c02972aa3e29b8e56acfd55974cd844504e60415d7a7508fb8ea7fcc4c9` | `UnityArchitect.Systems.Pooling` | `UnityArchitect.Systems.Pooling.IObjectPoolFactory` | field | public | `public const int DefaultMaximumSize = 100` | `Assets/UnityArchitect/Modules/Pooling/Runtime/Domain/IObjectPool.cs` | `provider-pending` |
| `api:5e1a6a4f866406ff9b497d8d06a0eb2a1002081a5c2e04e82f05ddff5de02d60` | `UnityArchitect.Systems.Pooling` | `UnityArchitect.Systems.Pooling.IObjectPoolFactory` | type | public | `public interface UnityArchitect.Systems.Pooling.IObjectPoolFactory` | `Assets/UnityArchitect/Modules/Pooling/Runtime/Domain/IObjectPool.cs` | `provider-pending` |
| `api:38e05786143421f5167dbd4ffc746a841d6c4286d0ea3ec2e2cd005bc62a23f2` | `UnityArchitect.Systems.Pooling` | `UnityArchitect.Systems.Pooling.IObjectPool`1` | type | public | `public interface UnityArchitect.Systems.Pooling.IObjectPool`1 : IDisposable where T : class` | `Assets/UnityArchitect/Modules/Pooling/Runtime/Domain/IObjectPool.cs` | `provider-pending` |
| `api:0e5092ee4bca1d721ef2bab33a70c746207cdf921e8a97ecc718a0182dddb046` | `UnityArchitect.Systems.Pooling` | `UnityArchitect.Systems.Pooling.PoolingModule` | method | public | `public void ConfigureServices(ServiceCollection services)` | `Assets/UnityArchitect/Modules/Pooling/Runtime/Domain/PoolingModule.cs` | `provider-pending` |
| `api:b963c7c55a40b89fd7ef275c25308c138741d0e7268d1940849d9dc88e9e7625` | `UnityArchitect.Systems.Pooling` | `UnityArchitect.Systems.Pooling.PoolingModule` | property | public | `public IReadOnlyList&lt;Type&gt; Dependencies { get; }` | `Assets/UnityArchitect/Modules/Pooling/Runtime/Domain/PoolingModule.cs` | `provider-pending` |
| `api:cbf5bb98d2c00e590edd7a0da998cc4e4c3463f4cc2c00c207a7776e8e6bdece` | `UnityArchitect.Systems.Pooling` | `UnityArchitect.Systems.Pooling.PoolingModule` | type | public | `public sealed class UnityArchitect.Systems.Pooling.PoolingModule : IModule` | `Assets/UnityArchitect/Modules/Pooling/Runtime/Domain/PoolingModule.cs` | `provider-pending` |

## Deferred work

Promote individual APIs or this module only after the canonical coverage ledger records the owning contract and current evidence. Provider/device boundaries and missing candidates remain explicit; this generated file never changes those semantic decisions.
