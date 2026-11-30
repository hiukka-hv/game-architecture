---
document_id: "UA-MODULE-RESOURCE"
title: "Resource"
document_type: "module"
status: "generated-current"
verification_level: "mixed-curated-and-inventory"
implementation_state: "Evidence Mapping"
last_verified_at: "2026-11-30T15:31:35.8769130Z"
project_fingerprint: "a540e37557cc688d1ad21f3eb5877c13f4833c5212f7a8746d87349e4642ebf0"
source_scope:
  - ".agents/knowledge/foundation-public-api-inventory.json"
  - ".agents/knowledge/foundation-public-api-evidence-candidates.json"
  - ".agents/knowledge/module-public-api-coverage-ledger.md"
  - "Library/UnityArchitect/Architecture/manifest.json"
  - "Assets/UnityArchitect/Modules/Resource/README.md"
---
# Resource

Engine-independent resource ownership contracts, Addressables-backed Unity loading and instantiation, explicit handle cleanup, and leak diagnostics for Unity Architect projects.

## Evidence classification

- Curated ledger status: **Evidence Mapping**.
- Inventory campaign: `2`.
- Public types: **13**.
- Public API entries: **46**.
- API inventory proves surface identity only. Candidate references below are navigation evidence, not behavioral verification.
- Canonical operational guide: [Assets/UnityArchitect/Modules/Resource/README.md](../../../Assets/UnityArchitect/Modules/Resource/README.md).
- Coverage ledger: [module-public-api-coverage-ledger.md](../../../.agents/knowledge/module-public-api-coverage-ledger.md).

## Runtime composition records

| Module type | Assembly | Layer | Declared module dependencies | Status |
|---|---|---|---|---|
| `UnityArchitect.Platforms.Unity.Resource.UnityResourceModule` | `UnityArchitect.Platforms.Unity.Resource` | Unity Adapter | UnityArchitect.Platforms.Unity.Threading.UnityMainThreadModule, UnityArchitect.Systems.Resource.ResourceModule | Captured |
| `UnityArchitect.Systems.Resource.ResourceModule` | `UnityArchitect.Systems.Resource` | Engine Independent | — | Captured |

## Assemblies and dependency boundary

| Assembly | Owner kind | Source mode | Types | APIs |
|---|---|---|---:|---:|
| `UnityArchitect.Platforms.Unity.Resource` | module | compiled-metadata | 7 | 26 |
| `UnityArchitect.Platforms.Unity.Resource.Editor` | module | compiled-metadata | 1 | 4 |
| `UnityArchitect.Systems.Resource` | module | compiled-metadata | 5 | 16 |

Internal assembly references outside this owner:

- `UnityArchitect.Core`
- `UnityArchitect.Platforms.Unity.EditorUi`
- `UnityArchitect.Platforms.Unity.Lifecycle`
- `UnityArchitect.Platforms.Unity.Threading`
- `UnityArchitect.Systems.Threading`

## Source and package adoption

Project-authored source boundaries observed in the inventory:

- `Assets/UnityArchitect/Modules/Resource/Editor`
- `Assets/UnityArchitect/Modules/Resource/Runtime`

Package specifications that include this owner's source:

| Package | Version | Description | Dependencies |
|---|---|---|---|
| `com.unityarchitect.resource` | `0.1.0-beta.3` | Engine-independent resource ownership contracts, Addressables-backed Unity loading and instantiation, explicit handle cleanup, and leak diagnostics for Unity Architect projects. | com.unity.addressables, com.unityarchitect.core, com.unityarchitect.editor-ui, com.unityarchitect.lifecycle, com.unityarchitect.threading |

## Validation and lifecycle review boundary

| Candidate class | Count | Meaning |
|---|---:|---|
| `fresh-reference-candidate` | 38 | Fresh reference candidate |
| `missing` | 7 | No compiled-reference candidate |
| `passive-owning-contract-review` | 1 | Owning-contract review candidate |
| `provider-pending` | 0 | Provider/device review pending |
| `stale-reference-candidate` | 0 | Stale reference candidate |

Lifecycle-related types found by name (review candidates, not proof):

