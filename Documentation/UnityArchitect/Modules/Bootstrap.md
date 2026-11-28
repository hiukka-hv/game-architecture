---
document_id: "UA-MODULE-BOOTSTRAP"
title: "Bootstrap"
document_type: "module"
status: "generated-current"
verification_level: "mixed-curated-and-inventory"
implementation_state: "Evidence Mapping"
last_verified_at: "2026-11-28T13:45:03.3712790Z"
project_fingerprint: "6dc4a987f2a05cdfe995d22985cffc8be7ada379faf1c350529e119a710b26cb"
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
- Public API entries: **27**.
- API inventory proves surface identity only. Candidate references below are navigation evidence, not behavioral verification.
- Canonical operational guide: [Assets/UnityArchitect/README.md](../../../Assets/UnityArchitect/README.md).
- Coverage ledger: [module-public-api-coverage-ledger.md](../../../.agents/knowledge/module-public-api-coverage-ledger.md).

## Runtime composition records

No `IModule` composition record is attributed to this owner in the manifest. This can be valid for a Game-owned shell or a contract-only surface.

## Assemblies and dependency boundary

| Assembly | Owner kind | Source mode | Types | APIs |
|---|---|---|---:|---:|
| `UnityArchitect.Platforms.Unity.Bootstrap` | foundation | compiled-metadata | 7 | 24 |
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
| `fresh-reference-candidate` | 19 | Fresh reference candidate |
| `missing` | 8 | No compiled-reference candidate |
| `passive-owning-contract-review` | 0 | Owning-contract review candidate |
| `provider-pending` | 0 | Provider/device review pending |
| `stale-reference-candidate` | 0 | Stale reference candidate |

Lifecycle-related types found by name (review candidates, not proof):

- `UnityArchitect.Platforms.Unity.Bootstrap.IInitialSceneReleaseService`
- `UnityArchitect.Platforms.Unity.Bootstrap.IUnityApplicationConsumer`
- `UnityArchitect.Platforms.Unity.Bootstrap.IUnityApplicationLifetime`
- `UnityArchitect.Platforms.Unity.Bootstrap.IUnityApplicationStartConsumer`
- `UnityArchitect.Platforms.Unity.Bootstrap.UnityApplicationBootstrap`

## Public API inventory

Each `api:<sha256>` value is a stable inventory identifier. Readiness is only a pointer to possible evidence.

