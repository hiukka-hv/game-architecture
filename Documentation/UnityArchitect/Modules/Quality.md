---
document_id: "UA-MODULE-QUALITY"
title: "Quality"
document_type: "module"
status: "generated-current"
verification_level: "mixed-curated-and-inventory"
implementation_state: "Inventory Pending"
last_verified_at: "2026-11-28T05:33:57.0381910Z"
project_fingerprint: "a96c4f715cdfffa03dc2d16b5ac9a09448cc9a0470cd5482f8f88aeac1c342b3"
source_scope:
  - ".agents/knowledge/foundation-public-api-inventory.json"
  - ".agents/knowledge/foundation-public-api-evidence-candidates.json"
  - ".agents/knowledge/module-public-api-coverage-ledger.md"
  - "Library/UnityArchitect/Architecture/manifest.json"
  - "Assets/UnityArchitect/Modules/Quality/README.md"
---
# Quality

Stable quality preset contracts, Unity quality-level and frame-rate application, and focused configuration authoring for Unity Architect projects.

## Evidence classification

- Curated ledger status: **Inventory Pending**.
- Inventory campaign: `1`.
- Public types: **11**.
- Public API entries: **48**.
- API inventory proves surface identity only. Candidate references below are navigation evidence, not behavioral verification.
- Canonical operational guide: [Assets/UnityArchitect/Modules/Quality/README.md](../../../Assets/UnityArchitect/Modules/Quality/README.md).
- Coverage ledger: [module-public-api-coverage-ledger.md](../../../.agents/knowledge/module-public-api-coverage-ledger.md).

## Runtime composition records

| Module type | Assembly | Layer | Declared module dependencies | Status |
|---|---|---|---|---|
| `UnityArchitect.Platforms.Unity.Quality.UnityQualityModule` | `UnityArchitect.Platforms.Unity.Quality` | Unity Adapter | — | Requires runtime composition |
| `UnityArchitect.Systems.Quality.QualityModule` | `UnityArchitect.Systems.Quality` | Engine Independent | — | Captured |

## Assemblies and dependency boundary

| Assembly | Owner kind | Source mode | Types | APIs |
|---|---|---|---:|---:|
| `UnityArchitect.Platforms.Unity.Quality` | module | compiled-metadata | 4 | 18 |
| `UnityArchitect.Platforms.Unity.Quality.Editor` | module | compiled-metadata | 1 | 3 |
| `UnityArchitect.Systems.Quality` | module | compiled-metadata | 6 | 27 |

Internal assembly references outside this owner:

- `UnityArchitect.Core`
- `UnityArchitect.Platforms.Unity.EditorUi`
- `UnityArchitect.Platforms.Unity.Threading`
- `UnityArchitect.Systems.Threading`

## Source and package adoption

Project-authored source boundaries observed in the inventory:

- `Assets/UnityArchitect/Modules/Quality/Editor`
- `Assets/UnityArchitect/Modules/Quality/Runtime`

Package specifications that include this owner's source:

| Package | Version | Description | Dependencies |
|---|---|---|---|
| `com.unityarchitect.quality` | `0.1.0-beta.3` | Stable quality preset contracts, Unity quality-level and frame-rate application, and focused configuration authoring for Unity Architect projects. | com.unityarchitect.core, com.unityarchitect.editor-ui, com.unityarchitect.threading |

## Validation and lifecycle review boundary

| Candidate class | Count | Meaning |
|---|---:|---|
| `fresh-reference-candidate` | 21 | Fresh reference candidate |
| `missing` | 17 | No compiled-reference candidate |
| `passive-owning-contract-review` | 10 | Owning-contract review candidate |
| `provider-pending` | 0 | Provider/device review pending |
| `stale-reference-candidate` | 0 | Stale reference candidate |

Lifecycle-related types found by name (review candidates, not proof):

- None found by the bounded naming scan.

## Public API inventory

Each `api:<sha256>` value is a stable inventory identifier. Readiness is only a pointer to possible evidence.

