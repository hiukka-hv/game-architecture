---
document_id: "UA-MODULE-BOOTSTRAP"
title: "Bootstrap"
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
  - "Assets/UnityArchitect/README.md"
---
# Bootstrap

Unity application bootstrap, installer composition, scene consumer initialization, and initial-scene release ownership for Unity Architect projects.

## Evidence classification

- Curated ledger status: **Evidence Mapping**.
- Inventory campaign: `0`.
- Public types: **8**.
- Public API entries: **19**.
- API inventory proves surface identity only. Candidate references below are navigation evidence, not behavioral verification.
- Canonical operational guide: [Assets/UnityArchitect/README.md](../../../Assets/UnityArchitect/README.md).
- Coverage ledger: [module-public-api-coverage-ledger.md](../../../.agents/knowledge/module-public-api-coverage-ledger.md).

## Runtime composition records

No `IModule` composition record is attributed to this owner in the manifest. This can be valid for a Game-owned shell or a contract-only surface.

## Assemblies and dependency boundary

| Assembly | Owner kind | Source mode | Types | APIs |
|---|---|---|---:|---:|
| `UnityArchitect.Platforms.Unity.Bootstrap` | foundation | source-fallback | 7 | 16 |
| `UnityArchitect.Platforms.Unity.Bootstrap.Editor` | foundation | compiled-metadata | 1 | 3 |

Internal assembly references outside this owner:

- `UnityArchitect.Core`
- `UnityArchitect.Platforms.Unity.EditorUi`

## Source and package adoption

Project-authored source boundaries observed in the inventory:

- `Assets/UnityArchitect/Foundation/Platforms/Unity/Bootstrap/Editor`
- `Assets/UnityArchitect/Foundation/Platforms/Unity/Bootstrap/Runtime`

Package specifications that include this owner's source:

| Package | Version | Description | Dependencies |
|---|---|---|---|
| `com.unityarchitect.platforms.unity.bootstrap` | `0.1.0-beta.8` | Unity application bootstrap, installer composition, scene consumer initialization, and initial-scene release ownership for Unity Architect projects. | com.unityarchitect.core, com.unityarchitect.editor-ui |

## Validation and lifecycle review boundary

| Candidate class | Count | Meaning |
|---|---:|---|
| `fresh-reference-candidate` | 1 | Fresh reference candidate |
| `missing` | 2 | No compiled-reference candidate |
| `passive-owning-contract-review` | 0 | Owning-contract review candidate |
| `provider-pending` | 16 | Provider/device review pending |
| `stale-reference-candidate` | 0 | Stale reference candidate |

Lifecycle-related types found by name (review candidates, not proof):

- `UnityArchitect.Platforms.Unity.Bootstrap.IInitialSceneReleaseService`
- `UnityArchitect.Platforms.Unity.Bootstrap.IUnityApplicationStartConsumer`
- `UnityArchitect.Platforms.Unity.Bootstrap.UnityApplicationBootstrap`

## Public API inventory

Each `api:<sha256>` value is a stable inventory identifier. Readiness is only a pointer to possible evidence.

