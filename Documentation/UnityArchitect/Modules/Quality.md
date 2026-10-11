---
document_id: "UA-MODULE-QUALITY"
title: "Quality"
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
  - "Assets/UnityArchitect/Modules/Quality/README.md"
---
# Quality

Stable quality preset contracts, Unity quality-level and frame-rate application, and focused configuration authoring for Unity Architect projects.

## Evidence classification

- Curated ledger status: **Inventory Pending**.
- Inventory campaign: `1`.
- Public types: **11**.
- Public API entries: **38**.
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
| `UnityArchitect.Platforms.Unity.Quality` | module | source-fallback | 4 | 17 |
| `UnityArchitect.Platforms.Unity.Quality.Editor` | module | compiled-metadata | 1 | 3 |
| `UnityArchitect.Systems.Quality` | module | source-fallback | 6 | 18 |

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
| `com.unityarchitect.quality` | `0.1.0-beta.2` | Stable quality preset contracts, Unity quality-level and frame-rate application, and focused configuration authoring for Unity Architect projects. | com.unityarchitect.core, com.unityarchitect.threading |

## Validation and lifecycle review boundary

| Candidate class | Count | Meaning |
|---|---:|---|
| `fresh-reference-candidate` | 1 | Fresh reference candidate |
| `missing` | 2 | No compiled-reference candidate |
| `passive-owning-contract-review` | 0 | Owning-contract review candidate |
| `provider-pending` | 35 | Provider/device review pending |
| `stale-reference-candidate` | 0 | Stale reference candidate |

Lifecycle-related types found by name (review candidates, not proof):

- None found by the bounded naming scan.

## Public API inventory

Each `api:<sha256>` value is a stable inventory identifier. Readiness is only a pointer to possible evidence.

