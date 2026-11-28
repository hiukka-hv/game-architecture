---
document_id: "UA-MODULE-TRANSITION"
title: "Transition"
document_type: "module"
status: "generated-current"
verification_level: "mixed-curated-and-inventory"
implementation_state: "Evidence Mapping"
last_verified_at: "2026-11-28T03:12:38.4764450Z"
project_fingerprint: "5582e96a9e74bdc355f210fabe1ac8d0da4f6c5c338eb77762ba4e845d8c0a3a"
source_scope:
  - ".agents/knowledge/foundation-public-api-inventory.json"
  - ".agents/knowledge/foundation-public-api-evidence-candidates.json"
  - ".agents/knowledge/module-public-api-coverage-ledger.md"
  - "Library/UnityArchitect/Architecture/manifest.json"
  - "Assets/UnityArchitect/Modules/Transition/README.md"
---
# Transition

Persistent startup and scene-handoff cover with serialized, cancellation-safe transitions and guided Unity setup.

## Evidence classification

- Curated ledger status: **Evidence Mapping**.
- Inventory campaign: `2`.
- Public types: **8**.
- Public API entries: **52**.
- API inventory proves surface identity only. Candidate references below are navigation evidence, not behavioral verification.
- Canonical operational guide: [Assets/UnityArchitect/Modules/Transition/README.md](../../../Assets/UnityArchitect/Modules/Transition/README.md).
- Coverage ledger: [module-public-api-coverage-ledger.md](../../../.agents/knowledge/module-public-api-coverage-ledger.md).

## Runtime composition records

| Module type | Assembly | Layer | Declared module dependencies | Status |
|---|---|---|---|---|
| `UnityArchitect.Platforms.Unity.Transition.UnityTransitionModule` | `UnityArchitect.Platforms.Unity.Transition` | Unity Adapter | — | Requires runtime composition |

## Assemblies and dependency boundary

| Assembly | Owner kind | Source mode | Types | APIs |
|---|---|---|---:|---:|
| `UnityArchitect.Platforms.Unity.Transition` | module | compiled-metadata | 7 | 49 |
| `UnityArchitect.Platforms.Unity.Transition.Editor` | module | compiled-metadata | 1 | 3 |

Internal assembly references outside this owner:

- `UnityArchitect.Core`
- `UnityArchitect.Platforms.Unity.EditorUi`

## Source and package adoption

Project-authored source boundaries observed in the inventory:

- `Assets/UnityArchitect/Modules/Transition/Editor`
- `Assets/UnityArchitect/Modules/Transition/Runtime`

Package specifications that include this owner's source:

| Package | Version | Description | Dependencies |
|---|---|---|---|
| `com.unityarchitect.transition` | `0.1.0-beta.6` | Persistent startup and scene-handoff cover with serialized, cancellation-safe transitions and guided Unity setup. | com.unity.ugui, com.unityarchitect.core, com.unityarchitect.editor-ui |

## Validation and lifecycle review boundary

| Candidate class | Count | Meaning |
|---|---:|---|
| `fresh-reference-candidate` | 17 | Fresh reference candidate |
| `missing` | 14 | No compiled-reference candidate |
| `passive-owning-contract-review` | 6 | Owning-contract review candidate |
| `provider-pending` | 0 | Provider/device review pending |
| `stale-reference-candidate` | 15 | Stale reference candidate |

Lifecycle-related types found by name (review candidates, not proof):

- `UnityArchitect.Platforms.Unity.Transition.ITransitionService`
- `UnityArchitect.Platforms.Unity.Transition.TransitionConfig`
- `UnityArchitect.Platforms.Unity.Transition.UnityCanvasGroupFadeTransitionVisual`
- `UnityArchitect.Platforms.Unity.Transition.UnityTransitionVisual`

## Public API inventory

Each `api:<sha256>` value is a stable inventory identifier. Readiness is only a pointer to possible evidence.