| Stable API ID | Assembly | Declaring type | Kind | Visibility | Signature | Source | Readiness |
|---|---|---|---|---|---|---|---|
| `api:8343c65150f14952bd258cbf44c7001346749dd6b426a90e67b6e230c9a3c3e8` | `UnityArchitect.Platforms.Unity.Bootstrap` | `UnityArchitect.Platforms.Unity.Bootstrap.IInitialSceneReleaseService` | type | public | `public interface UnityArchitect.Platforms.Unity.Bootstrap.IInitialSceneReleaseService` | `Assets/UnityArchitect/Foundation/Platforms/Unity/Bootstrap/Runtime/IInitialSceneReleaseService.cs` | `provider-pending` |
| `api:57b64fe0e3e96933ea294d15ca297f2c62c5993f48a1bb6aca99f3f9e2c35fb7` | `UnityArchitect.Platforms.Unity.Bootstrap` | `UnityArchitect.Platforms.Unity.Bootstrap.IUnityApplicationConsumer` | type | public | `public interface UnityArchitect.Platforms.Unity.Bootstrap.IUnityApplicationConsumer` | `Assets/UnityArchitect/Foundation/Platforms/Unity/Bootstrap/Runtime/IUnityApplicationConsumer.cs` | `provider-pending` |
| `api:d09b5b628082c3bed6db7a631745bbbf3207783f786bfdd05e045467b3ec7c57` | `UnityArchitect.Platforms.Unity.Bootstrap` | `UnityArchitect.Platforms.Unity.Bootstrap.IUnityApplicationLifetime` | type | public | `public interface UnityArchitect.Platforms.Unity.Bootstrap.IUnityApplicationLifetime` | `Assets/UnityArchitect/Foundation/Platforms/Unity/Bootstrap/Runtime/IUnityApplicationLifetime.cs` | `provider-pending` |
| `api:82af831bafba000531d1e30ae0416ab923dd2195536382b6b7232162ad3a4455` | `UnityArchitect.Platforms.Unity.Bootstrap` | `UnityArchitect.Platforms.Unity.Bootstrap.IUnityApplicationStartConsumer` | type | public | `public interface UnityArchitect.Platforms.Unity.Bootstrap.IUnityApplicationStartConsumer : IUnityApplicationConsumer` | `Assets/UnityArchitect/Foundation/Platforms/Unity/Bootstrap/Runtime/IUnityApplicationStartConsumer.cs` | `provider-pending` |
| `api:b9412127575a3348cff5b12137cf6d7ee0d276f69575a98103d8b8fd751ba923` | `UnityArchitect.Platforms.Unity.Bootstrap` | `UnityArchitect.Platforms.Unity.Bootstrap.UnityApplicationBootstrap` | method | public | `public UniTask ShutdownAsync(CancellationToken cancellationToken = default)` | `Assets/UnityArchitect/Foundation/Platforms/Unity/Bootstrap/Runtime/UnityApplicationBootstrap.cs` | `provider-pending` |
| `api:c7f9fe1c9ba4590b1600b0df97240d194f10d4073a1c2bbbcfe4c757d9efdb55` | `UnityArchitect.Platforms.Unity.Bootstrap` | `UnityArchitect.Platforms.Unity.Bootstrap.UnityApplicationBootstrap` | method | public | `public UniTask WaitForStartupAsync(CancellationToken cancellationToken = default)` | `Assets/UnityArchitect/Foundation/Platforms/Unity/Bootstrap/Runtime/UnityApplicationBootstrap.cs` | `provider-pending` |
| `api:68fb34669117e059aced9363c6f01bdbee4e8f50423ccc0fbcf927642dc48ac9` | `UnityArchitect.Platforms.Unity.Bootstrap` | `UnityArchitect.Platforms.Unity.Bootstrap.UnityApplicationBootstrap` | method | public | `public void ValidateComposition()` | `Assets/UnityArchitect/Foundation/Platforms/Unity/Bootstrap/Runtime/UnityApplicationBootstrap.cs` | `provider-pending` |
| `api:7985a616dbf7a6e5503182d15c72acd4b6bca6600bd6e8326446cbe3652f33b3` | `UnityArchitect.Platforms.Unity.Bootstrap` | `UnityArchitect.Platforms.Unity.Bootstrap.UnityApplicationBootstrap` | property | public | `public IApplication Application { get; set; }` | `Assets/UnityArchitect/Foundation/Platforms/Unity/Bootstrap/Runtime/UnityApplicationBootstrap.cs` | `provider-pending` |
| `api:05efd265b3dc2329a6e9581fa40a46f8e00f187d3d8631e20a1aa31919d92ed6` | `UnityArchitect.Platforms.Unity.Bootstrap` | `UnityArchitect.Platforms.Unity.Bootstrap.UnityApplicationBootstrap` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Bootstrap.UnityApplicationBootstrap : MonoBehaviour, IUnityApplicationLifetime` | `Assets/UnityArchitect/Foundation/Platforms/Unity/Bootstrap/Runtime/UnityApplicationBootstrap.cs` | `provider-pending` |
| `api:b4814861ece0cd996675fcfb1c75f2229e06c6154ea9f1b79655fcd4fbbf93d1` | `UnityArchitect.Platforms.Unity.Bootstrap` | `UnityArchitect.Platforms.Unity.Bootstrap.UnityApplicationContext` | constructor | public | `public ctor(GameObject host, Transform root, bool isValidation = false)` | `Assets/UnityArchitect/Foundation/Platforms/Unity/Bootstrap/Runtime/UnityApplicationContext.cs` | `provider-pending` |
| `api:18b284c126a01d0aaee97f8d3255f645c58a810cd7aab1847f1b9e5c74ca929e` | `UnityArchitect.Platforms.Unity.Bootstrap` | `UnityArchitect.Platforms.Unity.Bootstrap.UnityApplicationContext` | property | public | `public GameObject Host { get; }` | `Assets/UnityArchitect/Foundation/Platforms/Unity/Bootstrap/Runtime/UnityApplicationContext.cs` | `provider-pending` |
| `api:e37ac7d7387f0277932f5160ad763ca460ff9066f307bd2d0d272f00e41c1803` | `UnityArchitect.Platforms.Unity.Bootstrap` | `UnityArchitect.Platforms.Unity.Bootstrap.UnityApplicationContext` | property | public | `public Transform Root { get; }` | `Assets/UnityArchitect/Foundation/Platforms/Unity/Bootstrap/Runtime/UnityApplicationContext.cs` | `provider-pending` |
| `api:bafbcb9d7123f96ec6a0d767e30cdfca81539dad2a9690a26faa11869d9f6eb0` | `UnityArchitect.Platforms.Unity.Bootstrap` | `UnityArchitect.Platforms.Unity.Bootstrap.UnityApplicationContext` | property | public | `public bool IsValidation { get; }` | `Assets/UnityArchitect/Foundation/Platforms/Unity/Bootstrap/Runtime/UnityApplicationContext.cs` | `provider-pending` |
| `api:48a1142e15b5a71038857376f643c7f3839ec07d985f721d717a8a7c403eb273` | `UnityArchitect.Platforms.Unity.Bootstrap` | `UnityArchitect.Platforms.Unity.Bootstrap.UnityApplicationContext` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Bootstrap.UnityApplicationContext` | `Assets/UnityArchitect/Foundation/Platforms/Unity/Bootstrap/Runtime/UnityApplicationContext.cs` | `provider-pending` |
| `api:8944bd32be5513d2a5afd8fa974fdcd7ea7dd8cf363e1d4c56dc860407ffe892` | `UnityArchitect.Platforms.Unity.Bootstrap` | `UnityArchitect.Platforms.Unity.Bootstrap.UnityApplicationInstaller` | method | public | `public abstract void Install(ApplicationBuilder builder, UnityApplicationContext context)` | `Assets/UnityArchitect/Foundation/Platforms/Unity/Bootstrap/Runtime/UnityApplicationInstaller.cs` | `provider-pending` |
| `api:187bcc0ee25518041e0d0021ba296a3da374ee000afc2132755b8b3aa373afbe` | `UnityArchitect.Platforms.Unity.Bootstrap` | `UnityArchitect.Platforms.Unity.Bootstrap.UnityApplicationInstaller` | type | public | `public abstract class UnityArchitect.Platforms.Unity.Bootstrap.UnityApplicationInstaller : MonoBehaviour` | `Assets/UnityArchitect/Foundation/Platforms/Unity/Bootstrap/Runtime/UnityApplicationInstaller.cs` | `provider-pending` |
| `api:07059155272a1824298d5eede3ae249c57089304664747c8f07a55f27a7e0ae3` | `UnityArchitect.Platforms.Unity.Bootstrap.Editor` | `UnityArchitect.Platforms.Unity.Bootstrap.Editor.UnityApplicationBootstrapEditor` | constructor | public | `public ctor()` | `Assets/UnityArchitect/Foundation/Platforms/Unity/Bootstrap/Editor/UnityApplicationBootstrapEditor.cs` | `missing` |
| `api:ed391cbfe65238c71881f194d915be2d849c61d6e0fdc53d188d66d2029da563` | `UnityArchitect.Platforms.Unity.Bootstrap.Editor` | `UnityArchitect.Platforms.Unity.Bootstrap.Editor.UnityApplicationBootstrapEditor` | method | public | `public override System.Void OnInspectorGUI()` | `Assets/UnityArchitect/Foundation/Platforms/Unity/Bootstrap/Editor/UnityApplicationBootstrapEditor.cs` | `missing` |
| `api:dfbaf5fc5bc2b203009b32814034cfb1e524687d5186e03479b9fea8c42e196b` | `UnityArchitect.Platforms.Unity.Bootstrap.Editor` | `UnityArchitect.Platforms.Unity.Bootstrap.Editor.UnityApplicationBootstrapEditor` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Bootstrap.Editor.UnityApplicationBootstrapEditor : UnityEditor.Editor` | `Assets/UnityArchitect/Foundation/Platforms/Unity/Bootstrap/Editor/UnityApplicationBootstrapEditor.cs` | `fresh-reference-candidate` |

## Deferred work

Promote individual APIs or this module only after the canonical coverage ledger records the owning contract and current evidence. Provider/device boundaries and missing candidates remain explicit; this generated file never changes those semantic decisions.