| Stable API ID | Assembly | Declaring type | Kind | Visibility | Signature | Source | Readiness |
|---|---|---|---|---|---|---|---|
| `api:97122049be85427148094d0d05d88ac33d22ec25d676490aee2fdc083a9e3f6a` | `UnityArchitect.Platforms.Unity.Quality` | `UnityArchitect.Platforms.Unity.Quality.QualityConfig` | field | public | `public const int MaximumTargetFrameRate = 360` | `Assets/UnityArchitect/Modules/Quality/Runtime/Unity/QualityConfig.cs` | `provider-pending` |
| `api:c3095426153bb715bdea514c717c5387ad254dee8586027f8c666e79b0bcc2d8` | `UnityArchitect.Platforms.Unity.Quality` | `UnityArchitect.Platforms.Unity.Quality.QualityConfig` | method | public | `public void Validate()` | `Assets/UnityArchitect/Modules/Quality/Runtime/Unity/QualityConfig.cs` | `provider-pending` |
| `api:e617fe3ace8213206b1b304b1b379cc5e6b787ac99bbc4703b4b9782aa2b1efb` | `UnityArchitect.Platforms.Unity.Quality` | `UnityArchitect.Platforms.Unity.Quality.QualityConfig` | property | public | `public IReadOnlyList&lt;UnityQualityPresetConfig&gt; Presets { get; }` | `Assets/UnityArchitect/Modules/Quality/Runtime/Unity/QualityConfig.cs` | `provider-pending` |
| `api:bfea0ad11357ec0a96b2586ac862c59c1a2ec0f9153e3f1310939fb0cfd71c2b` | `UnityArchitect.Platforms.Unity.Quality` | `UnityArchitect.Platforms.Unity.Quality.QualityConfig` | property | public | `public string DefaultPresetId { get; }` | `Assets/UnityArchitect/Modules/Quality/Runtime/Unity/QualityConfig.cs` | `provider-pending` |
| `api:10abfa7ffaf64c67cbb7220456429da560fa69c9b6c4fca6adc89fb97ac22ec1` | `UnityArchitect.Platforms.Unity.Quality` | `UnityArchitect.Platforms.Unity.Quality.QualityConfig` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Quality.QualityConfig : ScriptableObject` | `Assets/UnityArchitect/Modules/Quality/Runtime/Unity/QualityConfig.cs` | `provider-pending` |
| `api:ba68b2caccd01b5e5c184daaa019c06b4b301216793041167feced8e0594c34e` | `UnityArchitect.Platforms.Unity.Quality` | `UnityArchitect.Platforms.Unity.Quality.UnityQualityModule` | constructor | public | `public ctor(QualityConfig config)` | `Assets/UnityArchitect/Modules/Quality/Runtime/Unity/UnityQualityModule.cs` | `provider-pending` |
| `api:0a50c277590e7e9a95c219cc72dc2bd04008aecb5df30db7d7aa40d5cc658971` | `UnityArchitect.Platforms.Unity.Quality` | `UnityArchitect.Platforms.Unity.Quality.UnityQualityModule` | method | public | `public void ConfigureServices(ServiceCollection services)` | `Assets/UnityArchitect/Modules/Quality/Runtime/Unity/UnityQualityModule.cs` | `provider-pending` |
| `api:a7da6ecec9f06749118f6ffa347262bead7ab8718adbf5db6611723f0a26aab8` | `UnityArchitect.Platforms.Unity.Quality` | `UnityArchitect.Platforms.Unity.Quality.UnityQualityModule` | property | public | `public IReadOnlyList&lt;Type&gt; Dependencies { get; }` | `Assets/UnityArchitect/Modules/Quality/Runtime/Unity/UnityQualityModule.cs` | `provider-pending` |
| `api:16fde3abe9eb0962634276f252d3fe853d9bc7535b0e5b2e27784b94bcd6f526` | `UnityArchitect.Platforms.Unity.Quality` | `UnityArchitect.Platforms.Unity.Quality.UnityQualityModule` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Quality.UnityQualityModule : IModule` | `Assets/UnityArchitect/Modules/Quality/Runtime/Unity/UnityQualityModule.cs` | `provider-pending` |
| `api:c64383d9fa805717db9c2a155a2056e09119b0dffb32d891f84280b268627dd1` | `UnityArchitect.Platforms.Unity.Quality` | `UnityArchitect.Platforms.Unity.Quality.UnityQualityPresetConfig` | constructor | public | `public ctor(string id, string qualityLevelName, int targetFrameRate, bool applyExpensiveChanges)` | `Assets/UnityArchitect/Modules/Quality/Runtime/Unity/QualityConfig.cs` | `provider-pending` |
| `api:e93968536fe631664ed59c073d439143cd673d37a4f013e1796796d850d2c141` | `UnityArchitect.Platforms.Unity.Quality` | `UnityArchitect.Platforms.Unity.Quality.UnityQualityPresetConfig` | property | public | `public bool ApplyExpensiveChanges { get; }` | `Assets/UnityArchitect/Modules/Quality/Runtime/Unity/QualityConfig.cs` | `provider-pending` |
| `api:c09b971a6081d54b54623bd8541f5ab40ef9197f7bae2419bb9e69f115022f59` | `UnityArchitect.Platforms.Unity.Quality` | `UnityArchitect.Platforms.Unity.Quality.UnityQualityPresetConfig` | property | public | `public int TargetFrameRate { get; }` | `Assets/UnityArchitect/Modules/Quality/Runtime/Unity/QualityConfig.cs` | `provider-pending` |
| `api:666e3ed785830827c981c2b3e2816b365da5404ac10025a62b426f4d7ee2460b` | `UnityArchitect.Platforms.Unity.Quality` | `UnityArchitect.Platforms.Unity.Quality.UnityQualityPresetConfig` | property | public | `public string Id { get; }` | `Assets/UnityArchitect/Modules/Quality/Runtime/Unity/QualityConfig.cs` | `provider-pending` |
| `api:273564f894531096bf5dea3df9115f8582f8e21ebb6672d986ef2495589c5334` | `UnityArchitect.Platforms.Unity.Quality` | `UnityArchitect.Platforms.Unity.Quality.UnityQualityPresetConfig` | property | public | `public string QualityLevelName { get; }` | `Assets/UnityArchitect/Modules/Quality/Runtime/Unity/QualityConfig.cs` | `provider-pending` |
| `api:1af591b936db649b4a9ec326d972787588a0472a041816bc279291f587944313` | `UnityArchitect.Platforms.Unity.Quality` | `UnityArchitect.Platforms.Unity.Quality.UnityQualityPresetConfig` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Quality.UnityQualityPresetConfig` | `Assets/UnityArchitect/Modules/Quality/Runtime/Unity/QualityConfig.cs` | `provider-pending` |
| `api:1c5a9a9c5f92265a6d91bb5727a4682e6489c2598fdaa0ab5213d9d5465d3078` | `UnityArchitect.Platforms.Unity.Quality` | `UnityArchitect.Platforms.Unity.Quality.UnityQualityServiceCollectionExtensions` | method | public | `public static ServiceCollection AddUnityQuality(this ServiceCollection services, QualityConfig config)` | `Assets/UnityArchitect/Modules/Quality/Runtime/Unity/UnityQualityServiceCollectionExtensions.cs` | `provider-pending` |
| `api:a10819be90554ea0bc3a6b83949c6a7d28004074015b89c0f2f8b37dfe36f85f` | `UnityArchitect.Platforms.Unity.Quality` | `UnityArchitect.Platforms.Unity.Quality.UnityQualityServiceCollectionExtensions` | type | public | `public static class UnityArchitect.Platforms.Unity.Quality.UnityQualityServiceCollectionExtensions` | `Assets/UnityArchitect/Modules/Quality/Runtime/Unity/UnityQualityServiceCollectionExtensions.cs` | `provider-pending` |
| `api:87d9cf7af12284a6d776ec83234b84795db0ac4f6e203f5aac0b191aa0466e13` | `UnityArchitect.Platforms.Unity.Quality.Editor` | `UnityArchitect.Platforms.Unity.Quality.Editor.QualityConfigEditor` | constructor | public | `public ctor()` | `Assets/UnityArchitect/Modules/Quality/Editor/QualityConfigEditor.cs` | `missing` |
| `api:3f5e9f65f65163f764df7b6f74914312716680bce203761b757e82b229b1760e` | `UnityArchitect.Platforms.Unity.Quality.Editor` | `UnityArchitect.Platforms.Unity.Quality.Editor.QualityConfigEditor` | method | public | `public override System.Void OnInspectorGUI()` | `Assets/UnityArchitect/Modules/Quality/Editor/QualityConfigEditor.cs` | `missing` |
| `api:801ac6ba2450389a112dadfc1563f6e9dd41cb1e308335b2ee9fd2a8d46b3e49` | `UnityArchitect.Platforms.Unity.Quality.Editor` | `UnityArchitect.Platforms.Unity.Quality.Editor.QualityConfigEditor` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Quality.Editor.QualityConfigEditor : UnityEditor.Editor` | `Assets/UnityArchitect/Modules/Quality/Editor/QualityConfigEditor.cs` | `fresh-reference-candidate` |
| `api:269152108390ff389f7b288e80458013135c3bb5908dad9763558fcfcc3d8fe4` | `UnityArchitect.Systems.Quality` | `UnityArchitect.Systems.Quality.IQualityProvider` | type | public | `public interface UnityArchitect.Systems.Quality.IQualityProvider` | `Assets/UnityArchitect/Modules/Quality/Runtime/Domain/IQualityProvider.cs` | `provider-pending` |
| `api:2a58fe481d53ac3df3540e8b9b854ab637aacb3af7dbcf721fe2783ab5c6a3a0` | `UnityArchitect.Systems.Quality` | `UnityArchitect.Systems.Quality.IQualityService` | type | public | `public interface UnityArchitect.Systems.Quality.IQualityService` | `Assets/UnityArchitect/Modules/Quality/Runtime/Domain/IQualityService.cs` | `provider-pending` |
| `api:bbe5e197e1be3603076a9975716b39eaa0f139bea3e2f11a60c5cd329935345c` | `UnityArchitect.Systems.Quality` | `UnityArchitect.Systems.Quality.QualityApplyResult` | enum-value | public | `public Applied = 0` | `Assets/UnityArchitect/Modules/Quality/Runtime/Domain/QualityTypes.cs` | `provider-pending` |
| `api:d72531a350120be1a8b7ccbd631b4e4115f2e2484c85820be73ee02911c94a83` | `UnityArchitect.Systems.Quality` | `UnityArchitect.Systems.Quality.QualityApplyResult` | enum-value | public | `public Failed = 4` | `Assets/UnityArchitect/Modules/Quality/Runtime/Domain/QualityTypes.cs` | `provider-pending` |
| `api:f2f0e18dc63bc46af852212e66ee65f36e337335ca6ea2e1f1b8a4e957bc6b16` | `UnityArchitect.Systems.Quality` | `UnityArchitect.Systems.Quality.QualityApplyResult` | enum-value | public | `public PresetNotFound = 2` | `Assets/UnityArchitect/Modules/Quality/Runtime/Domain/QualityTypes.cs` | `provider-pending` |
| `api:072eef59937dc086feeb2afc24731af6c876fd76408ecb78c98cee27d0bae794` | `UnityArchitect.Systems.Quality` | `UnityArchitect.Systems.Quality.QualityApplyResult` | enum-value | public | `public Unchanged = 1` | `Assets/UnityArchitect/Modules/Quality/Runtime/Domain/QualityTypes.cs` | `provider-pending` |
| `api:e77311dad06fb58ba5792d14cee122393e437a98cc35bd04c0bb945df5a34e6c` | `UnityArchitect.Systems.Quality` | `UnityArchitect.Systems.Quality.QualityApplyResult` | enum-value | public | `public WrongThread = 3` | `Assets/UnityArchitect/Modules/Quality/Runtime/Domain/QualityTypes.cs` | `provider-pending` |
| `api:c7f3bab2abbc67c74df5e6e344b18bf1910aaff450b502b3f06af78e57007ee4` | `UnityArchitect.Systems.Quality` | `UnityArchitect.Systems.Quality.QualityApplyResult` | type | public | `public enum UnityArchitect.Systems.Quality.QualityApplyResult` | `Assets/UnityArchitect/Modules/Quality/Runtime/Domain/QualityTypes.cs` | `provider-pending` |
| `api:dfa20c07ffd22370d91957a71c15d89b62ab93af7e3a3cafc1f0496f37804bf4` | `UnityArchitect.Systems.Quality` | `UnityArchitect.Systems.Quality.QualityModule` | method | public | `public void ConfigureServices(ServiceCollection services)` | `Assets/UnityArchitect/Modules/Quality/Runtime/Domain/QualityModule.cs` | `provider-pending` |
| `api:ec24fa7be18f3cba756e561dcf1914c072b3518d59bf45806a3261dbc514da73` | `UnityArchitect.Systems.Quality` | `UnityArchitect.Systems.Quality.QualityModule` | property | public | `public IReadOnlyList&lt;Type&gt; Dependencies { get; }` | `Assets/UnityArchitect/Modules/Quality/Runtime/Domain/QualityModule.cs` | `provider-pending` |
| `api:e8fb5eea797a8ed8f831460b10b1df1093caada935f449d18913517b918dbd9c` | `UnityArchitect.Systems.Quality` | `UnityArchitect.Systems.Quality.QualityModule` | type | public | `public sealed class UnityArchitect.Systems.Quality.QualityModule : IModule` | `Assets/UnityArchitect/Modules/Quality/Runtime/Domain/QualityModule.cs` | `provider-pending` |
| `api:aae20e12b4f35ecfbb76d0c50061501cd267a67198b3de98a440c44fa3266d52` | `UnityArchitect.Systems.Quality` | `UnityArchitect.Systems.Quality.QualityPreset` | constructor | public | `public ctor(string id, int targetFrameRate)` | `Assets/UnityArchitect/Modules/Quality/Runtime/Domain/QualityTypes.cs` | `provider-pending` |
| `api:beaddbdeeffa1fa93a44bab51c307015d2511722e80695405f81bbe88cebd3cb` | `UnityArchitect.Systems.Quality` | `UnityArchitect.Systems.Quality.QualityPreset` | property | public | `public int TargetFrameRate { get; }` | `Assets/UnityArchitect/Modules/Quality/Runtime/Domain/QualityTypes.cs` | `provider-pending` |
| `api:bb1c07f40980ba04506accb113386ebd1a00fbd8a200da63ab5eec01a020a971` | `UnityArchitect.Systems.Quality` | `UnityArchitect.Systems.Quality.QualityPreset` | property | public | `public string Id { get; }` | `Assets/UnityArchitect/Modules/Quality/Runtime/Domain/QualityTypes.cs` | `provider-pending` |
| `api:e706b802eb90a8aa3206e974dc7d936267344203a9e8cab3086ae70124896590` | `UnityArchitect.Systems.Quality` | `UnityArchitect.Systems.Quality.QualityPreset` | type | public | `public sealed class UnityArchitect.Systems.Quality.QualityPreset` | `Assets/UnityArchitect/Modules/Quality/Runtime/Domain/QualityTypes.cs` | `provider-pending` |
| `api:e4dd478451b301d26d3887bbed7e9616487a74a61da3519646f7103fa0d08279` | `UnityArchitect.Systems.Quality` | `UnityArchitect.Systems.Quality.QualityPresetIdValidator` | field | public | `public const int MaximumLength = 64` | `Assets/UnityArchitect/Modules/Quality/Runtime/Domain/QualityPresetIdValidator.cs` | `provider-pending` |
| `api:93e319d85675e40a3ee75822cb43a8fd8a7506e1c40655823582e0617fa45af8` | `UnityArchitect.Systems.Quality` | `UnityArchitect.Systems.Quality.QualityPresetIdValidator` | method | public | `public static string Normalize(string presetId)` | `Assets/UnityArchitect/Modules/Quality/Runtime/Domain/QualityPresetIdValidator.cs` | `provider-pending` |
| `api:9edf35390ef7722ca80250459db319b69b4624637726ec233a04f8e34f4e2de2` | `UnityArchitect.Systems.Quality` | `UnityArchitect.Systems.Quality.QualityPresetIdValidator` | type | public | `public static class UnityArchitect.Systems.Quality.QualityPresetIdValidator` | `Assets/UnityArchitect/Modules/Quality/Runtime/Domain/QualityPresetIdValidator.cs` | `provider-pending` |

## Deferred work

Promote individual APIs or this module only after the canonical coverage ledger records the owning contract and current evidence. Provider/device boundaries and missing candidates remain explicit; this generated file never changes those semantic decisions.
