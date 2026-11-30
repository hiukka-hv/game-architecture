---
document_id: "UA-MODULE-POOLING"
title: "Pooling"
document_type: "module"
status: "generated-current"
verification_level: "mixed-curated-and-inventory"
implementation_state: "Inventory Pending"
last_verified_at: "2026-11-30T15:31:35.8769130Z"
project_fingerprint: "a540e37557cc688d1ad21f3eb5877c13f4833c5212f7a8746d87349e4642ebf0"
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
- Public API entries: **33**.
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
| `UnityArchitect.Platforms.Unity.Pooling` | module | compiled-metadata | 3 | 19 |
| `UnityArchitect.Systems.Pooling` | module | compiled-metadata | 3 | 14 |

Internal assembly references outside this owner:

- `UnityArchitect.Core`
- `UnityArchitect.Platforms.Unity.Bootstrap`
- `UnityArchitect.Platforms.Unity.Lifecycle`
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
| `com.unityarchitect.pooling` | `0.1.0-beta.2` | Engine-independent object pools and ownership-safe Addressables GameObject pooling with explicit scene or application lifecycle integration for Unity Architect projects. | com.unityarchitect.core, com.unityarchitect.lifecycle, com.unityarchitect.platforms.unity.bootstrap, com.unityarchitect.resource, com.unityarchitect.scene, com.unityarchitect.threading |

## Validation and lifecycle review boundary

| Candidate class | Count | Meaning |
|---|---:|---|
| `fresh-reference-candidate` | 28 | Fresh reference candidate |
| `missing` | 1 | No compiled-reference candidate |
| `passive-owning-contract-review` | 4 | Owning-contract review candidate |
| `provider-pending` | 0 | Provider/device review pending |
| `stale-reference-candidate` | 0 | Stale reference candidate |

Lifecycle-related types found by name (review candidates, not proof):

- `UnityArchitect.Platforms.Unity.Pooling.IUnityGameObjectPoolService`

## Public API inventory

Each `api:<sha256>` value is a stable inventory identifier. Readiness is only a pointer to possible evidence.