| Stable API ID | Assembly | Declaring type | Kind | Visibility | Signature | Source | Readiness |
|---|---|---|---|---|---|---|---|
| `api:999dbc863b5be44d8e30cf291e86f321b1728a66bf18d7d10cc6d22a82343b83` | `UnityArchitect.Platforms.Unity.Bootstrap` | `UnityArchitect.Platforms.Unity.Bootstrap.IInitialSceneReleaseService` | method | public | `public abstract Cysharp.Threading.Tasks.UniTask ReleaseAsync(System.Threading.CancellationToken cancellationToken = null)` | `Assets/UnityArchitect/Foundation/Platforms/Unity/Bootstrap/Runtime/IInitialSceneReleaseService.cs` | `fresh-reference-candidate` |
| `api:419424eb89cea3b84da02145b8c90ea1aca3378493a3a4aab2be229fc158d218` | `UnityArchitect.Platforms.Unity.Bootstrap` | `UnityArchitect.Platforms.Unity.Bootstrap.IInitialSceneReleaseService` | property | public | ` abstractSystem.Boolean IsReleased { public get; }` | `Assets/UnityArchitect/Foundation/Platforms/Unity/Bootstrap/Runtime/IInitialSceneReleaseService.cs` | `fresh-reference-candidate` |
| `api:e41651c517f2986ea6e7bffc3d66f8eebc34c32b999459d90bdf754c48e35918` | `UnityArchitect.Platforms.Unity.Bootstrap` | `UnityArchitect.Platforms.Unity.Bootstrap.IInitialSceneReleaseService` | type | public | `public abstract interface UnityArchitect.Platforms.Unity.Bootstrap.IInitialSceneReleaseService` | `Assets/UnityArchitect/Foundation/Platforms/Unity/Bootstrap/Runtime/IInitialSceneReleaseService.cs` | `fresh-reference-candidate` |
| `api:12bc62399d8eb544f4b1b6f9790ac81cc6b53a98ff77ab05442d650a032788c1` | `UnityArchitect.Platforms.Unity.Bootstrap` | `UnityArchitect.Platforms.Unity.Bootstrap.IUnityApplicationConsumer` | method | public | `public abstract System.Void Initialize(System.IServiceProvider serviceProvider)` | `Assets/UnityArchitect/Foundation/Platforms/Unity/Bootstrap/Runtime/IUnityApplicationConsumer.cs` | `missing` |
| `api:17622d3fe5777ec1e20d4ef9710c9d27914f01e2be3bd2acf1894b9bc279f9ec` | `UnityArchitect.Platforms.Unity.Bootstrap` | `UnityArchitect.Platforms.Unity.Bootstrap.IUnityApplicationConsumer` | type | public | `public abstract interface UnityArchitect.Platforms.Unity.Bootstrap.IUnityApplicationConsumer` | `Assets/UnityArchitect/Foundation/Platforms/Unity/Bootstrap/Runtime/IUnityApplicationConsumer.cs` | `fresh-reference-candidate` |
| `api:f65dfaf0488029e646018762cec15bba679b2450b943ef8d15c9226322da12ed` | `UnityArchitect.Platforms.Unity.Bootstrap` | `UnityArchitect.Platforms.Unity.Bootstrap.IUnityApplicationLifetime` | method | public | `public abstract Cysharp.Threading.Tasks.UniTask ShutdownAsync(System.Threading.CancellationToken cancellationToken = null)` | `Assets/UnityArchitect/Foundation/Platforms/Unity/Bootstrap/Runtime/IUnityApplicationLifetime.cs` | `missing` |
| `api:5a0f42a0d72c8ae96b2d5ddae0fcc2e0896cabf9c5af6f6ed25a34b8596aecc2` | `UnityArchitect.Platforms.Unity.Bootstrap` | `UnityArchitect.Platforms.Unity.Bootstrap.IUnityApplicationLifetime` | method | public | `public abstract Cysharp.Threading.Tasks.UniTask WaitForStartupAsync(System.Threading.CancellationToken cancellationToken = null)` | `Assets/UnityArchitect/Foundation/Platforms/Unity/Bootstrap/Runtime/IUnityApplicationLifetime.cs` | `missing` |
| `api:a33120162cc4b6c3e59095f899b7fe80cda79f426b617c64f1e25851fdecb390` | `UnityArchitect.Platforms.Unity.Bootstrap` | `UnityArchitect.Platforms.Unity.Bootstrap.IUnityApplicationLifetime` | type | public | `public abstract interface UnityArchitect.Platforms.Unity.Bootstrap.IUnityApplicationLifetime` | `Assets/UnityArchitect/Foundation/Platforms/Unity/Bootstrap/Runtime/IUnityApplicationLifetime.cs` | `missing` |
| `api:4b6ff658bced46d5b9220c143c99122e2ddb11db2ba2f6c2daa32ec23fbadd1f` | `UnityArchitect.Platforms.Unity.Bootstrap` | `UnityArchitect.Platforms.Unity.Bootstrap.IUnityApplicationStartConsumer` | method | public | `public abstract Cysharp.Threading.Tasks.UniTask StartApplicationAsync(System.Threading.CancellationToken cancellationToken = null)` | `Assets/UnityArchitect/Foundation/Platforms/Unity/Bootstrap/Runtime/IUnityApplicationStartConsumer.cs` | `missing` |
| `api:68fc305948341d2d8ffbd4c9df6733ec2340dbb842096b34d3015eaeb1e9e841` | `UnityArchitect.Platforms.Unity.Bootstrap` | `UnityArchitect.Platforms.Unity.Bootstrap.IUnityApplicationStartConsumer` | type | public | `public abstract interface UnityArchitect.Platforms.Unity.Bootstrap.IUnityApplicationStartConsumer : UnityArchitect.Platforms.Unity.Bootstrap.IUnityApplicationConsumer` | `Assets/UnityArchitect/Foundation/Platforms/Unity/Bootstrap/Runtime/IUnityApplicationStartConsumer.cs` | `fresh-reference-candidate` |
| `api:80da1b1c96f70a975bbed2fcbb7e4af5cc44baf0b0212e7a8c25025cf9f9679a` | `UnityArchitect.Platforms.Unity.Bootstrap` | `UnityArchitect.Platforms.Unity.Bootstrap.UnityApplicationBootstrap` | constructor | public | `public ctor()` | `Assets/UnityArchitect/Foundation/Platforms/Unity/Bootstrap/Runtime/UnityApplicationBootstrap.cs` | `missing` |
| `api:5cc78e09e7ae79eca1c82dd6d4917ad127041001d612ce072710a9d97316b9c3` | `UnityArchitect.Platforms.Unity.Bootstrap` | `UnityArchitect.Platforms.Unity.Bootstrap.UnityApplicationBootstrap` | method | public | `public System.Void ValidateComposition()` | `Assets/UnityArchitect/Foundation/Platforms/Unity/Bootstrap/Runtime/UnityApplicationBootstrap.cs` | `fresh-reference-candidate` |
| `api:b0472500c2d2997dffd47bdfa5434de4d8fc10eff2a9676a8ac8edd9fc434e70` | `UnityArchitect.Platforms.Unity.Bootstrap` | `UnityArchitect.Platforms.Unity.Bootstrap.UnityApplicationBootstrap` | method | public | `public sealed override Cysharp.Threading.Tasks.UniTask ShutdownAsync(System.Threading.CancellationToken cancellationToken = null)` | `Assets/UnityArchitect/Foundation/Platforms/Unity/Bootstrap/Runtime/UnityApplicationBootstrap.cs` | `fresh-reference-candidate` |
| `api:bb1bed455a8e4b1f064492ee83130482c9a36ec54b69386bd3652b130f4b3601` | `UnityArchitect.Platforms.Unity.Bootstrap` | `UnityArchitect.Platforms.Unity.Bootstrap.UnityApplicationBootstrap` | method | public | `public sealed override Cysharp.Threading.Tasks.UniTask WaitForStartupAsync(System.Threading.CancellationToken cancellationToken = null)` | `Assets/UnityArchitect/Foundation/Platforms/Unity/Bootstrap/Runtime/UnityApplicationBootstrap.cs` | `fresh-reference-candidate` |
| `api:ee6788ea1836f86952dfacfb086e0a62ea07092762d2aff1f2faf36899af022d` | `UnityArchitect.Platforms.Unity.Bootstrap` | `UnityArchitect.Platforms.Unity.Bootstrap.UnityApplicationBootstrap` | property | public | `UnityArchitect.Core.Application.IApplication Application { public get; protected set; }` | `Assets/UnityArchitect/Foundation/Platforms/Unity/Bootstrap/Runtime/UnityApplicationBootstrap.cs` | `fresh-reference-candidate` |
| `api:c945d34a901917c7ee4e83c3264577ac0fef89600f4a4568f3f104f97f50a04c` | `UnityArchitect.Platforms.Unity.Bootstrap` | `UnityArchitect.Platforms.Unity.Bootstrap.UnityApplicationBootstrap` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Bootstrap.UnityApplicationBootstrap : UnityEngine.MonoBehaviour, UnityArchitect.Platforms.Unity.Bootstrap.IUnityApplicationLifetime` | `Assets/UnityArchitect/Foundation/Platforms/Unity/Bootstrap/Runtime/UnityApplicationBootstrap.cs` | `fresh-reference-candidate` |
| `api:dca5440b7578fd91f4d89ee6548ca734e224068ccf426ae18659ac113eae8070` | `UnityArchitect.Platforms.Unity.Bootstrap` | `UnityArchitect.Platforms.Unity.Bootstrap.UnityApplicationContext` | constructor | public | `public ctor(UnityEngine.GameObject host, UnityEngine.Transform root, System.Boolean isValidation = false)` | `Assets/UnityArchitect/Foundation/Platforms/Unity/Bootstrap/Runtime/UnityApplicationContext.cs` | `fresh-reference-candidate` |
| `api:3f2e64d7897ef88bcc8c9ba8da8e947968ab49e089148127011dc224b3a40857` | `UnityArchitect.Platforms.Unity.Bootstrap` | `UnityArchitect.Platforms.Unity.Bootstrap.UnityApplicationContext` | property | public | `System.Boolean IsValidation { public get; }` | `Assets/UnityArchitect/Foundation/Platforms/Unity/Bootstrap/Runtime/UnityApplicationContext.cs` | `fresh-reference-candidate` |
| `api:0f0d7b307b41029e11245806983bf9ca431d06e9b65932a39d0e79ca2b7a3371` | `UnityArchitect.Platforms.Unity.Bootstrap` | `UnityArchitect.Platforms.Unity.Bootstrap.UnityApplicationContext` | property | public | `UnityEngine.GameObject Host { public get; }` | `Assets/UnityArchitect/Foundation/Platforms/Unity/Bootstrap/Runtime/UnityApplicationContext.cs` | `fresh-reference-candidate` |
| `api:34c8222462085f6b9f09d7648338faec50a0847ef386e4a60b9487bea08c9b99` | `UnityArchitect.Platforms.Unity.Bootstrap` | `UnityArchitect.Platforms.Unity.Bootstrap.UnityApplicationContext` | property | public | `UnityEngine.Transform Root { public get; }` | `Assets/UnityArchitect/Foundation/Platforms/Unity/Bootstrap/Runtime/UnityApplicationContext.cs` | `fresh-reference-candidate` |
| `api:48a1142e15b5a71038857376f643c7f3839ec07d985f721d717a8a7c403eb273` | `UnityArchitect.Platforms.Unity.Bootstrap` | `UnityArchitect.Platforms.Unity.Bootstrap.UnityApplicationContext` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Bootstrap.UnityApplicationContext` | `Assets/UnityArchitect/Foundation/Platforms/Unity/Bootstrap/Runtime/UnityApplicationContext.cs` | `fresh-reference-candidate` |
| `api:6166cae42c444519ea80aca60c2d834f53ae0aefdbb4b0b2836bf3c9ef149caa` | `UnityArchitect.Platforms.Unity.Bootstrap` | `UnityArchitect.Platforms.Unity.Bootstrap.UnityApplicationInstaller` | constructor | protected | `protected ctor()` | `Assets/UnityArchitect/Foundation/Platforms/Unity/Bootstrap/Runtime/UnityApplicationInstaller.cs` | `fresh-reference-candidate` |
| `api:3f4e667cd9dd28f7a6a73018a8a57e71b8d17b2a877d0170e130f08e27bcc382` | `UnityArchitect.Platforms.Unity.Bootstrap` | `UnityArchitect.Platforms.Unity.Bootstrap.UnityApplicationInstaller` | method | public | `public abstract System.Void Install(UnityArchitect.Core.Application.ApplicationBuilder builder, UnityArchitect.Platforms.Unity.Bootstrap.UnityApplicationContext context)` | `Assets/UnityArchitect/Foundation/Platforms/Unity/Bootstrap/Runtime/UnityApplicationInstaller.cs` | `fresh-reference-candidate` |
| `api:90e7f5ad3a85602cbda36206eb2b3ea6947380b2b5a0e34c321f424f4d39bb1c` | `UnityArchitect.Platforms.Unity.Bootstrap` | `UnityArchitect.Platforms.Unity.Bootstrap.UnityApplicationInstaller` | type | public | `public abstract class UnityArchitect.Platforms.Unity.Bootstrap.UnityApplicationInstaller : UnityEngine.MonoBehaviour` | `Assets/UnityArchitect/Foundation/Platforms/Unity/Bootstrap/Runtime/UnityApplicationInstaller.cs` | `fresh-reference-candidate` |
| `api:07059155272a1824298d5eede3ae249c57089304664747c8f07a55f27a7e0ae3` | `UnityArchitect.Platforms.Unity.Bootstrap.Editor` | `UnityArchitect.Platforms.Unity.Bootstrap.Editor.UnityApplicationBootstrapEditor` | constructor | public | `public ctor()` | `Assets/UnityArchitect/Foundation/Platforms/Unity/Bootstrap/Editor/UnityApplicationBootstrapEditor.cs` | `missing` |
| `api:ed391cbfe65238c71881f194d915be2d849c61d6e0fdc53d188d66d2029da563` | `UnityArchitect.Platforms.Unity.Bootstrap.Editor` | `UnityArchitect.Platforms.Unity.Bootstrap.Editor.UnityApplicationBootstrapEditor` | method | public | `public override System.Void OnInspectorGUI()` | `Assets/UnityArchitect/Foundation/Platforms/Unity/Bootstrap/Editor/UnityApplicationBootstrapEditor.cs` | `missing` |
| `api:dfbaf5fc5bc2b203009b32814034cfb1e524687d5186e03479b9fea8c42e196b` | `UnityArchitect.Platforms.Unity.Bootstrap.Editor` | `UnityArchitect.Platforms.Unity.Bootstrap.Editor.UnityApplicationBootstrapEditor` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Bootstrap.Editor.UnityApplicationBootstrapEditor : UnityEditor.Editor` | `Assets/UnityArchitect/Foundation/Platforms/Unity/Bootstrap/Editor/UnityApplicationBootstrapEditor.cs` | `fresh-reference-candidate` |

## Deferred work

Promote individual APIs or this module only after the canonical coverage ledger records the owning contract and current evidence. Provider/device boundaries and missing candidates remain explicit; this generated file never changes those semantic decisions.