| Stable API ID | Assembly | Declaring type | Kind | Visibility | Signature | Source | Readiness |
|---|---|---|---|---|---|---|---|
| `api:39c4c97459026b8c803919e7eb7cda7ec00b070b54ae15fbf81eed443e37ae36` | `UnityArchitect.Platforms.Unity.Transition` | `UnityArchitect.Platforms.Unity.Transition.ITransitionService` | method | public | `public abstract Cysharp.Threading.Tasks.UniTask CoverAsync(System.Single duration, System.Threading.CancellationToken cancellationToken = null)` | `Assets/UnityArchitect/Modules/Transition/Runtime/Unity/ITransitionService.cs` | `fresh-reference-candidate` |
| `api:2a17af560c93f8c21c15318157ce8e443b11d0d0577312fbe6533ac52164158b` | `UnityArchitect.Platforms.Unity.Transition` | `UnityArchitect.Platforms.Unity.Transition.ITransitionService` | method | public | `public abstract Cysharp.Threading.Tasks.UniTask CoverAsync(System.Threading.CancellationToken cancellationToken = null)` | `Assets/UnityArchitect/Modules/Transition/Runtime/Unity/ITransitionService.cs` | `stale-reference-candidate` |
| `api:8870bb6fc86e08c461aff957e6b80a9a0ef1c4f36ec5c8e6af9ff58bc993accf` | `UnityArchitect.Platforms.Unity.Transition` | `UnityArchitect.Platforms.Unity.Transition.ITransitionService` | method | public | `public abstract Cysharp.Threading.Tasks.UniTask RevealAsync(System.Single duration, System.Threading.CancellationToken cancellationToken = null)` | `Assets/UnityArchitect/Modules/Transition/Runtime/Unity/ITransitionService.cs` | `fresh-reference-candidate` |
| `api:417ec1a433d76087a4d5b25ea28a93f4faa24cd071e903ca537afcac9818ccc3` | `UnityArchitect.Platforms.Unity.Transition` | `UnityArchitect.Platforms.Unity.Transition.ITransitionService` | method | public | `public abstract Cysharp.Threading.Tasks.UniTask RevealAsync(System.Threading.CancellationToken cancellationToken = null)` | `Assets/UnityArchitect/Modules/Transition/Runtime/Unity/ITransitionService.cs` | `stale-reference-candidate` |
| `api:e15554398e8f3294969668669aaec4d026e3f842b9e89344a08dd58419d7b48e` | `UnityArchitect.Platforms.Unity.Transition` | `UnityArchitect.Platforms.Unity.Transition.ITransitionService` | method | public | `public abstract System.Void SetCoveredImmediate()` | `Assets/UnityArchitect/Modules/Transition/Runtime/Unity/ITransitionService.cs` | `fresh-reference-candidate` |
| `api:97249a3845a3fd185831152b53ac1f41da0f68ee3eb19bee85f7c07522efdcda` | `UnityArchitect.Platforms.Unity.Transition` | `UnityArchitect.Platforms.Unity.Transition.ITransitionService` | method | public | `public abstract System.Void SetRevealedImmediate()` | `Assets/UnityArchitect/Modules/Transition/Runtime/Unity/ITransitionService.cs` | `fresh-reference-candidate` |
| `api:c50b73e8228788e5c2f8f4350b000edb61a7435011a07fe531a9ed0263cab41f` | `UnityArchitect.Platforms.Unity.Transition` | `UnityArchitect.Platforms.Unity.Transition.ITransitionService` | property | public | ` abstractSystem.Boolean IsCovered { public get; }` | `Assets/UnityArchitect/Modules/Transition/Runtime/Unity/ITransitionService.cs` | `fresh-reference-candidate` |
| `api:7447128db5818d3c61c5c48406c62b6e1dbabe517d8cbe8114ece4ff44aad15b` | `UnityArchitect.Platforms.Unity.Transition` | `UnityArchitect.Platforms.Unity.Transition.ITransitionService` | property | public | ` abstractSystem.Boolean IsTransitioning { public get; }` | `Assets/UnityArchitect/Modules/Transition/Runtime/Unity/ITransitionService.cs` | `fresh-reference-candidate` |
| `api:83560afb44a7c34db016dae0a03ba4157b06179c61866bf2ec555dad2060f6d3` | `UnityArchitect.Platforms.Unity.Transition` | `UnityArchitect.Platforms.Unity.Transition.ITransitionService` | type | public | `public abstract interface UnityArchitect.Platforms.Unity.Transition.ITransitionService` | `Assets/UnityArchitect/Modules/Transition/Runtime/Unity/ITransitionService.cs` | `fresh-reference-candidate` |
| `api:d9766bc27c6088b055e93fae6663ad156b103d631b5d37eaa4a6e8a70d998fa3` | `UnityArchitect.Platforms.Unity.Transition` | `UnityArchitect.Platforms.Unity.Transition.TransitionConfig` | constructor | public | `public ctor()` | `Assets/UnityArchitect/Modules/Transition/Runtime/Unity/TransitionConfig.cs` | `missing` |
| `api:6637af5aeedad8263f6b2a07b34386ecfb588d9cb1fd622d15e12a76f1091481` | `UnityArchitect.Platforms.Unity.Transition` | `UnityArchitect.Platforms.Unity.Transition.TransitionConfig` | method | public | `public System.Void Validate()` | `Assets/UnityArchitect/Modules/Transition/Runtime/Unity/TransitionConfig.cs` | `fresh-reference-candidate` |
| `api:dd25d61af0e0d265525a8d8f1b4c8df576f2ac11d336b1b18373a16d4935ed10` | `UnityArchitect.Platforms.Unity.Transition` | `UnityArchitect.Platforms.Unity.Transition.TransitionConfig` | property | public | `System.Boolean StartCovered { public get; }` | `Assets/UnityArchitect/Modules/Transition/Runtime/Unity/TransitionConfig.cs` | `fresh-reference-candidate` |
| `api:eace2199ab16f48efa71c35d31fa96a1a0d4b7212c2a99a9ad01a1b6d6fbfb6b` | `UnityArchitect.Platforms.Unity.Transition` | `UnityArchitect.Platforms.Unity.Transition.TransitionConfig` | property | public | `System.Single CoverDuration { public get; }` | `Assets/UnityArchitect/Modules/Transition/Runtime/Unity/TransitionConfig.cs` | `fresh-reference-candidate` |
| `api:f8fdaff1e575acef61bcd0711414d110e0b22defd9e2b6bc394ff9c16a894707` | `UnityArchitect.Platforms.Unity.Transition` | `UnityArchitect.Platforms.Unity.Transition.TransitionConfig` | property | public | `System.Single RevealDuration { public get; }` | `Assets/UnityArchitect/Modules/Transition/Runtime/Unity/TransitionConfig.cs` | `fresh-reference-candidate` |
| `api:163cb56d633b60be533eaa917830f337a201d2330405823b63120df66715bd87` | `UnityArchitect.Platforms.Unity.Transition` | `UnityArchitect.Platforms.Unity.Transition.TransitionConfig` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Transition.TransitionConfig : UnityEngine.ScriptableObject` | `Assets/UnityArchitect/Modules/Transition/Runtime/Unity/TransitionConfig.cs` | `fresh-reference-candidate` |
| `api:ea9ba32613b0a7ce0c0b9a21cd84cb77f5e3f30295dcd1492657363b03a69feb` | `UnityArchitect.Platforms.Unity.Transition` | `UnityArchitect.Platforms.Unity.Transition.UnityCanvasGroupFadeTransitionVisual` | constructor | public | `public ctor()` | `Assets/UnityArchitect/Modules/Transition/Runtime/Unity/UnityCanvasGroupFadeTransitionVisual.cs` | `missing` |
| `api:0c9642967fc68d570398b31b022c27a66a68f0ee9f2de015681359875ad3913d` | `UnityArchitect.Platforms.Unity.Transition` | `UnityArchitect.Platforms.Unity.Transition.UnityCanvasGroupFadeTransitionVisual` | method | public | `public override Cysharp.Threading.Tasks.UniTask CoverAsync(System.Single duration, System.Threading.CancellationToken cancellationToken = null)` | `Assets/UnityArchitect/Modules/Transition/Runtime/Unity/UnityCanvasGroupFadeTransitionVisual.cs` | `missing` |
| `api:774d017f1ebeed53b3c03661b1c20471553ea385dcf229ee0caf7ec4e1896801` | `UnityArchitect.Platforms.Unity.Transition` | `UnityArchitect.Platforms.Unity.Transition.UnityCanvasGroupFadeTransitionVisual` | method | public | `public override Cysharp.Threading.Tasks.UniTask RevealAsync(System.Single duration, System.Threading.CancellationToken cancellationToken = null)` | `Assets/UnityArchitect/Modules/Transition/Runtime/Unity/UnityCanvasGroupFadeTransitionVisual.cs` | `missing` |
| `api:66df184f51b4e4e72bba68d6c90b741cadb85cb572c53c12462cf9d10d2ea3f2` | `UnityArchitect.Platforms.Unity.Transition` | `UnityArchitect.Platforms.Unity.Transition.UnityCanvasGroupFadeTransitionVisual` | method | public | `public override System.Void SetCoveredImmediate()` | `Assets/UnityArchitect/Modules/Transition/Runtime/Unity/UnityCanvasGroupFadeTransitionVisual.cs` | `missing` |
| `api:86840758a79544972feaae8475439cc912ea9033971e4c0c6de0050b10549a50` | `UnityArchitect.Platforms.Unity.Transition` | `UnityArchitect.Platforms.Unity.Transition.UnityCanvasGroupFadeTransitionVisual` | method | public | `public override System.Void SetRevealedImmediate()` | `Assets/UnityArchitect/Modules/Transition/Runtime/Unity/UnityCanvasGroupFadeTransitionVisual.cs` | `missing` |
| `api:82e7311e36be5f5d546db5b2d171626fb77aa5ea2d2fa860483333a393c2601f` | `UnityArchitect.Platforms.Unity.Transition` | `UnityArchitect.Platforms.Unity.Transition.UnityCanvasGroupFadeTransitionVisual` | method | public | `public override System.Void Validate()` | `Assets/UnityArchitect/Modules/Transition/Runtime/Unity/UnityCanvasGroupFadeTransitionVisual.cs` | `missing` |
| `api:556838e5ecce03e0598432a0d44a94bff9761a4004ee2916d6784078e4f65993` | `UnityArchitect.Platforms.Unity.Transition` | `UnityArchitect.Platforms.Unity.Transition.UnityCanvasGroupFadeTransitionVisual` | property | public | ` overrideSystem.Boolean IsCovered { public get; }` | `Assets/UnityArchitect/Modules/Transition/Runtime/Unity/UnityCanvasGroupFadeTransitionVisual.cs` | `passive-owning-contract-review` |
| `api:ebaf1d9e64a41b946f44b5255550817db7def6e52e27e89056c40294fa97e132` | `UnityArchitect.Platforms.Unity.Transition` | `UnityArchitect.Platforms.Unity.Transition.UnityCanvasGroupFadeTransitionVisual` | property | public | `System.Single Alpha { public get; }` | `Assets/UnityArchitect/Modules/Transition/Runtime/Unity/UnityCanvasGroupFadeTransitionVisual.cs` | `stale-reference-candidate` |
| `api:d49819118437d27986f18f96e52afdd8a90982ca40a657df30b5ffd96dee3ae7` | `UnityArchitect.Platforms.Unity.Transition` | `UnityArchitect.Platforms.Unity.Transition.UnityCanvasGroupFadeTransitionVisual` | property | public | `UnityEngine.CanvasGroup CanvasGroup { public get; }` | `Assets/UnityArchitect/Modules/Transition/Runtime/Unity/UnityCanvasGroupFadeTransitionVisual.cs` | `passive-owning-contract-review` |
| `api:176b9d92a2ce4e325360c1823097944390f4290a9717891444c95c0de5b25f83` | `UnityArchitect.Platforms.Unity.Transition` | `UnityArchitect.Platforms.Unity.Transition.UnityCanvasGroupFadeTransitionVisual` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Transition.UnityCanvasGroupFadeTransitionVisual : UnityArchitect.Platforms.Unity.Transition.UnityTransitionVisual` | `Assets/UnityArchitect/Modules/Transition/Runtime/Unity/UnityCanvasGroupFadeTransitionVisual.cs` | `fresh-reference-candidate` |
| `api:14b4f046beb3453ec5f1cdd2842e4842c527933d7a42bc6b20f2ce90c622c141` | `UnityArchitect.Platforms.Unity.Transition` | `UnityArchitect.Platforms.Unity.Transition.UnityTransitionInputBlocker` | constructor | public | `public ctor()` | `Assets/UnityArchitect/Modules/Transition/Runtime/Unity/UnityTransitionInputBlocker.cs` | `missing` |
| `api:098787f1c8701a1d7083c35ee0dd3d3bddbb4f82e130155f090cd9c21b2139d7` | `UnityArchitect.Platforms.Unity.Transition` | `UnityArchitect.Platforms.Unity.Transition.UnityTransitionInputBlocker` | method | public | `public System.Void Validate()` | `Assets/UnityArchitect/Modules/Transition/Runtime/Unity/UnityTransitionInputBlocker.cs` | `stale-reference-candidate` |
| `api:4631f7bae79fa5c422db1cc576ddbf7cb811314f5c56bf119beccb3b3dc9fdcb` | `UnityArchitect.Platforms.Unity.Transition` | `UnityArchitect.Platforms.Unity.Transition.UnityTransitionInputBlocker` | property | public | `System.Boolean IsBlocking { public get; }` | `Assets/UnityArchitect/Modules/Transition/Runtime/Unity/UnityTransitionInputBlocker.cs` | `stale-reference-candidate` |
| `api:a84f4ee599f809c6a8b94fab3dd93ad73df0493d6cb0bd4734f0d65380caf87b` | `UnityArchitect.Platforms.Unity.Transition` | `UnityArchitect.Platforms.Unity.Transition.UnityTransitionInputBlocker` | property | public | `UnityEngine.CanvasGroup CanvasGroup { public get; }` | `Assets/UnityArchitect/Modules/Transition/Runtime/Unity/UnityTransitionInputBlocker.cs` | `stale-reference-candidate` |
| `api:288065ca126d8498ee0e98c7db3ddefabf789462cfffe23f0d623f0fc4cf8228` | `UnityArchitect.Platforms.Unity.Transition` | `UnityArchitect.Platforms.Unity.Transition.UnityTransitionInputBlocker` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Transition.UnityTransitionInputBlocker : UnityEngine.MonoBehaviour` | `Assets/UnityArchitect/Modules/Transition/Runtime/Unity/UnityTransitionInputBlocker.cs` | `stale-reference-candidate` |
| `api:d1ac784f218742ae5d703ac5d012fb2fb357241b0e650f6979255626d9b93a14` | `UnityArchitect.Platforms.Unity.Transition` | `UnityArchitect.Platforms.Unity.Transition.UnityTransitionModule` | constructor | public | `public ctor(UnityEngine.Transform applicationRoot, UnityArchitect.Platforms.Unity.Transition.UnityTransitionVisual visual, UnityArchitect.Platforms.Unity.Transition.UnityTransitionInputBlocker inputBlocker, UnityArchitect.Platforms.Unity.Transition.TransitionConfig config)` | `Assets/UnityArchitect/Modules/Transition/Runtime/Unity/UnityTransitionModule.cs` | `missing` |
| `api:fcc1dc4b4fda893d704323f3647c7ad4af605dc56d35639fb58d8b2f0c91fa92` | `UnityArchitect.Platforms.Unity.Transition` | `UnityArchitect.Platforms.Unity.Transition.UnityTransitionModule` | method | public | `public sealed override System.Void ConfigureServices(UnityArchitect.Core.DependencyInjection.ServiceCollection services)` | `Assets/UnityArchitect/Modules/Transition/Runtime/Unity/UnityTransitionModule.cs` | `missing` |
| `api:75f3592b3e9c8e08371742903fa797ba38956e80475ff0eeb373f6670929bf7e` | `UnityArchitect.Platforms.Unity.Transition` | `UnityArchitect.Platforms.Unity.Transition.UnityTransitionModule` | property | public | ` sealed overrideSystem.Collections.Generic.IReadOnlyList&lt;System.Type&gt; Dependencies { public get; }` | `Assets/UnityArchitect/Modules/Transition/Runtime/Unity/UnityTransitionModule.cs` | `passive-owning-contract-review` |
| `api:df15ba649bae6d0c240b19f116cfb029f539673c28cb059b4719cd32ea672053` | `UnityArchitect.Platforms.Unity.Transition` | `UnityArchitect.Platforms.Unity.Transition.UnityTransitionModule` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Transition.UnityTransitionModule : UnityArchitect.Core.Modules.IModule` | `Assets/UnityArchitect/Modules/Transition/Runtime/Unity/UnityTransitionModule.cs` | `fresh-reference-candidate` |
| `api:44d236a97b9eadeb5573d7ea2588675e2906e5ecc1d60fdad4d090c77ad47134` | `UnityArchitect.Platforms.Unity.Transition` | `UnityArchitect.Platforms.Unity.Transition.UnityTransitionSetup` | constructor | public | `public ctor()` | `Assets/UnityArchitect/Modules/Transition/Runtime/Unity/UnityTransitionSetup.cs` | `missing` |
| `api:7d0809e43d57fb5d99ec42c081dd842922f7008548eeca96af576a1272118a78` | `UnityArchitect.Platforms.Unity.Transition` | `UnityArchitect.Platforms.Unity.Transition.UnityTransitionSetup` | method | public | `public System.Void Configure(UnityArchitect.Core.Application.ApplicationBuilder builder, UnityEngine.Transform applicationRoot)` | `Assets/UnityArchitect/Modules/Transition/Runtime/Unity/UnityTransitionSetup.cs` | `fresh-reference-candidate` |
| `api:d0977eca10b31e59771a5fc02ad8f4e8d9e95e8dc9db51ac0d68cc760b64ee6a` | `UnityArchitect.Platforms.Unity.Transition` | `UnityArchitect.Platforms.Unity.Transition.UnityTransitionSetup` | method | public | `public System.Void ValidateSetup()` | `Assets/UnityArchitect/Modules/Transition/Runtime/Unity/UnityTransitionSetup.cs` | `fresh-reference-candidate` |
| `api:c29c026c1bbf8416be46c87caeb7f426b73cbba6b51c3a9ff1d2fcceb95e5135` | `UnityArchitect.Platforms.Unity.Transition` | `UnityArchitect.Platforms.Unity.Transition.UnityTransitionSetup` | property | public | `UnityArchitect.Platforms.Unity.Transition.TransitionConfig Config { public get; }` | `Assets/UnityArchitect/Modules/Transition/Runtime/Unity/UnityTransitionSetup.cs` | `passive-owning-contract-review` |
| `api:5d5f51c8bc2c366959088260b1c2785b2f729a565c05bd7c72582e0c1e31ffa7` | `UnityArchitect.Platforms.Unity.Transition` | `UnityArchitect.Platforms.Unity.Transition.UnityTransitionSetup` | property | public | `UnityArchitect.Platforms.Unity.Transition.UnityTransitionInputBlocker InputBlocker { public get; }` | `Assets/UnityArchitect/Modules/Transition/Runtime/Unity/UnityTransitionSetup.cs` | `passive-owning-contract-review` |
| `api:e812d25378866c71655efd13861d21436d10b6095e52a495c9ab7319a9512e6a` | `UnityArchitect.Platforms.Unity.Transition` | `UnityArchitect.Platforms.Unity.Transition.UnityTransitionSetup` | property | public | `UnityArchitect.Platforms.Unity.Transition.UnityTransitionVisual Visual { public get; }` | `Assets/UnityArchitect/Modules/Transition/Runtime/Unity/UnityTransitionSetup.cs` | `passive-owning-contract-review` |
| `api:15932c5310eb5c0fd46704d9dc0317f014bf26e266bde40df86ddb2bf9a43754` | `UnityArchitect.Platforms.Unity.Transition` | `UnityArchitect.Platforms.Unity.Transition.UnityTransitionSetup` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Transition.UnityTransitionSetup : UnityEngine.MonoBehaviour` | `Assets/UnityArchitect/Modules/Transition/Runtime/Unity/UnityTransitionSetup.cs` | `fresh-reference-candidate` |
| `api:d2f288b02f0ca655e9a77bc94e041d31446ee6264b69c2b06448d0f056bf5371` | `UnityArchitect.Platforms.Unity.Transition` | `UnityArchitect.Platforms.Unity.Transition.UnityTransitionVisual` | constructor | protected | `protected ctor()` | `Assets/UnityArchitect/Modules/Transition/Runtime/Unity/UnityTransitionVisual.cs` | `stale-reference-candidate` |
| `api:2857fcaf053f42370bcffd984dcff35e1086a310d7aefb9a8b4c1f16ee97794e` | `UnityArchitect.Platforms.Unity.Transition` | `UnityArchitect.Platforms.Unity.Transition.UnityTransitionVisual` | method | public | `public abstract Cysharp.Threading.Tasks.UniTask CoverAsync(System.Single duration, System.Threading.CancellationToken cancellationToken = null)` | `Assets/UnityArchitect/Modules/Transition/Runtime/Unity/UnityTransitionVisual.cs` | `stale-reference-candidate` |
| `api:7005f6484dd0a443f09ad2f4f0494306ec0c69930c230a80e4f21c42c3c29949` | `UnityArchitect.Platforms.Unity.Transition` | `UnityArchitect.Platforms.Unity.Transition.UnityTransitionVisual` | method | public | `public abstract Cysharp.Threading.Tasks.UniTask RevealAsync(System.Single duration, System.Threading.CancellationToken cancellationToken = null)` | `Assets/UnityArchitect/Modules/Transition/Runtime/Unity/UnityTransitionVisual.cs` | `stale-reference-candidate` |
| `api:72ca566849e756662435804b997eda4f80a1e6b0eddf2272c52c5fd2720fbaae` | `UnityArchitect.Platforms.Unity.Transition` | `UnityArchitect.Platforms.Unity.Transition.UnityTransitionVisual` | method | public | `public abstract System.Void SetCoveredImmediate()` | `Assets/UnityArchitect/Modules/Transition/Runtime/Unity/UnityTransitionVisual.cs` | `stale-reference-candidate` |
| `api:34f01481dfba50fff6eab3b15b62e83bc744157691963fbe4cd4e7004eb9c38a` | `UnityArchitect.Platforms.Unity.Transition` | `UnityArchitect.Platforms.Unity.Transition.UnityTransitionVisual` | method | public | `public abstract System.Void SetRevealedImmediate()` | `Assets/UnityArchitect/Modules/Transition/Runtime/Unity/UnityTransitionVisual.cs` | `stale-reference-candidate` |
| `api:cecbf738e5c2593ceb49c0ffbf96a2f1daa6d30b2ee7b347c7180ebd26db29e6` | `UnityArchitect.Platforms.Unity.Transition` | `UnityArchitect.Platforms.Unity.Transition.UnityTransitionVisual` | method | public | `public abstract System.Void Validate()` | `Assets/UnityArchitect/Modules/Transition/Runtime/Unity/UnityTransitionVisual.cs` | `stale-reference-candidate` |
| `api:2c596e03c65bddafc474e9e10eeebcea658bd03f72efd694c443c837f0f21839` | `UnityArchitect.Platforms.Unity.Transition` | `UnityArchitect.Platforms.Unity.Transition.UnityTransitionVisual` | property | public | ` abstractSystem.Boolean IsCovered { public get; }` | `Assets/UnityArchitect/Modules/Transition/Runtime/Unity/UnityTransitionVisual.cs` | `stale-reference-candidate` |
| `api:ccbd2e76176ced5205b1e4addc2375f087895007152089fd296bdac17c58008f` | `UnityArchitect.Platforms.Unity.Transition` | `UnityArchitect.Platforms.Unity.Transition.UnityTransitionVisual` | type | public | `public abstract class UnityArchitect.Platforms.Unity.Transition.UnityTransitionVisual : UnityEngine.MonoBehaviour` | `Assets/UnityArchitect/Modules/Transition/Runtime/Unity/UnityTransitionVisual.cs` | `stale-reference-candidate` |
| `api:c12c6cc098d160b4c06b67c03d84686ddaaa241fea50737f7751e484265b7af0` | `UnityArchitect.Platforms.Unity.Transition.Editor` | `UnityArchitect.Platforms.Unity.Transition.Editor.UnityTransitionSetupEditor` | constructor | public | `public ctor()` | `Assets/UnityArchitect/Modules/Transition/Editor/UnityTransitionSetupEditor.cs` | `missing` |
| `api:99efc7cf7865d16cbb1b6555e85516e0a8f26a12ecd64320eef783ce9e47fe08` | `UnityArchitect.Platforms.Unity.Transition.Editor` | `UnityArchitect.Platforms.Unity.Transition.Editor.UnityTransitionSetupEditor` | method | public | `public override System.Void OnInspectorGUI()` | `Assets/UnityArchitect/Modules/Transition/Editor/UnityTransitionSetupEditor.cs` | `missing` |
| `api:60f4b9d28b1966967b4fff7a82051d21b1b8ebc3af779bcc8a35611eb2f56d86` | `UnityArchitect.Platforms.Unity.Transition.Editor` | `UnityArchitect.Platforms.Unity.Transition.Editor.UnityTransitionSetupEditor` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Transition.Editor.UnityTransitionSetupEditor : UnityEditor.Editor` | `Assets/UnityArchitect/Modules/Transition/Editor/UnityTransitionSetupEditor.cs` | `missing` |

## Deferred work

Promote individual APIs or this module only after the canonical coverage ledger records the owning contract and current evidence. Provider/device boundaries and missing candidates remain explicit; this generated file never changes those semantic decisions.