| Stable API ID | Assembly | Declaring type | Kind | Visibility | Signature | Source | Readiness |
|---|---|---|---|---|---|---|---|
| `api:297ff86ce7051d37807ac07fe7cdc81fffc866c2a43ffa8649c11db451228a0c` | `UnityArchitect.Platforms.Unity.Pooling` | `UnityArchitect.Platforms.Unity.Pooling.IUnityGameObjectPoolService` | field | public | `public static const System.Int32 DefaultMaximumRetained = 32` | `Assets/UnityArchitect/Modules/Pooling/Runtime/Unity/IUnityGameObjectPoolService.cs` | `passive-owning-contract-review` |
| `api:4c035643baa785c5d08d83c064e9b3964a27ea43c6c9cd21b0dc7759c523a658` | `UnityArchitect.Platforms.Unity.Pooling` | `UnityArchitect.Platforms.Unity.Pooling.IUnityGameObjectPoolService` | method | public | `public abstract System.Boolean TryRent(System.String key, out UnityEngine.GameObject instance, UnityEngine.Transform parent = null, System.Int32 maximumRetained = 32, System.Boolean activateOnRent = true)` | `Assets/UnityArchitect/Modules/Pooling/Runtime/Unity/IUnityGameObjectPoolService.cs` | `fresh-reference-candidate` |
| `api:7d8a5d21a55c0f10851d59278ea24c0ea7afea927d5def34fc9e1ca40dda5515` | `UnityArchitect.Platforms.Unity.Pooling` | `UnityArchitect.Platforms.Unity.Pooling.IUnityGameObjectPoolService` | method | public | `public abstract System.Boolean TryReturn(UnityEngine.GameObject instance)` | `Assets/UnityArchitect/Modules/Pooling/Runtime/Unity/IUnityGameObjectPoolService.cs` | `fresh-reference-candidate` |
| `api:3eb8cfe49be6ae66b5e24daeab205728f3fedfdb0db95da51cdfdfbac3471e37` | `UnityArchitect.Platforms.Unity.Pooling` | `UnityArchitect.Platforms.Unity.Pooling.IUnityGameObjectPoolService` | method | public | `public abstract System.Threading.Tasks.Task ClearInactiveAsync(System.String key, System.Threading.CancellationToken cancellationToken = null)` | `Assets/UnityArchitect/Modules/Pooling/Runtime/Unity/IUnityGameObjectPoolService.cs` | `fresh-reference-candidate` |
| `api:1ad7479ed8a470d643456cfc02ca4f43d4417cded30289b7a8fcf23c84b91bee` | `UnityArchitect.Platforms.Unity.Pooling` | `UnityArchitect.Platforms.Unity.Pooling.IUnityGameObjectPoolService` | method | public | `public abstract System.Threading.Tasks.Task PreloadAsync(System.String key, System.Int32 count, System.Int32 maximumRetained = 32, System.Threading.CancellationToken cancellationToken = null)` | `Assets/UnityArchitect/Modules/Pooling/Runtime/Unity/IUnityGameObjectPoolService.cs` | `fresh-reference-candidate` |
| `api:b2c1dd539d772a332b1cf74a7512ecae19dfbcd47fa0ca12fdf4b837fe964a0d` | `UnityArchitect.Platforms.Unity.Pooling` | `UnityArchitect.Platforms.Unity.Pooling.IUnityGameObjectPoolService` | method | public | `public abstract System.Threading.Tasks.Task ReleaseAllAsync(System.Threading.CancellationToken cancellationToken = null)` | `Assets/UnityArchitect/Modules/Pooling/Runtime/Unity/IUnityGameObjectPoolService.cs` | `fresh-reference-candidate` |
| `api:f3f779ce44b4e47e0477860fd80a5c6d1b90467dbabb6d2206992d59509e7417` | `UnityArchitect.Platforms.Unity.Pooling` | `UnityArchitect.Platforms.Unity.Pooling.IUnityGameObjectPoolService` | method | public | `public abstract System.Threading.Tasks.Task ReturnAsync(UnityEngine.GameObject instance, System.Threading.CancellationToken cancellationToken = null)` | `Assets/UnityArchitect/Modules/Pooling/Runtime/Unity/IUnityGameObjectPoolService.cs` | `fresh-reference-candidate` |
| `api:4c1e3d5a4e7c75188287dfe90eb364fd40147a2550f44384b39216c155e3ef0c` | `UnityArchitect.Platforms.Unity.Pooling` | `UnityArchitect.Platforms.Unity.Pooling.IUnityGameObjectPoolService` | method | public | `public abstract System.Threading.Tasks.Task&lt;UnityEngine.GameObject&gt; RentAsync(System.String key, UnityEngine.Transform parent = null, System.Int32 maximumRetained = 32, System.Threading.CancellationToken cancellationToken = null)` | `Assets/UnityArchitect/Modules/Pooling/Runtime/Unity/IUnityGameObjectPoolService.cs` | `fresh-reference-candidate` |
| `api:871ea28131b303cc029e72d2f04e9f0a4b1e41ce5f036887f4338e44dc84a607` | `UnityArchitect.Platforms.Unity.Pooling` | `UnityArchitect.Platforms.Unity.Pooling.IUnityGameObjectPoolService` | method | public | `public abstract System.Threading.Tasks.Task&lt;UnityEngine.GameObject&gt; RentInactiveAsync(System.String key, UnityEngine.Transform parent = null, System.Int32 maximumRetained = 32, System.Threading.CancellationToken cancellationToken = null)` | `Assets/UnityArchitect/Modules/Pooling/Runtime/Unity/IUnityGameObjectPoolService.cs` | `fresh-reference-candidate` |
| `api:ca3723bf65ed4d3d2678d1a8d0efb767ab328deb8199bfe47660ec1b0fb678b2` | `UnityArchitect.Platforms.Unity.Pooling` | `UnityArchitect.Platforms.Unity.Pooling.IUnityGameObjectPoolService` | property | public | ` abstractSystem.Int32 InstanceCount { public get; }` | `Assets/UnityArchitect/Modules/Pooling/Runtime/Unity/IUnityGameObjectPoolService.cs` | `fresh-reference-candidate` |
| `api:308b7b151aaf1e82f72681a7dbe9a043f37596727255215ac8da7e4300250d7d` | `UnityArchitect.Platforms.Unity.Pooling` | `UnityArchitect.Platforms.Unity.Pooling.IUnityGameObjectPoolService` | property | public | ` abstractSystem.Int32 PoolCount { public get; }` | `Assets/UnityArchitect/Modules/Pooling/Runtime/Unity/IUnityGameObjectPoolService.cs` | `fresh-reference-candidate` |
| `api:4415f3c710abbb12c6f398e087900cf665715e9ec16e8b83d9fdc3a0671d4198` | `UnityArchitect.Platforms.Unity.Pooling` | `UnityArchitect.Platforms.Unity.Pooling.IUnityGameObjectPoolService` | type | public | `public abstract interface UnityArchitect.Platforms.Unity.Pooling.IUnityGameObjectPoolService` | `Assets/UnityArchitect/Modules/Pooling/Runtime/Unity/IUnityGameObjectPoolService.cs` | `fresh-reference-candidate` |
| `api:f756466cad798e600720db8ef089c812a6a9c9e52f0654d305de4bb37a0d2b7c` | `UnityArchitect.Platforms.Unity.Pooling` | `UnityArchitect.Platforms.Unity.Pooling.UnityGameObjectPoolModule` | constructor | public | `public ctor(UnityArchitect.Platforms.Unity.Bootstrap.UnityApplicationContext context)` | `Assets/UnityArchitect/Modules/Pooling/Runtime/Unity/UnityGameObjectPoolModule.cs` | `fresh-reference-candidate` |
| `api:573726897b1caaf93918cf15c23552f28cb98514851c0e39159ad14d5d4597fb` | `UnityArchitect.Platforms.Unity.Pooling` | `UnityArchitect.Platforms.Unity.Pooling.UnityGameObjectPoolModule` | method | public | `public sealed override System.Void ConfigureServices(UnityArchitect.Core.DependencyInjection.ServiceCollection services)` | `Assets/UnityArchitect/Modules/Pooling/Runtime/Unity/UnityGameObjectPoolModule.cs` | `missing` |
| `api:ce0e024b22bf5a635af63fbf86dab98974663a1796abccc56909234e1aa9d573` | `UnityArchitect.Platforms.Unity.Pooling` | `UnityArchitect.Platforms.Unity.Pooling.UnityGameObjectPoolModule` | property | public | ` sealed overrideSystem.Collections.Generic.IReadOnlyList&lt;System.Type&gt; Dependencies { public get; }` | `Assets/UnityArchitect/Modules/Pooling/Runtime/Unity/UnityGameObjectPoolModule.cs` | `passive-owning-contract-review` |
| `api:ee61c2162724f7dc1e40cc88614f1b21b76d8193b91ffed3af34837fde0519c8` | `UnityArchitect.Platforms.Unity.Pooling` | `UnityArchitect.Platforms.Unity.Pooling.UnityGameObjectPoolModule` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Pooling.UnityGameObjectPoolModule : UnityArchitect.Core.Modules.IModule` | `Assets/UnityArchitect/Modules/Pooling/Runtime/Unity/UnityGameObjectPoolModule.cs` | `fresh-reference-candidate` |
| `api:d5bdc7b8e79bf052409aca40809566073d857f09737c6957b26a59e0c3ab2e70` | `UnityArchitect.Platforms.Unity.Pooling` | `UnityArchitect.Platforms.Unity.Pooling.UnityGameObjectPoolServiceCollectionExtensions` | method | public | `public static UnityArchitect.Core.DependencyInjection.ServiceCollection AddSceneScopedUnityGameObjectPooling(UnityArchitect.Core.DependencyInjection.ServiceCollection services, UnityEngine.Transform root)` | `Assets/UnityArchitect/Modules/Pooling/Runtime/Unity/UnityGameObjectPoolServiceCollectionExtensions.cs` | `fresh-reference-candidate` |
| `api:91851267e126ded8bdf954c3de8ee3ccba37169701502b06475dd052bcb5e270` | `UnityArchitect.Platforms.Unity.Pooling` | `UnityArchitect.Platforms.Unity.Pooling.UnityGameObjectPoolServiceCollectionExtensions` | method | public | `public static UnityArchitect.Core.DependencyInjection.ServiceCollection AddUnityGameObjectPooling(UnityArchitect.Core.DependencyInjection.ServiceCollection services, UnityEngine.Transform root)` | `Assets/UnityArchitect/Modules/Pooling/Runtime/Unity/UnityGameObjectPoolServiceCollectionExtensions.cs` | `fresh-reference-candidate` |
| `api:8dd21dfe88d08347f744b2f1614d2e46bd1ff17de779d01e45f46eb12933d461` | `UnityArchitect.Platforms.Unity.Pooling` | `UnityArchitect.Platforms.Unity.Pooling.UnityGameObjectPoolServiceCollectionExtensions` | type | public | `public static class UnityArchitect.Platforms.Unity.Pooling.UnityGameObjectPoolServiceCollectionExtensions` | `Assets/UnityArchitect/Modules/Pooling/Runtime/Unity/UnityGameObjectPoolServiceCollectionExtensions.cs` | `fresh-reference-candidate` |
| `api:b1ff040d679c03f939d37f9c9609dab6650b841592326053eb80f982d09c6582` | `UnityArchitect.Systems.Pooling` | `UnityArchitect.Systems.Pooling.IObjectPoolFactory` | field | public | `public static const System.Int32 DefaultMaximumSize = 100` | `` | `passive-owning-contract-review` |
| `api:a5179fc02a1323d286dcb725676067c1aacea42279acf3471b099a900f51c5b6` | `UnityArchitect.Systems.Pooling` | `UnityArchitect.Systems.Pooling.IObjectPoolFactory` | method | public | `public abstract UnityArchitect.Systems.Pooling.IObjectPool&lt;!!0&gt; Create&lt;T&gt;(System.Func&lt;!!0&gt; create, System.Action&lt;!!0&gt; onRent = null, System.Action&lt;!!0&gt; onReturn = null, System.Action&lt;!!0&gt; onDestroy = null, System.Int32 initialCapacity = 0, System.Int32 maximumSize = 100) where T : class` | `` | `fresh-reference-candidate` |
| `api:716802cac7d959cae89d3d3ef0ed57ffb1718868a2fedfbd9dbde96dec0b0095` | `UnityArchitect.Systems.Pooling` | `UnityArchitect.Systems.Pooling.IObjectPoolFactory` | type | public | `public abstract interface UnityArchitect.Systems.Pooling.IObjectPoolFactory` | `` | `fresh-reference-candidate` |
| `api:9b6902832879300b6dc55daad273cfd736c77bdc8cd23605141dd9891459f7ab` | `UnityArchitect.Systems.Pooling` | `UnityArchitect.Systems.Pooling.IObjectPool`1` | method | public | `public abstract !0 Rent()` | `` | `fresh-reference-candidate` |
| `api:1f3280c18a66154de55fe8b12fb579657952875b46a5c70180e340d69638ed66` | `UnityArchitect.Systems.Pooling` | `UnityArchitect.Systems.Pooling.IObjectPool`1` | method | public | `public abstract System.Void Clear()` | `` | `fresh-reference-candidate` |
| `api:9edd7d3dc20d7cd7ef08cb0940c9aa41b586e2be61d6b0a709a75a5584bda742` | `UnityArchitect.Systems.Pooling` | `UnityArchitect.Systems.Pooling.IObjectPool`1` | method | public | `public abstract System.Void Return(!0 item)` | `` | `fresh-reference-candidate` |
| `api:a6150dbe4b807016fec5b79ec1767ff9f0da1836022ed49e168319a94400adb5` | `UnityArchitect.Systems.Pooling` | `UnityArchitect.Systems.Pooling.IObjectPool`1` | property | public | ` abstractSystem.Int32 CountActive { public get; }` | `` | `fresh-reference-candidate` |
| `api:1465660e4e17b26eabcf849131b80f82d8b23567a0b06f06b200aac659ba0159` | `UnityArchitect.Systems.Pooling` | `UnityArchitect.Systems.Pooling.IObjectPool`1` | property | public | ` abstractSystem.Int32 CountAll { public get; }` | `` | `fresh-reference-candidate` |
| `api:dbad6bd0e3487d4bf19b8e0d0d4c7bd75d1f3a618b27f7fcc0b307ed7c7bc7cc` | `UnityArchitect.Systems.Pooling` | `UnityArchitect.Systems.Pooling.IObjectPool`1` | property | public | ` abstractSystem.Int32 CountInactive { public get; }` | `` | `fresh-reference-candidate` |
| `api:7d9e76b3bba75f67ac5a16a6f054e2ca21fec1ce0875abaa360d28b88bf885c6` | `UnityArchitect.Systems.Pooling` | `UnityArchitect.Systems.Pooling.IObjectPool`1` | type | public | `public abstract interface UnityArchitect.Systems.Pooling.IObjectPool`1 : System.IDisposable where T : class` | `` | `fresh-reference-candidate` |
| `api:ecf0e4edfa482d445614cae8bcf0675d6719a4033ea35af38f3bbfb22fb6b0aa` | `UnityArchitect.Systems.Pooling` | `UnityArchitect.Systems.Pooling.PoolingModule` | constructor | public | `public ctor()` | `Assets/UnityArchitect/Modules/Pooling/Runtime/Domain/PoolingModule.cs` | `fresh-reference-candidate` |
| `api:27d92e3d238b1ba4b4cb6cabf56fc0611254ac9eaf47d6f89cf088d578d92d8c` | `UnityArchitect.Systems.Pooling` | `UnityArchitect.Systems.Pooling.PoolingModule` | method | public | `public sealed override System.Void ConfigureServices(UnityArchitect.Core.DependencyInjection.ServiceCollection services)` | `Assets/UnityArchitect/Modules/Pooling/Runtime/Domain/PoolingModule.cs` | `fresh-reference-candidate` |
| `api:832f7adff5e67b80ddec64f007a0f4829f1568c3b7348c72bfa08abe0cbd07af` | `UnityArchitect.Systems.Pooling` | `UnityArchitect.Systems.Pooling.PoolingModule` | property | public | ` sealed overrideSystem.Collections.Generic.IReadOnlyList&lt;System.Type&gt; Dependencies { public get; }` | `Assets/UnityArchitect/Modules/Pooling/Runtime/Domain/PoolingModule.cs` | `passive-owning-contract-review` |
| `api:034ed169272a0a1d962d133defc5ba7867b43aa4889a06ac6fba558452f49a7c` | `UnityArchitect.Systems.Pooling` | `UnityArchitect.Systems.Pooling.PoolingModule` | type | public | `public sealed class UnityArchitect.Systems.Pooling.PoolingModule : UnityArchitect.Core.Modules.IModule` | `Assets/UnityArchitect/Modules/Pooling/Runtime/Domain/PoolingModule.cs` | `fresh-reference-candidate` |

## Deferred work

Promote individual APIs or this module only after the canonical coverage ledger records the owning contract and current evidence. Provider/device boundaries and missing candidates remain explicit; this generated file never changes those semantic decisions.