| Stable API ID | Assembly | Declaring type | Kind | Visibility | Signature | Source | Readiness |
|---|---|---|---|---|---|---|---|
| `api:28f38ce88e8b7bead95c854f4ada9321d34a44a756b6138de5e9e0369410cd99` | `UnityArchitect.Platforms.Unity.Quality` | `UnityArchitect.Platforms.Unity.Quality.QualityConfig` | constructor | public | `public ctor()` | `Assets/UnityArchitect/Modules/Quality/Runtime/Unity/QualityConfig.cs` | `missing` |
| `api:5eb96c6dfa088872009b0a17cb470ee35460163e55264bb9a44b4735f06c595f` | `UnityArchitect.Platforms.Unity.Quality` | `UnityArchitect.Platforms.Unity.Quality.QualityConfig` | field | public | `public static const System.Int32 MaximumTargetFrameRate = 360` | `Assets/UnityArchitect/Modules/Quality/Runtime/Unity/QualityConfig.cs` | `passive-owning-contract-review` |
| `api:ae44d41ae5d3f9f57908c5dd2232b739b3314260db5aab5465ea6a43c8cab0fd` | `UnityArchitect.Platforms.Unity.Quality` | `UnityArchitect.Platforms.Unity.Quality.QualityConfig` | method | public | `public System.Void Validate()` | `Assets/UnityArchitect/Modules/Quality/Runtime/Unity/QualityConfig.cs` | `fresh-reference-candidate` |
| `api:89dd4ebeb25170e7ba949a88e78315b428fdd751b172d472ac0fb5eedc9be058` | `UnityArchitect.Platforms.Unity.Quality` | `UnityArchitect.Platforms.Unity.Quality.QualityConfig` | property | public | `System.Collections.Generic.IReadOnlyList&lt;UnityArchitect.Platforms.Unity.Quality.UnityQualityPresetConfig&gt; Presets { public get; }` | `Assets/UnityArchitect/Modules/Quality/Runtime/Unity/QualityConfig.cs` | `fresh-reference-candidate` |
| `api:30f6245fe5e021347b7ce9975d12aac75f6580c7dee1ff96ca4d617b044b8d03` | `UnityArchitect.Platforms.Unity.Quality` | `UnityArchitect.Platforms.Unity.Quality.QualityConfig` | property | public | `System.String DefaultPresetId { public get; }` | `Assets/UnityArchitect/Modules/Quality/Runtime/Unity/QualityConfig.cs` | `fresh-reference-candidate` |
| `api:eeb725ee51da74eb5ec1d8ea71d7e25ea65e41ff0521536ab1e528ef82d9f3f9` | `UnityArchitect.Platforms.Unity.Quality` | `UnityArchitect.Platforms.Unity.Quality.QualityConfig` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Quality.QualityConfig : UnityEngine.ScriptableObject` | `Assets/UnityArchitect/Modules/Quality/Runtime/Unity/QualityConfig.cs` | `fresh-reference-candidate` |
| `api:7582a2a09c18d6e13b2b4f6cae194dcc7325e39c211a37c573715cd9f52c596b` | `UnityArchitect.Platforms.Unity.Quality` | `UnityArchitect.Platforms.Unity.Quality.UnityQualityModule` | constructor | public | `public ctor(UnityArchitect.Platforms.Unity.Quality.QualityConfig config)` | `Assets/UnityArchitect/Modules/Quality/Runtime/Unity/UnityQualityModule.cs` | `missing` |
| `api:cd50f8946188bd205078288ce495cefb405a0c3f88118d31a665134ee08869ab` | `UnityArchitect.Platforms.Unity.Quality` | `UnityArchitect.Platforms.Unity.Quality.UnityQualityModule` | method | public | `public sealed override System.Void ConfigureServices(UnityArchitect.Core.DependencyInjection.ServiceCollection services)` | `Assets/UnityArchitect/Modules/Quality/Runtime/Unity/UnityQualityModule.cs` | `missing` |
| `api:c6cf8d1458b41e37b9deafdcf1ed53468ae8b4df6771199a84015f34b837a56d` | `UnityArchitect.Platforms.Unity.Quality` | `UnityArchitect.Platforms.Unity.Quality.UnityQualityModule` | property | public | ` sealed overrideSystem.Collections.Generic.IReadOnlyList&lt;System.Type&gt; Dependencies { public get; }` | `Assets/UnityArchitect/Modules/Quality/Runtime/Unity/UnityQualityModule.cs` | `missing` |
| `api:673034a31deea2b54be38d0c30631a55eb94f7a4ea495454e2cce0d740f820da` | `UnityArchitect.Platforms.Unity.Quality` | `UnityArchitect.Platforms.Unity.Quality.UnityQualityModule` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Quality.UnityQualityModule : UnityArchitect.Core.Modules.IModule` | `Assets/UnityArchitect/Modules/Quality/Runtime/Unity/UnityQualityModule.cs` | `missing` |
| `api:4dc384ccc8053b810b3e225ea8a58ec70cf169c78597ecc5d93ff0dc2e950e43` | `UnityArchitect.Platforms.Unity.Quality` | `UnityArchitect.Platforms.Unity.Quality.UnityQualityPresetConfig` | constructor | public | `public ctor(System.String id, System.String qualityLevelName, System.Int32 targetFrameRate, System.Boolean applyExpensiveChanges)` | `` | `missing` |
| `api:22001453fb0c69511178cde7901454822eb4ffb00ed793b3a3bae0c1143fe957` | `UnityArchitect.Platforms.Unity.Quality` | `UnityArchitect.Platforms.Unity.Quality.UnityQualityPresetConfig` | property | public | `System.Boolean ApplyExpensiveChanges { public get; }` | `` | `passive-owning-contract-review` |
| `api:84e5c2fb4cd0a1ca58746331b500a7025aed60524e3cd9485856673de7f277ef` | `UnityArchitect.Platforms.Unity.Quality` | `UnityArchitect.Platforms.Unity.Quality.UnityQualityPresetConfig` | property | public | `System.Int32 TargetFrameRate { public get; }` | `` | `passive-owning-contract-review` |
| `api:95cbb244c52944d1cfc9cb57e27a3a1452f497b2bc94fd9917bc8bec68fe6a73` | `UnityArchitect.Platforms.Unity.Quality` | `UnityArchitect.Platforms.Unity.Quality.UnityQualityPresetConfig` | property | public | `System.String Id { public get; }` | `` | `fresh-reference-candidate` |
| `api:26acd08df04f0bac83f66bde97cd67e55b10002be71255131c6a57362f7bcb0a` | `UnityArchitect.Platforms.Unity.Quality` | `UnityArchitect.Platforms.Unity.Quality.UnityQualityPresetConfig` | property | public | `System.String QualityLevelName { public get; }` | `` | `fresh-reference-candidate` |
| `api:1af591b936db649b4a9ec326d972787588a0472a041816bc279291f587944313` | `UnityArchitect.Platforms.Unity.Quality` | `UnityArchitect.Platforms.Unity.Quality.UnityQualityPresetConfig` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Quality.UnityQualityPresetConfig` | `` | `fresh-reference-candidate` |
| `api:9122eba0858bfdc8bacf481f22dc6b0b4bd6ca8b8e885addc418ec786a26f3a8` | `UnityArchitect.Platforms.Unity.Quality` | `UnityArchitect.Platforms.Unity.Quality.UnityQualityServiceCollectionExtensions` | method | public | `public static UnityArchitect.Core.DependencyInjection.ServiceCollection AddUnityQuality(UnityArchitect.Core.DependencyInjection.ServiceCollection services, UnityArchitect.Platforms.Unity.Quality.QualityConfig config)` | `Assets/UnityArchitect/Modules/Quality/Runtime/Unity/UnityQualityServiceCollectionExtensions.cs` | `fresh-reference-candidate` |
| `api:a10819be90554ea0bc3a6b83949c6a7d28004074015b89c0f2f8b37dfe36f85f` | `UnityArchitect.Platforms.Unity.Quality` | `UnityArchitect.Platforms.Unity.Quality.UnityQualityServiceCollectionExtensions` | type | public | `public static class UnityArchitect.Platforms.Unity.Quality.UnityQualityServiceCollectionExtensions` | `Assets/UnityArchitect/Modules/Quality/Runtime/Unity/UnityQualityServiceCollectionExtensions.cs` | `fresh-reference-candidate` |
| `api:87d9cf7af12284a6d776ec83234b84795db0ac4f6e203f5aac0b191aa0466e13` | `UnityArchitect.Platforms.Unity.Quality.Editor` | `UnityArchitect.Platforms.Unity.Quality.Editor.QualityConfigEditor` | constructor | public | `public ctor()` | `Assets/UnityArchitect/Modules/Quality/Editor/QualityConfigEditor.cs` | `missing` |
| `api:3f5e9f65f65163f764df7b6f74914312716680bce203761b757e82b229b1760e` | `UnityArchitect.Platforms.Unity.Quality.Editor` | `UnityArchitect.Platforms.Unity.Quality.Editor.QualityConfigEditor` | method | public | `public override System.Void OnInspectorGUI()` | `Assets/UnityArchitect/Modules/Quality/Editor/QualityConfigEditor.cs` | `missing` |
| `api:801ac6ba2450389a112dadfc1563f6e9dd41cb1e308335b2ee9fd2a8d46b3e49` | `UnityArchitect.Platforms.Unity.Quality.Editor` | `UnityArchitect.Platforms.Unity.Quality.Editor.QualityConfigEditor` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Quality.Editor.QualityConfigEditor : UnityEditor.Editor` | `Assets/UnityArchitect/Modules/Quality/Editor/QualityConfigEditor.cs` | `fresh-reference-candidate` |
| `api:40cfb4a93375bc538f9fddfdb824e0d6ed4be64a1659e0245649548df59d80a1` | `UnityArchitect.Systems.Quality` | `UnityArchitect.Systems.Quality.IQualityProvider` | method | public | `public abstract UnityArchitect.Systems.Quality.QualityApplyResult TryApply(System.String presetId)` | `Assets/UnityArchitect/Modules/Quality/Runtime/Domain/IQualityProvider.cs` | `missing` |
| `api:0de8b0cca71d4e8eed02f7faff6071bb6cab4028d6a31afa89071760630d99ae` | `UnityArchitect.Systems.Quality` | `UnityArchitect.Systems.Quality.IQualityProvider` | property | public | ` abstractSystem.Collections.Generic.IReadOnlyList&lt;UnityArchitect.Systems.Quality.QualityPreset&gt; Presets { public get; }` | `Assets/UnityArchitect/Modules/Quality/Runtime/Domain/IQualityProvider.cs` | `missing` |
| `api:4f098f7ba5d62067bfaf2e7174fcf70e679d2b3d99d21787a66f3eb8a562ae23` | `UnityArchitect.Systems.Quality` | `UnityArchitect.Systems.Quality.IQualityProvider` | property | public | ` abstractSystem.String CurrentPresetId { public get; }` | `Assets/UnityArchitect/Modules/Quality/Runtime/Domain/IQualityProvider.cs` | `missing` |
| `api:7282f2c26d6088650a5295d3aa82a062d36b6a93036db5a4cb6b3d34289fb9c3` | `UnityArchitect.Systems.Quality` | `UnityArchitect.Systems.Quality.IQualityProvider` | property | public | ` abstractSystem.String DefaultPresetId { public get; }` | `Assets/UnityArchitect/Modules/Quality/Runtime/Domain/IQualityProvider.cs` | `missing` |
| `api:f03fca43c22a2cb9c07a95bbb5e356dd2b027adda666bee01ed9bf756e9948f3` | `UnityArchitect.Systems.Quality` | `UnityArchitect.Systems.Quality.IQualityProvider` | type | public | `public abstract interface UnityArchitect.Systems.Quality.IQualityProvider` | `Assets/UnityArchitect/Modules/Quality/Runtime/Domain/IQualityProvider.cs` | `missing` |
| `api:f92860a3516feffe3cdac63a6a5cf429189f23eb7737ba5903c36ea1dd08a57a` | `UnityArchitect.Systems.Quality` | `UnityArchitect.Systems.Quality.IQualityService` | method | public | `public abstract UnityArchitect.Systems.Quality.QualityApplyResult TryApply(System.String presetId)` | `Assets/UnityArchitect/Modules/Quality/Runtime/Domain/IQualityService.cs` | `fresh-reference-candidate` |
| `api:3a635c1c425e28635b86a64b46d30b2eb350dcd7e70b327a1038ecd944eaa8e6` | `UnityArchitect.Systems.Quality` | `UnityArchitect.Systems.Quality.IQualityService` | property | public | ` abstractSystem.Collections.Generic.IReadOnlyList&lt;UnityArchitect.Systems.Quality.QualityPreset&gt; Presets { public get; }` | `Assets/UnityArchitect/Modules/Quality/Runtime/Domain/IQualityService.cs` | `fresh-reference-candidate` |
| `api:1636b959d638c8898f39a06c44fb7c2561222d828de882ea7ead93e68cb0f70b` | `UnityArchitect.Systems.Quality` | `UnityArchitect.Systems.Quality.IQualityService` | property | public | ` abstractSystem.String CurrentPresetId { public get; }` | `Assets/UnityArchitect/Modules/Quality/Runtime/Domain/IQualityService.cs` | `fresh-reference-candidate` |
| `api:383ecd8e431fb26256f8581c1a09200dd18b3e710fb747f978eeca888475390d` | `UnityArchitect.Systems.Quality` | `UnityArchitect.Systems.Quality.IQualityService` | property | public | ` abstractSystem.String DefaultPresetId { public get; }` | `Assets/UnityArchitect/Modules/Quality/Runtime/Domain/IQualityService.cs` | `fresh-reference-candidate` |
| `api:676077aa84f394f2e9de8168f55db8dafbd3a29e561253955e74a1187e613f4a` | `UnityArchitect.Systems.Quality` | `UnityArchitect.Systems.Quality.IQualityService` | type | public | `public abstract interface UnityArchitect.Systems.Quality.IQualityService` | `Assets/UnityArchitect/Modules/Quality/Runtime/Domain/IQualityService.cs` | `fresh-reference-candidate` |
| `api:21be5f9f8e9922cefe7a32dd0cf59e6889c9874e38cedcafe6473bcd2fc7c8b6` | `UnityArchitect.Systems.Quality` | `UnityArchitect.Systems.Quality.QualityApplyResult` | enum-value | public | `public static const UnityArchitect.Systems.Quality.QualityApplyResult Applied = 0` | `` | `passive-owning-contract-review` |
| `api:18bed9d501aa3e964c0ea783118e6a9ebec389f1bf8df32987a82c8259e54548` | `UnityArchitect.Systems.Quality` | `UnityArchitect.Systems.Quality.QualityApplyResult` | enum-value | public | `public static const UnityArchitect.Systems.Quality.QualityApplyResult Failed = 4` | `` | `passive-owning-contract-review` |
| `api:9cce2e39e30ef2c641b1fdffe58970d4fd0a7a09865bafd32acb952933325b3c` | `UnityArchitect.Systems.Quality` | `UnityArchitect.Systems.Quality.QualityApplyResult` | enum-value | public | `public static const UnityArchitect.Systems.Quality.QualityApplyResult PresetNotFound = 2` | `` | `passive-owning-contract-review` |
| `api:5f9c4491e8da7091a33b8a4bb13f9f03e3d4ba65a02774b65a5b95ada83990ba` | `UnityArchitect.Systems.Quality` | `UnityArchitect.Systems.Quality.QualityApplyResult` | enum-value | public | `public static const UnityArchitect.Systems.Quality.QualityApplyResult Unchanged = 1` | `` | `passive-owning-contract-review` |
| `api:b8d9696f5f8d212da31af7729b0662468298c8f9b840d7bfab7b7ee7cd3b3b13` | `UnityArchitect.Systems.Quality` | `UnityArchitect.Systems.Quality.QualityApplyResult` | enum-value | public | `public static const UnityArchitect.Systems.Quality.QualityApplyResult WrongThread = 3` | `` | `passive-owning-contract-review` |
| `api:0e9be8eb85ef5df50ce8907a0685a6b1bea69602fdd7fa0a630dfc03f9e1ed39` | `UnityArchitect.Systems.Quality` | `UnityArchitect.Systems.Quality.QualityApplyResult` | type | public | `public sealed enum UnityArchitect.Systems.Quality.QualityApplyResult` | `` | `fresh-reference-candidate` |
| `api:cf85e2e65719aaa9a4f596800e7f463af91b4521685b7d2a58c754a5ff62fed7` | `UnityArchitect.Systems.Quality` | `UnityArchitect.Systems.Quality.QualityModule` | constructor | public | `public ctor()` | `Assets/UnityArchitect/Modules/Quality/Runtime/Domain/QualityModule.cs` | `missing` |
| `api:3b9993f465cc560f1c1930ffb207adcc3d3bab7f985c6b20e6e3d54bb557b40a` | `UnityArchitect.Systems.Quality` | `UnityArchitect.Systems.Quality.QualityModule` | method | public | `public sealed override System.Void ConfigureServices(UnityArchitect.Core.DependencyInjection.ServiceCollection services)` | `Assets/UnityArchitect/Modules/Quality/Runtime/Domain/QualityModule.cs` | `missing` |
| `api:142f01022ec9f8d490e0edf496e9721dcc144b0efb68cfc6ed186e29f1b1d1b9` | `UnityArchitect.Systems.Quality` | `UnityArchitect.Systems.Quality.QualityModule` | property | public | ` sealed overrideSystem.Collections.Generic.IReadOnlyList&lt;System.Type&gt; Dependencies { public get; }` | `Assets/UnityArchitect/Modules/Quality/Runtime/Domain/QualityModule.cs` | `missing` |
| `api:84a16778d01c54a084303df523984b7b6f091f2098796342a6f979dc79c41c47` | `UnityArchitect.Systems.Quality` | `UnityArchitect.Systems.Quality.QualityModule` | type | public | `public sealed class UnityArchitect.Systems.Quality.QualityModule : UnityArchitect.Core.Modules.IModule` | `Assets/UnityArchitect/Modules/Quality/Runtime/Domain/QualityModule.cs` | `missing` |
| `api:bb8c3e67aebdd99b4422ee532421bd669eae9444bf29fea8f77bef1bdf335963` | `UnityArchitect.Systems.Quality` | `UnityArchitect.Systems.Quality.QualityPreset` | constructor | public | `public ctor(System.String id, System.Int32 targetFrameRate)` | `Assets/UnityArchitect/Modules/Quality/Runtime/Domain/QualityTypes.cs` | `fresh-reference-candidate` |
| `api:96b27e3c6bcd9fd0fd96adc66e46bb01c8a83b939e2ebbd33653466ea3321e2e` | `UnityArchitect.Systems.Quality` | `UnityArchitect.Systems.Quality.QualityPreset` | property | public | `System.Int32 TargetFrameRate { public get; }` | `Assets/UnityArchitect/Modules/Quality/Runtime/Domain/QualityTypes.cs` | `passive-owning-contract-review` |
| `api:6902783e6cc01902d97ee0edee9ccee07830ef1f07f3393ac2158ccfc35c22a2` | `UnityArchitect.Systems.Quality` | `UnityArchitect.Systems.Quality.QualityPreset` | property | public | `System.String Id { public get; }` | `Assets/UnityArchitect/Modules/Quality/Runtime/Domain/QualityTypes.cs` | `fresh-reference-candidate` |
| `api:e706b802eb90a8aa3206e974dc7d936267344203a9e8cab3086ae70124896590` | `UnityArchitect.Systems.Quality` | `UnityArchitect.Systems.Quality.QualityPreset` | type | public | `public sealed class UnityArchitect.Systems.Quality.QualityPreset` | `Assets/UnityArchitect/Modules/Quality/Runtime/Domain/QualityTypes.cs` | `fresh-reference-candidate` |
| `api:d5724fce1aecde058aab5ce56c6d5a56284aa433907565a29720ae944fe3beec` | `UnityArchitect.Systems.Quality` | `UnityArchitect.Systems.Quality.QualityPresetIdValidator` | field | public | `public static const System.Int32 MaximumLength = 64` | `Assets/UnityArchitect/Modules/Quality/Runtime/Domain/QualityPresetIdValidator.cs` | `passive-owning-contract-review` |
| `api:e382dc23ee6e3f8f3dcfc6b619b5536584f3c68ff4fe27c27346c1800054ebff` | `UnityArchitect.Systems.Quality` | `UnityArchitect.Systems.Quality.QualityPresetIdValidator` | method | public | `public static System.String Normalize(System.String presetId)` | `Assets/UnityArchitect/Modules/Quality/Runtime/Domain/QualityPresetIdValidator.cs` | `fresh-reference-candidate` |
| `api:9edf35390ef7722ca80250459db319b69b4624637726ec233a04f8e34f4e2de2` | `UnityArchitect.Systems.Quality` | `UnityArchitect.Systems.Quality.QualityPresetIdValidator` | type | public | `public static class UnityArchitect.Systems.Quality.QualityPresetIdValidator` | `Assets/UnityArchitect/Modules/Quality/Runtime/Domain/QualityPresetIdValidator.cs` | `fresh-reference-candidate` |

## Deferred work

Promote individual APIs or this module only after the canonical coverage ledger records the owning contract and current evidence. Provider/device boundaries and missing candidates remain explicit; this generated file never changes those semantic decisions.