- `UnityArchitect.Platforms.Unity.Resource.IUnityAssetMemory`
- `UnityArchitect.Platforms.Unity.Resource.IUnityResourceInstanceHandle`
- `UnityArchitect.Platforms.Unity.Resource.IUnityResourceService`
- `UnityArchitect.Platforms.Unity.Resource.UnityResourceServiceExtensions`
- `UnityArchitect.Systems.Resource.IResourceHandle`
- `UnityArchitect.Systems.Resource.IResourceLoader`
- `UnityArchitect.Systems.Resource.IResourceService`

## Public API inventory

Each `api:<sha256>` value is a stable inventory identifier. Readiness is only a pointer to possible evidence.

| Stable API ID | Assembly | Declaring type | Kind | Visibility | Signature | Source | Readiness |
|---|---|---|---|---|---|---|---|
| `api:dd12ef6e11f36baac0276d474002ca919d94db1bc5bef53e9fad949e4fbbd486` | `UnityArchitect.Platforms.Unity.Resource` | `UnityArchitect.Platforms.Unity.Resource.IUnityAssetMemory` | method | public | `public abstract System.Threading.Tasks.Task UnloadUnusedAssetsAsync(System.Threading.CancellationToken cancellationToken = null)` | `Assets/UnityArchitect/Modules/Resource/Runtime/Unity/IUnityAssetMemory.cs` | `fresh-reference-candidate` |
| `api:04cc3f69bfb22573d23387c58c5a3efa6fbb8a53b1c56e315da84423fe91b249` | `UnityArchitect.Platforms.Unity.Resource` | `UnityArchitect.Platforms.Unity.Resource.IUnityAssetMemory` | type | public | `public abstract interface UnityArchitect.Platforms.Unity.Resource.IUnityAssetMemory` | `Assets/UnityArchitect/Modules/Resource/Runtime/Unity/IUnityAssetMemory.cs` | `fresh-reference-candidate` |
| `api:0474449c63523c7d73fb69cd9ce0a00c17cfa72582796a741ef4ad9c3bddf0d2` | `UnityArchitect.Platforms.Unity.Resource` | `UnityArchitect.Platforms.Unity.Resource.IUnityResourceDiagnostics` | property | public | ` abstractSystem.Int32 ActiveAssetHandleCount { public get; }` | `Assets/UnityArchitect/Modules/Resource/Runtime/Unity/IUnityResourceDiagnostics.cs` | `fresh-reference-candidate` |
| `api:90f9f6b428ba09dbbca49870049cd4f74b8726f8d72edc381778d06e63e9cb88` | `UnityArchitect.Platforms.Unity.Resource` | `UnityArchitect.Platforms.Unity.Resource.IUnityResourceDiagnostics` | property | public | ` abstractSystem.Int32 ActiveInstanceCount { public get; }` | `Assets/UnityArchitect/Modules/Resource/Runtime/Unity/IUnityResourceDiagnostics.cs` | `fresh-reference-candidate` |
| `api:f506c5e53516b8c0fc7b183a910e38fcd1e45899a04bea896087058e41568518` | `UnityArchitect.Platforms.Unity.Resource` | `UnityArchitect.Platforms.Unity.Resource.IUnityResourceDiagnostics` | type | public | `public abstract interface UnityArchitect.Platforms.Unity.Resource.IUnityResourceDiagnostics` | `Assets/UnityArchitect/Modules/Resource/Runtime/Unity/IUnityResourceDiagnostics.cs` | `fresh-reference-candidate` |
| `api:394a86bf3e85e143eef8f76b7dc6c9a35766562ab4a23dcf6b77f441c2d28ec3` | `UnityArchitect.Platforms.Unity.Resource` | `UnityArchitect.Platforms.Unity.Resource.IUnityResourceInstanceHandle` | method | public | `public abstract System.Void Release()` | `Assets/UnityArchitect/Modules/Resource/Runtime/Unity/IUnityResourceInstanceHandle.cs` | `fresh-reference-candidate` |
| `api:54b0f5015c2454f4874e39d80d41b89a4c4de1d40338ace2679844f97d6ec354` | `UnityArchitect.Platforms.Unity.Resource` | `UnityArchitect.Platforms.Unity.Resource.IUnityResourceInstanceHandle` | property | public | ` abstractSystem.Boolean IsReleased { public get; }` | `Assets/UnityArchitect/Modules/Resource/Runtime/Unity/IUnityResourceInstanceHandle.cs` | `fresh-reference-candidate` |
| `api:f0c7158445f605f830d963cbb74e4d890d043c305eb14edf342912ec8cc3fee2` | `UnityArchitect.Platforms.Unity.Resource` | `UnityArchitect.Platforms.Unity.Resource.IUnityResourceInstanceHandle` | property | public | ` abstractSystem.String Key { public get; }` | `Assets/UnityArchitect/Modules/Resource/Runtime/Unity/IUnityResourceInstanceHandle.cs` | `fresh-reference-candidate` |
| `api:8f261e8efeb64bcb2afa32f34cb339cf94f445cf7e1a077ea918a45ce11756c0` | `UnityArchitect.Platforms.Unity.Resource` | `UnityArchitect.Platforms.Unity.Resource.IUnityResourceInstanceHandle` | property | public | ` abstractUnityEngine.GameObject Instance { public get; }` | `Assets/UnityArchitect/Modules/Resource/Runtime/Unity/IUnityResourceInstanceHandle.cs` | `fresh-reference-candidate` |
| `api:5b3cc3bea2651e522d9fccfbfb827234e1be20a6a9702fdb9287284fd439705e` | `UnityArchitect.Platforms.Unity.Resource` | `UnityArchitect.Platforms.Unity.Resource.IUnityResourceInstanceHandle` | type | public | `public abstract interface UnityArchitect.Platforms.Unity.Resource.IUnityResourceInstanceHandle : System.IDisposable` | `Assets/UnityArchitect/Modules/Resource/Runtime/Unity/IUnityResourceInstanceHandle.cs` | `fresh-reference-candidate` |
| `api:12797e650791d342562fc95ce5ce31be183b765ccbb075ea49e34a2887b2ee9c` | `UnityArchitect.Platforms.Unity.Resource` | `UnityArchitect.Platforms.Unity.Resource.IUnityResourceService` | method | public | `public abstract System.Threading.Tasks.Task&lt;UnityArchitect.Platforms.Unity.Resource.IUnityResourceInstanceHandle&gt; InstantiateHandleAsync(System.String key, UnityEngine.Transform parent = null, System.Boolean instantiateInWorldSpace = false, System.Threading.CancellationToken cancellationToken = null)` | `Assets/UnityArchitect/Modules/Resource/Runtime/Unity/IUnityResourceService.cs` | `fresh-reference-candidate` |
| `api:4f56b5f57407e6c22d4654c3080742cf71ba7169d3440fc01f75bb3c3475bd0f` | `UnityArchitect.Platforms.Unity.Resource` | `UnityArchitect.Platforms.Unity.Resource.IUnityResourceService` | method | public | `public abstract System.Threading.Tasks.Task&lt;UnityEngine.GameObject&gt; InstantiateAsync(System.String key, UnityEngine.Transform parent = null, System.Boolean instantiateInWorldSpace = false, System.Threading.CancellationToken cancellationToken = null)` | `Assets/UnityArchitect/Modules/Resource/Runtime/Unity/IUnityResourceService.cs` | `missing` |
| `api:b30dfca6986156302b8038ffe2b4f48ee26c3d6c5cc834d0dfe9efbb118269ea` | `UnityArchitect.Platforms.Unity.Resource` | `UnityArchitect.Platforms.Unity.Resource.IUnityResourceService` | method | public | `public abstract System.Void ReleaseInstance(UnityEngine.GameObject instance)` | `Assets/UnityArchitect/Modules/Resource/Runtime/Unity/IUnityResourceService.cs` | `missing` |
| `api:56868d5319778e902613eb6ac2dd6033ef7fb9e85c5c74719fa75b563c4316af` | `UnityArchitect.Platforms.Unity.Resource` | `UnityArchitect.Platforms.Unity.Resource.IUnityResourceService` | type | public | `public abstract interface UnityArchitect.Platforms.Unity.Resource.IUnityResourceService` | `Assets/UnityArchitect/Modules/Resource/Runtime/Unity/IUnityResourceService.cs` | `fresh-reference-candidate` |
| `api:430744de1abc2de2e9bf46a0406ee08c040cd9c08f05a5e8b2d702073c633cb1` | `UnityArchitect.Platforms.Unity.Resource` | `UnityArchitect.Platforms.Unity.Resource.ResourceAddressAttribute` | constructor | public | `public ctor(System.Type assetType, System.String addressPrefix = null)` | `Assets/UnityArchitect/Modules/Resource/Runtime/Unity/ResourceAddressAttribute.cs` | `fresh-reference-candidate` |
| `api:1f5e0557cbe87521de434c752a7ff0ce0026810ade25ae2edd7b94e302c81b0d` | `UnityArchitect.Platforms.Unity.Resource` | `UnityArchitect.Platforms.Unity.Resource.ResourceAddressAttribute` | property | public | `System.String AddressPrefix { public get; }` | `Assets/UnityArchitect/Modules/Resource/Runtime/Unity/ResourceAddressAttribute.cs` | `fresh-reference-candidate` |
| `api:540e0837180d867c88dc4931edbb6403cc9473334a1af76e9fbeff8bdeae9715` | `UnityArchitect.Platforms.Unity.Resource` | `UnityArchitect.Platforms.Unity.Resource.ResourceAddressAttribute` | property | public | `System.Type AssetType { public get; }` | `Assets/UnityArchitect/Modules/Resource/Runtime/Unity/ResourceAddressAttribute.cs` | `fresh-reference-candidate` |
| `api:7dafd36d0f6c057315f3a9fdcef5f10201e22ff9ce42562bb5c1e163c5f6bc2c` | `UnityArchitect.Platforms.Unity.Resource` | `UnityArchitect.Platforms.Unity.Resource.ResourceAddressAttribute` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Resource.ResourceAddressAttribute : UnityEngine.PropertyAttribute` | `Assets/UnityArchitect/Modules/Resource/Runtime/Unity/ResourceAddressAttribute.cs` | `fresh-reference-candidate` |
| `api:4b86cd1b1821516301bc760c03c59563ae41ec6688445fe6d257a0c9a7af7661` | `UnityArchitect.Platforms.Unity.Resource` | `UnityArchitect.Platforms.Unity.Resource.UnityResourceModule` | constructor | public | `public ctor()` | `Assets/UnityArchitect/Modules/Resource/Runtime/Unity/UnityResourceModule.cs` | `fresh-reference-candidate` |
| `api:5280d7a4c9419605f6b348c319b0601446155a295c7841d169405d1a7e868234` | `UnityArchitect.Platforms.Unity.Resource` | `UnityArchitect.Platforms.Unity.Resource.UnityResourceModule` | method | public | `public sealed override System.Void ConfigureServices(UnityArchitect.Core.DependencyInjection.ServiceCollection services)` | `Assets/UnityArchitect/Modules/Resource/Runtime/Unity/UnityResourceModule.cs` | `fresh-reference-candidate` |
| `api:df7a063b6a91b0f6d0e71d60728495224654f52b601c0919a452179f73be6fea` | `UnityArchitect.Platforms.Unity.Resource` | `UnityArchitect.Platforms.Unity.Resource.UnityResourceModule` | property | public | ` sealed overrideSystem.Collections.Generic.IReadOnlyList&lt;System.Type&gt; Dependencies { public get; }` | `Assets/UnityArchitect/Modules/Resource/Runtime/Unity/UnityResourceModule.cs` | `fresh-reference-candidate` |
| `api:a187d3801699be92bc9d71c6fd23112e169dd91017e4529430cd37edb4a35d1c` | `UnityArchitect.Platforms.Unity.Resource` | `UnityArchitect.Platforms.Unity.Resource.UnityResourceModule` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Resource.UnityResourceModule : UnityArchitect.Core.Modules.IModule` | `Assets/UnityArchitect/Modules/Resource/Runtime/Unity/UnityResourceModule.cs` | `fresh-reference-candidate` |
| `api:0991b0cbb967a9138e7b37b5d9562ebad7f121e3656b603b0388922e6c91ee54` | `UnityArchitect.Platforms.Unity.Resource` | `UnityArchitect.Platforms.Unity.Resource.UnityResourceServiceExtensions` | method | public | `public static System.Threading.Tasks.Task&lt;UnityEngine.GameObject&gt; InstantiateAsync(UnityArchitect.Platforms.Unity.Resource.IUnityResourceService resourceService, System.String key, System.Threading.CancellationToken cancellationToken = null)` | `Assets/UnityArchitect/Modules/Resource/Runtime/Unity/UnityResourceServiceExtensions.cs` | `fresh-reference-candidate` |
| `api:00d850fb09c92dd46cc26e0ebca10bfd2e27993c922794ac319b8848239b0e57` | `UnityArchitect.Platforms.Unity.Resource` | `UnityArchitect.Platforms.Unity.Resource.UnityResourceServiceExtensions` | method | public | `public static System.Threading.Tasks.Task&lt;UnityEngine.GameObject&gt; InstantiateAsync(UnityArchitect.Platforms.Unity.Resource.IUnityResourceService resourceService, System.String key, UnityEngine.Transform parent, System.Threading.CancellationToken cancellationToken = null)` | `Assets/UnityArchitect/Modules/Resource/Runtime/Unity/UnityResourceServiceExtensions.cs` | `fresh-reference-candidate` |
| `api:c9b6853533e39039776a0c7948d242f2f31531f12edb8d3c2dc1b104d95fc93d` | `UnityArchitect.Platforms.Unity.Resource` | `UnityArchitect.Platforms.Unity.Resource.UnityResourceServiceExtensions` | method | public | `public static System.Void ReleaseInstance(UnityArchitect.Platforms.Unity.Resource.IUnityResourceService resourceService, UnityEngine.Component component)` | `Assets/UnityArchitect/Modules/Resource/Runtime/Unity/UnityResourceServiceExtensions.cs` | `fresh-reference-candidate` |
| `api:6942fe32e7ec5600488d694ccf00aaaf5fa3b7cf3eac9b489cf74e8c2cf8f281` | `UnityArchitect.Platforms.Unity.Resource` | `UnityArchitect.Platforms.Unity.Resource.UnityResourceServiceExtensions` | type | public | `public static class UnityArchitect.Platforms.Unity.Resource.UnityResourceServiceExtensions` | `Assets/UnityArchitect/Modules/Resource/Runtime/Unity/UnityResourceServiceExtensions.cs` | `fresh-reference-candidate` |
| `api:12736b7dba675a8808eca41c6f17c18d0aab45d40586f727c4bfa10928d941a9` | `UnityArchitect.Platforms.Unity.Resource.Editor` | `UnityArchitect.Platforms.Unity.Resource.Editor.ResourceAddressPropertyDrawer` | constructor | public | `public ctor()` | `Assets/UnityArchitect/Modules/Resource/Editor/ResourceAddressPropertyDrawer.cs` | `missing` |
| `api:03c605d2a993768e140820245dc7ec47763247dd667da0a6c8dc8f9c37907320` | `UnityArchitect.Platforms.Unity.Resource.Editor` | `UnityArchitect.Platforms.Unity.Resource.Editor.ResourceAddressPropertyDrawer` | method | public | `public override System.Single GetPropertyHeight(UnityEditor.SerializedProperty property, UnityEngine.GUIContent label)` | `Assets/UnityArchitect/Modules/Resource/Editor/ResourceAddressPropertyDrawer.cs` | `missing` |
| `api:09c8779fde314529c46d773800a4041d693317227ef55430f23372efbf38830e` | `UnityArchitect.Platforms.Unity.Resource.Editor` | `UnityArchitect.Platforms.Unity.Resource.Editor.ResourceAddressPropertyDrawer` | method | public | `public override System.Void OnGUI(UnityEngine.Rect position, UnityEditor.SerializedProperty property, UnityEngine.GUIContent label)` | `Assets/UnityArchitect/Modules/Resource/Editor/ResourceAddressPropertyDrawer.cs` | `missing` |
| `api:4654e8bb728956eb903e23088b3d51277a3988fd6d230e6f5d8eb116d3927419` | `UnityArchitect.Platforms.Unity.Resource.Editor` | `UnityArchitect.Platforms.Unity.Resource.Editor.ResourceAddressPropertyDrawer` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Resource.Editor.ResourceAddressPropertyDrawer : UnityEditor.PropertyDrawer` | `Assets/UnityArchitect/Modules/Resource/Editor/ResourceAddressPropertyDrawer.cs` | `missing` |
| `api:f5e3a164b17f409d29e816f405395a5ca869014515cabcbcb404b1fa13af28e9` | `UnityArchitect.Systems.Resource` | `UnityArchitect.Systems.Resource.IResourceHandle` | method | public | `public abstract System.Void Release()` | `Assets/UnityArchitect/Modules/Resource/Runtime/Domain/IResourceHandle.cs` | `fresh-reference-candidate` |
| `api:73183bbf0264be9f78290e50893ae78596bbbd8b985868b3a495da7ec38ff0ef` | `UnityArchitect.Systems.Resource` | `UnityArchitect.Systems.Resource.IResourceHandle` | property | public | ` abstractSystem.Boolean IsReleased { public get; }` | `Assets/UnityArchitect/Modules/Resource/Runtime/Domain/IResourceHandle.cs` | `passive-owning-contract-review` |
| `api:5d5bafafbb30396f82e63a7ddf42b82227a5a9b62969de9052909f8186994701` | `UnityArchitect.Systems.Resource` | `UnityArchitect.Systems.Resource.IResourceHandle` | property | public | ` abstractSystem.Object Value { public get; }` | `Assets/UnityArchitect/Modules/Resource/Runtime/Domain/IResourceHandle.cs` | `fresh-reference-candidate` |
| `api:ad3b0c606aee148355a72827acd2fe32c26cdbc9be1853f9e42248133cc9edad` | `UnityArchitect.Systems.Resource` | `UnityArchitect.Systems.Resource.IResourceHandle` | property | public | ` abstractSystem.String Key { public get; }` | `Assets/UnityArchitect/Modules/Resource/Runtime/Domain/IResourceHandle.cs` | `fresh-reference-candidate` |
| `api:319d511bc79644a970d907fd36ddf808f8987873f458ce5cb2b1898578eb1c4a` | `UnityArchitect.Systems.Resource` | `UnityArchitect.Systems.Resource.IResourceHandle` | property | public | ` abstractSystem.Type ResourceType { public get; }` | `Assets/UnityArchitect/Modules/Resource/Runtime/Domain/IResourceHandle.cs` | `fresh-reference-candidate` |
| `api:0fb81b233cfba10ea80c72fc2ad79bf0edb3c2e56b647575a8c56fc08d0c04b0` | `UnityArchitect.Systems.Resource` | `UnityArchitect.Systems.Resource.IResourceHandle` | type | public | `public abstract interface UnityArchitect.Systems.Resource.IResourceHandle : System.IDisposable` | `Assets/UnityArchitect/Modules/Resource/Runtime/Domain/IResourceHandle.cs` | `fresh-reference-candidate` |
| `api:e2870690c31858a4579e0cc4f7f1b373fb0944e23c56ca4b86a85f9f5c6f802b` | `UnityArchitect.Systems.Resource` | `UnityArchitect.Systems.Resource.IResourceHandle`1` | property | public | ` abstract!0 Value { public get; }` | `` | `fresh-reference-candidate` |
| `api:a93829061f75fcf3cf274b0eba793fe840187c9be8eba39619c2914fa5205694` | `UnityArchitect.Systems.Resource` | `UnityArchitect.Systems.Resource.IResourceHandle`1` | type | public | `public abstract interface UnityArchitect.Systems.Resource.IResourceHandle`1 : System.IDisposable, UnityArchitect.Systems.Resource.IResourceHandle` | `` | `fresh-reference-candidate` |
| `api:58b0727f8adbf9a6f64c947c37abb38e26ab2aca3be571d7ea897d51426aaf38` | `UnityArchitect.Systems.Resource` | `UnityArchitect.Systems.Resource.IResourceLoader` | method | public | `public abstract System.Threading.Tasks.Task&lt;UnityArchitect.Systems.Resource.IResourceHandle&lt;!!0&gt;&gt; LoadAsync&lt;TResource&gt;(System.String key, System.Threading.CancellationToken cancellationToken = null)` | `Assets/UnityArchitect/Modules/Resource/Runtime/Domain/IResourceLoader.cs` | `missing` |
| `api:318f443dd8dfc85bc95bd3663597d8630a2f69557c998210cd55a8dca79841d5` | `UnityArchitect.Systems.Resource` | `UnityArchitect.Systems.Resource.IResourceLoader` | type | public | `public abstract interface UnityArchitect.Systems.Resource.IResourceLoader` | `Assets/UnityArchitect/Modules/Resource/Runtime/Domain/IResourceLoader.cs` | `fresh-reference-candidate` |
| `api:4fbc4fd20d83f7dd18615b49ac8470c55a4d337b5241a19e31a8791dd0f0ebd9` | `UnityArchitect.Systems.Resource` | `UnityArchitect.Systems.Resource.IResourceService` | method | public | `public abstract System.Threading.Tasks.Task&lt;UnityArchitect.Systems.Resource.IResourceHandle&lt;!!0&gt;&gt; LoadAsync&lt;TResource&gt;(System.String key, System.Threading.CancellationToken cancellationToken = null)` | `Assets/UnityArchitect/Modules/Resource/Runtime/Domain/IResourceService.cs` | `fresh-reference-candidate` |
| `api:9b150460810ba60560c4388c38cec21111d6ac011767efc9f5b0023dbe469477` | `UnityArchitect.Systems.Resource` | `UnityArchitect.Systems.Resource.IResourceService` | type | public | `public abstract interface UnityArchitect.Systems.Resource.IResourceService` | `Assets/UnityArchitect/Modules/Resource/Runtime/Domain/IResourceService.cs` | `fresh-reference-candidate` |
| `api:90d774a126500d22e4f5e794ec07fff5c3e9fe6c7d56a45e7e305f5f6a3dfd28` | `UnityArchitect.Systems.Resource` | `UnityArchitect.Systems.Resource.ResourceModule` | constructor | public | `public ctor()` | `Assets/UnityArchitect/Modules/Resource/Runtime/Domain/ResourceModule.cs` | `fresh-reference-candidate` |
| `api:70e66a534ba64533d44e9e57462b15911cc4b2132c035a16dc5b99a3ca1b51f8` | `UnityArchitect.Systems.Resource` | `UnityArchitect.Systems.Resource.ResourceModule` | method | public | `public sealed override System.Void ConfigureServices(UnityArchitect.Core.DependencyInjection.ServiceCollection services)` | `Assets/UnityArchitect/Modules/Resource/Runtime/Domain/ResourceModule.cs` | `fresh-reference-candidate` |
| `api:2f473a5475ceb6bf377b0b66937f315a649075ae263034e50923e3c2e3bf0eb5` | `UnityArchitect.Systems.Resource` | `UnityArchitect.Systems.Resource.ResourceModule` | property | public | ` sealed overrideSystem.Collections.Generic.IReadOnlyList&lt;System.Type&gt; Dependencies { public get; }` | `Assets/UnityArchitect/Modules/Resource/Runtime/Domain/ResourceModule.cs` | `fresh-reference-candidate` |
| `api:31b3d3f10a36e5231847265912e89812816fa7c05ea6f4691e9d50b19bdb1080` | `UnityArchitect.Systems.Resource` | `UnityArchitect.Systems.Resource.ResourceModule` | type | public | `public sealed class UnityArchitect.Systems.Resource.ResourceModule : UnityArchitect.Core.Modules.IModule` | `Assets/UnityArchitect/Modules/Resource/Runtime/Domain/ResourceModule.cs` | `fresh-reference-candidate` |

## Deferred work

Promote individual APIs or this module only after the canonical coverage ledger records the owning contract and current evidence. Provider/device boundaries and missing candidates remain explicit; this generated file never changes those semantic decisions.
