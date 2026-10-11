---
document_id: "UA-MODULE-LOCALIZATION"
title: "Localization"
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
  - "Assets/UnityArchitect/Modules/Localization/README.md"
---
# Localization

Immutable localization tables, deterministic fallback and formatting, config-driven composition, and an Editor workflow for locale authoring, CSV exchange, and reviewed Google Cloud translation.

## Evidence classification

- Curated ledger status: **Inventory Pending**.
- Inventory campaign: `1`.
- Public types: **13**.
- Public API entries: **46**.
- API inventory proves surface identity only. Candidate references below are navigation evidence, not behavioral verification.
- Canonical operational guide: [Assets/UnityArchitect/Modules/Localization/README.md](../../../Assets/UnityArchitect/Modules/Localization/README.md).
- Coverage ledger: [module-public-api-coverage-ledger.md](../../../.agents/knowledge/module-public-api-coverage-ledger.md).

## Runtime composition records

| Module type | Assembly | Layer | Declared module dependencies | Status |
|---|---|---|---|---|
| `UnityArchitect.Platforms.Unity.Localization.UnityLocalizationModule` | `UnityArchitect.Platforms.Unity.Localization` | Unity Adapter | — | Requires runtime composition |
| `UnityArchitect.Systems.Localization.LocalizationModule` | `UnityArchitect.Systems.Localization` | Engine Independent | — | Requires runtime composition |

## Assemblies and dependency boundary

| Assembly | Owner kind | Source mode | Types | APIs |
|---|---|---|---:|---:|
| `UnityArchitect.Platforms.Unity.Localization` | module | compiled-metadata | 3 | 12 |
| `UnityArchitect.Platforms.Unity.Localization.Editor` | module | source-fallback | 3 | 15 |
| `UnityArchitect.Systems.Localization` | module | compiled-metadata | 4 | 19 |

Internal assembly references outside this owner:

- `UnityArchitect.Core`
- `UnityArchitect.Platforms.Unity.EditorUi`

## Source and package adoption

Project-authored source boundaries observed in the inventory:

- `Assets/UnityArchitect/Modules/Localization/Editor`
- `Assets/UnityArchitect/Modules/Localization/Runtime`

Package specifications that include this owner's source:

| Package | Version | Description | Dependencies |
|---|---|---|---|
| `com.unityarchitect.localization` | `0.1.0-beta.7` | Immutable localization tables, deterministic fallback and formatting, config-driven composition, and an Editor workflow for locale authoring, CSV exchange, and reviewed Google Cloud translation. | com.unity.modules.unitywebrequest, com.unity.ugui, com.unityarchitect.core |

## Validation and lifecycle review boundary

| Candidate class | Count | Meaning |
|---|---:|---|
| `fresh-reference-candidate` | 11 | Fresh reference candidate |
| `missing` | 9 | No compiled-reference candidate |
| `passive-owning-contract-review` | 0 | Owning-contract review candidate |
| `provider-pending` | 15 | Provider/device review pending |
| `stale-reference-candidate` | 11 | Stale reference candidate |

Lifecycle-related types found by name (review candidates, not proof):

- None found by the bounded naming scan.

## Public API inventory

Each `api:<sha256>` value is a stable inventory identifier. Readiness is only a pointer to possible evidence.

| Stable API ID | Assembly | Declaring type | Kind | Visibility | Signature | Source | Readiness |
|---|---|---|---|---|---|---|---|
| `api:c2df1008fa4cb6e673406b33d7f546ad31bc16fec9fcffd0fa70142e7c04f764` | `UnityArchitect.Platforms.Unity.Localization` | `UnityArchitect.Platforms.Unity.Localization.LocalizationConfig` | constructor | public | `public ctor()` | `Assets/UnityArchitect/Modules/Localization/Runtime/Unity/LocalizationConfig.cs` | `missing` |
| `api:d68bb2bfcd7e809c7b00b4f87383195c2194953c8325578ba803e5edb29930b4` | `UnityArchitect.Platforms.Unity.Localization` | `UnityArchitect.Platforms.Unity.Localization.LocalizationConfig` | method | public | `public System.Collections.Generic.IReadOnlyList&lt;UnityArchitect.Systems.Localization.LocalizationTable&gt; CreateTables()` | `Assets/UnityArchitect/Modules/Localization/Runtime/Unity/LocalizationConfig.cs` | `fresh-reference-candidate` |
| `api:60c04ba1b055cb3e96063c942780c042e498a054121e071d230dae313000a272` | `UnityArchitect.Platforms.Unity.Localization` | `UnityArchitect.Platforms.Unity.Localization.LocalizationConfig` | method | public | `public System.Void Validate()` | `Assets/UnityArchitect/Modules/Localization/Runtime/Unity/LocalizationConfig.cs` | `stale-reference-candidate` |
| `api:4404183a013c9b78afba0a9d1545804a2329a629e8cb869f509754a9ecdd8cbc` | `UnityArchitect.Platforms.Unity.Localization` | `UnityArchitect.Platforms.Unity.Localization.LocalizationConfig` | property | public | `System.String DefaultLocale { public get; }` | `Assets/UnityArchitect/Modules/Localization/Runtime/Unity/LocalizationConfig.cs` | `fresh-reference-candidate` |
| `api:41f0bb844d82a315c810c011df214b7f45626297b8b20ddf5fafa8e5081a81cb` | `UnityArchitect.Platforms.Unity.Localization` | `UnityArchitect.Platforms.Unity.Localization.LocalizationConfig` | property | public | `System.String FallbackLocale { public get; }` | `Assets/UnityArchitect/Modules/Localization/Runtime/Unity/LocalizationConfig.cs` | `stale-reference-candidate` |
| `api:5efc1c41df6113469b13180723c7c8fcb89cd9772bb06fe80b04e23b5f0d90aa` | `UnityArchitect.Platforms.Unity.Localization` | `UnityArchitect.Platforms.Unity.Localization.LocalizationConfig` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Localization.LocalizationConfig : UnityEngine.ScriptableObject` | `Assets/UnityArchitect/Modules/Localization/Runtime/Unity/LocalizationConfig.cs` | `fresh-reference-candidate` |
| `api:14bab97e8e1396bb72dafb1d146efc5de903cea9e1444dea9eee8efed61fa157` | `UnityArchitect.Platforms.Unity.Localization` | `UnityArchitect.Platforms.Unity.Localization.LocalizationKeyAttribute` | constructor | public | `public ctor()` | `Assets/UnityArchitect/Modules/Localization/Runtime/Unity/LocalizationKeyAttribute.cs` | `stale-reference-candidate` |
| `api:9a766a09022783f7abf2ee18d4baba474792c6dee644f024359b46fd49ab97df` | `UnityArchitect.Platforms.Unity.Localization` | `UnityArchitect.Platforms.Unity.Localization.LocalizationKeyAttribute` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Localization.LocalizationKeyAttribute : UnityEngine.PropertyAttribute` | `Assets/UnityArchitect/Modules/Localization/Runtime/Unity/LocalizationKeyAttribute.cs` | `stale-reference-candidate` |
| `api:788c6d0c3884282820c62b30dea519f0058efdc460d45f65817496c1b270fa24` | `UnityArchitect.Platforms.Unity.Localization` | `UnityArchitect.Platforms.Unity.Localization.UnityLocalizationModule` | constructor | public | `public ctor(UnityArchitect.Platforms.Unity.Localization.LocalizationConfig config)` | `Assets/UnityArchitect/Modules/Localization/Runtime/Unity/UnityLocalizationModule.cs` | `missing` |
| `api:b09c54ad2060783880581ba628c6110ea8758c773da79b80eaed49f5aceac583` | `UnityArchitect.Platforms.Unity.Localization` | `UnityArchitect.Platforms.Unity.Localization.UnityLocalizationModule` | method | public | `public sealed override System.Void ConfigureServices(UnityArchitect.Core.DependencyInjection.ServiceCollection services)` | `Assets/UnityArchitect/Modules/Localization/Runtime/Unity/UnityLocalizationModule.cs` | `missing` |
| `api:cc8d20bfbcfc510d90f8131b8d98a3099a31d29f1b2280742fc190dabf56e538` | `UnityArchitect.Platforms.Unity.Localization` | `UnityArchitect.Platforms.Unity.Localization.UnityLocalizationModule` | property | public | ` sealed overrideSystem.Collections.Generic.IReadOnlyList&lt;System.Type&gt; Dependencies { public get; }` | `Assets/UnityArchitect/Modules/Localization/Runtime/Unity/UnityLocalizationModule.cs` | `missing` |
| `api:78fe4ba77c4265f816bb6c072e84b51dc84bcdc8d74781ef76dbcc469045b634` | `UnityArchitect.Platforms.Unity.Localization` | `UnityArchitect.Platforms.Unity.Localization.UnityLocalizationModule` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Localization.UnityLocalizationModule : UnityArchitect.Core.Modules.IModule` | `Assets/UnityArchitect/Modules/Localization/Runtime/Unity/UnityLocalizationModule.cs` | `missing` |
| `api:e3b5e8bae3a7f758f2a3d0606b1639b5718061f535476539d6d9ef5fedc3234c` | `UnityArchitect.Platforms.Unity.Localization.Editor` | `UnityArchitect.Platforms.Unity.Localization.Editor.LocalizationConfigEditor` | method | public | `public override void OnInspectorGUI()` | `Assets/UnityArchitect/Modules/Localization/Editor/LocalizationConfigEditor.cs` | `provider-pending` |
| `api:5e8e15b605f49b0fa5f6acb9a6ede06e659686b81a8a076d9118c7995c87375d` | `UnityArchitect.Platforms.Unity.Localization.Editor` | `UnityArchitect.Platforms.Unity.Localization.Editor.LocalizationConfigEditor` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Localization.Editor.LocalizationConfigEditor : UnityEditor.Editor` | `Assets/UnityArchitect/Modules/Localization/Editor/LocalizationConfigEditor.cs` | `provider-pending` |
| `api:08bcf29af24d5cb2282ac748ef97ffc1cc11baaf453113984c6ae533c6209d59` | `UnityArchitect.Platforms.Unity.Localization.Editor` | `UnityArchitect.Platforms.Unity.Localization.Editor.LocalizationFontCoverageProfile` | property | public | `public Font DynamicSourceFont { get; }` | `Assets/UnityArchitect/Modules/Localization/Editor/LocalizationFontCoverageProfile.cs` | `provider-pending` |
| `api:fc410d6057c2b158ade76cb03b0e9524630514b8a5d033176678a78732a46291` | `UnityArchitect.Platforms.Unity.Localization.Editor` | `UnityArchitect.Platforms.Unity.Localization.Editor.LocalizationFontCoverageProfile` | property | public | `public IReadOnlyList&lt;TMP_FontAsset&gt; FallbackFonts { get; }` | `Assets/UnityArchitect/Modules/Localization/Editor/LocalizationFontCoverageProfile.cs` | `provider-pending` |
| `api:1056b009917a8a1f670e32bc684551848a890d0c40b8973daf1d26759a9b3fc8` | `UnityArchitect.Platforms.Unity.Localization.Editor` | `UnityArchitect.Platforms.Unity.Localization.Editor.LocalizationFontCoverageProfile` | property | public | `public LocalizationConfig LocalizationConfig { get; }` | `Assets/UnityArchitect/Modules/Localization/Editor/LocalizationFontCoverageProfile.cs` | `provider-pending` |
| `api:e1f37f1046ac5b589cd55a6934c0841b2f472524056e219479d27eecad7e264e` | `UnityArchitect.Platforms.Unity.Localization.Editor` | `UnityArchitect.Platforms.Unity.Localization.Editor.LocalizationFontCoverageProfile` | property | public | `public TMP_FontAsset PrimaryFont { get; }` | `Assets/UnityArchitect/Modules/Localization/Editor/LocalizationFontCoverageProfile.cs` | `provider-pending` |
| `api:3fde6268123655802192e8b314aba3815c6a18d463f50c1a7366e6a15b9d4fe6` | `UnityArchitect.Platforms.Unity.Localization.Editor` | `UnityArchitect.Platforms.Unity.Localization.Editor.LocalizationFontCoverageProfile` | property | public | `public bool ValidateOnBuild { get; }` | `Assets/UnityArchitect/Modules/Localization/Editor/LocalizationFontCoverageProfile.cs` | `provider-pending` |
| `api:6dcd428c2cc03e6e2c187ea5fe2616c79e2152d61f281f2910caea17c0333ef7` | `UnityArchitect.Platforms.Unity.Localization.Editor` | `UnityArchitect.Platforms.Unity.Localization.Editor.LocalizationFontCoverageProfile` | property | public | `public string ExtraRuntimeCharacters { get; }` | `Assets/UnityArchitect/Modules/Localization/Editor/LocalizationFontCoverageProfile.cs` | `provider-pending` |
| `api:143db8db8c61e8cba29b366f2fc8054fa410398f0825962e9cd7100657fe05ae` | `UnityArchitect.Platforms.Unity.Localization.Editor` | `UnityArchitect.Platforms.Unity.Localization.Editor.LocalizationFontCoverageProfile` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Localization.Editor.LocalizationFontCoverageProfile : ScriptableObject` | `Assets/UnityArchitect/Modules/Localization/Editor/LocalizationFontCoverageProfile.cs` | `provider-pending` |
| `api:d30d563ccb3fecfc2f91fa14aa04650f9a8b0ac3ebcd03222380b4d27b60ce8c` | `UnityArchitect.Platforms.Unity.Localization.Editor` | `UnityArchitect.Platforms.Unity.Localization.Editor.LocalizationManagerWindow` | method | public | `public override void DiscardChanges()` | `Assets/UnityArchitect/Modules/Localization/Editor/LocalizationManagerWindow.cs` | `provider-pending` |
| `api:a0fc8e4d818624954ada75e73e3068d48b805c4a7aab244b6d7a24dd9b460c49` | `UnityArchitect.Platforms.Unity.Localization.Editor` | `UnityArchitect.Platforms.Unity.Localization.Editor.LocalizationManagerWindow` | method | public | `public override void SaveChanges()` | `Assets/UnityArchitect/Modules/Localization/Editor/LocalizationManagerWindow.cs` | `provider-pending` |
| `api:b39daaf41b0b7764c5fd8e6c4160b0d52b4164da8b896e6804ea12062539e980` | `UnityArchitect.Platforms.Unity.Localization.Editor` | `UnityArchitect.Platforms.Unity.Localization.Editor.LocalizationManagerWindow` | method | public | `public static void Open()` | `Assets/UnityArchitect/Modules/Localization/Editor/LocalizationManagerWindow.cs` | `provider-pending` |
| `api:2964e32d1c3860fe801f46d7c9671205f734b160a020eb9ac8386ce857c23e16` | `UnityArchitect.Platforms.Unity.Localization.Editor` | `UnityArchitect.Platforms.Unity.Localization.Editor.LocalizationManagerWindow` | method | public | `public static void Open(LocalizationConfig config)` | `Assets/UnityArchitect/Modules/Localization/Editor/LocalizationManagerWindow.cs` | `provider-pending` |
| `api:eeb7b4f1da80ac4a95b81c3faf53575b3a18768608a691d1cc7872b5e50e1332` | `UnityArchitect.Platforms.Unity.Localization.Editor` | `UnityArchitect.Platforms.Unity.Localization.Editor.LocalizationManagerWindow` | method | public | `public static void Open(LocalizationConfig config, string key)` | `Assets/UnityArchitect/Modules/Localization/Editor/LocalizationManagerWindow.cs` | `provider-pending` |
| `api:7cf1e151b5622dea71c67e3cfdd7c78b8449d35a100f8e92631a07e7922f60f9` | `UnityArchitect.Platforms.Unity.Localization.Editor` | `UnityArchitect.Platforms.Unity.Localization.Editor.LocalizationManagerWindow` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Localization.Editor.LocalizationManagerWindow : EditorWindow` | `Assets/UnityArchitect/Modules/Localization/Editor/LocalizationManagerWindow.cs` | `provider-pending` |
| `api:75615fcb1da6446898034410d20e1a5033f5e8a16135e80b2c3b65cc4b4af754` | `UnityArchitect.Systems.Localization` | `UnityArchitect.Systems.Localization.ILocalizationService` | event | public | ` abstractevent System.Action&lt;System.String&gt; LocaleChanged { public add; public remove; }` | `Assets/UnityArchitect/Modules/Localization/Runtime/Domain/ILocalizationService.cs` | `stale-reference-candidate` |
| `api:322c3518f573b4babd251bfe6e09005cf6636a28117c69bb55d7191c92bff080` | `UnityArchitect.Systems.Localization` | `UnityArchitect.Systems.Localization.ILocalizationService` | method | public | `public abstract System.Boolean TryGet(System.String key, out System.String value)` | `Assets/UnityArchitect/Modules/Localization/Runtime/Domain/ILocalizationService.cs` | `stale-reference-candidate` |
| `api:4c30f09f25a113a28109c9a5e0ea8b0c7b22fd25f25cb6a4bba5c55c1506000a` | `UnityArchitect.Systems.Localization` | `UnityArchitect.Systems.Localization.ILocalizationService` | method | public | `public abstract System.String Format(System.String key, System.Object[] arguments)` | `Assets/UnityArchitect/Modules/Localization/Runtime/Domain/ILocalizationService.cs` | `stale-reference-candidate` |
| `api:ae8e4aa65711af9f25cf83e02c756b04359b995c08c5c00c64ced2e81132f92f` | `UnityArchitect.Systems.Localization` | `UnityArchitect.Systems.Localization.ILocalizationService` | method | public | `public abstract System.String Get(System.String key, System.String fallback = null)` | `Assets/UnityArchitect/Modules/Localization/Runtime/Domain/ILocalizationService.cs` | `fresh-reference-candidate` |
| `api:2d96095bbaf18c322c0a6d5e66cc99179ce2dd1b3b7f5f3f93ed0613ff59b415` | `UnityArchitect.Systems.Localization` | `UnityArchitect.Systems.Localization.ILocalizationService` | method | public | `public abstract System.Void SetLocale(System.String locale)` | `Assets/UnityArchitect/Modules/Localization/Runtime/Domain/ILocalizationService.cs` | `stale-reference-candidate` |
| `api:2baf3c7dde9e3af5d04377ccd9657c4b695cb6e94b3350266e2061760f1b2357` | `UnityArchitect.Systems.Localization` | `UnityArchitect.Systems.Localization.ILocalizationService` | property | public | ` abstractSystem.Collections.Generic.IReadOnlyList&lt;System.String&gt; AvailableLocales { public get; }` | `Assets/UnityArchitect/Modules/Localization/Runtime/Domain/ILocalizationService.cs` | `stale-reference-candidate` |
| `api:df5ac9efe4e15c16f9d8ce632b880821a0b463d393e6fd6e38ac3b2215e0fb6c` | `UnityArchitect.Systems.Localization` | `UnityArchitect.Systems.Localization.ILocalizationService` | property | public | ` abstractSystem.String CurrentLocale { public get; }` | `Assets/UnityArchitect/Modules/Localization/Runtime/Domain/ILocalizationService.cs` | `stale-reference-candidate` |
| `api:d1dfc00927e845287a1650c145acf36d9bcbd4aa67455b9191ab642dd8922f8a` | `UnityArchitect.Systems.Localization` | `UnityArchitect.Systems.Localization.ILocalizationService` | property | public | ` abstractSystem.String FallbackLocale { public get; }` | `Assets/UnityArchitect/Modules/Localization/Runtime/Domain/ILocalizationService.cs` | `stale-reference-candidate` |
| `api:a34108118d27251d971beb51b7d5b524363957ad303fd1dab2073f8f27b0d24f` | `UnityArchitect.Systems.Localization` | `UnityArchitect.Systems.Localization.ILocalizationService` | type | public | `public abstract interface UnityArchitect.Systems.Localization.ILocalizationService` | `Assets/UnityArchitect/Modules/Localization/Runtime/Domain/ILocalizationService.cs` | `fresh-reference-candidate` |
| `api:40af9ba92ffcff9ec780873905ddcf3cf40e20cc31568fa7640c3e77fe71328b` | `UnityArchitect.Systems.Localization` | `UnityArchitect.Systems.Localization.LocalizationModule` | constructor | public | `public ctor(System.Collections.Generic.IReadOnlyList&lt;UnityArchitect.Systems.Localization.LocalizationTable&gt; tables, System.String defaultLocale, System.String fallbackLocale = null)` | `Assets/UnityArchitect/Modules/Localization/Runtime/Domain/LocalizationModule.cs` | `missing` |
| `api:eadc24f4fa5463f3bb657c3973be404e27ef52c70a2c9897bf4be9edb54a20a6` | `UnityArchitect.Systems.Localization` | `UnityArchitect.Systems.Localization.LocalizationModule` | method | public | `public sealed override System.Void ConfigureServices(UnityArchitect.Core.DependencyInjection.ServiceCollection services)` | `Assets/UnityArchitect/Modules/Localization/Runtime/Domain/LocalizationModule.cs` | `missing` |
| `api:7672409e2677a405969c27baa67310646a648e812e7d6900de48f093fe891d14` | `UnityArchitect.Systems.Localization` | `UnityArchitect.Systems.Localization.LocalizationModule` | property | public | ` sealed overrideSystem.Collections.Generic.IReadOnlyList&lt;System.Type&gt; Dependencies { public get; }` | `Assets/UnityArchitect/Modules/Localization/Runtime/Domain/LocalizationModule.cs` | `missing` |
| `api:72a31c090cc5880a6cd04779b5796c5546c8d69fd387179b8acb47be43461109` | `UnityArchitect.Systems.Localization` | `UnityArchitect.Systems.Localization.LocalizationModule` | type | public | `public sealed class UnityArchitect.Systems.Localization.LocalizationModule : UnityArchitect.Core.Modules.IModule` | `Assets/UnityArchitect/Modules/Localization/Runtime/Domain/LocalizationModule.cs` | `missing` |
| `api:6a9df042c4fd5fb4df99a74e4b4be35c69780fdda3de68cefe184955e8b75d0d` | `UnityArchitect.Systems.Localization` | `UnityArchitect.Systems.Localization.LocalizationServiceCollectionExtensions` | method | public | `public static UnityArchitect.Core.DependencyInjection.ServiceCollection AddLocalization(UnityArchitect.Core.DependencyInjection.ServiceCollection services, System.Collections.Generic.IReadOnlyList&lt;UnityArchitect.Systems.Localization.LocalizationTable&gt; tables, System.String defaultLocale, System.String fallbackLocale = null)` | `Assets/UnityArchitect/Modules/Localization/Runtime/Domain/LocalizationServiceCollectionExtensions.cs` | `fresh-reference-candidate` |
| `api:e36d1713393cfcc3063d330b4eafe1156e391fb5042f8ff083e37ec7110f0762` | `UnityArchitect.Systems.Localization` | `UnityArchitect.Systems.Localization.LocalizationServiceCollectionExtensions` | type | public | `public static class UnityArchitect.Systems.Localization.LocalizationServiceCollectionExtensions` | `Assets/UnityArchitect/Modules/Localization/Runtime/Domain/LocalizationServiceCollectionExtensions.cs` | `fresh-reference-candidate` |
| `api:6444ebf29810ab0bb8587af19627f58ba2d6024987e7aac6dbd69e418ff1e7a4` | `UnityArchitect.Systems.Localization` | `UnityArchitect.Systems.Localization.LocalizationTable` | constructor | public | `public ctor(System.String locale, System.Collections.Generic.IReadOnlyDictionary&lt;System.String, System.String&gt; entries)` | `Assets/UnityArchitect/Modules/Localization/Runtime/Domain/LocalizationTable.cs` | `fresh-reference-candidate` |
| `api:0443dee2f935b79a9a2da9be5869fc4f68004a9e1af1d95cf71d2cfeeda4c0ca` | `UnityArchitect.Systems.Localization` | `UnityArchitect.Systems.Localization.LocalizationTable` | property | public | `System.Collections.Generic.IReadOnlyDictionary&lt;System.String, System.String&gt; Entries { public get; }` | `Assets/UnityArchitect/Modules/Localization/Runtime/Domain/LocalizationTable.cs` | `fresh-reference-candidate` |
| `api:1b245805fbdf8a2c20f0e064fa1d27060e79407b866749aacb7d91f1332b431d` | `UnityArchitect.Systems.Localization` | `UnityArchitect.Systems.Localization.LocalizationTable` | property | public | `System.String Locale { public get; }` | `Assets/UnityArchitect/Modules/Localization/Runtime/Domain/LocalizationTable.cs` | `fresh-reference-candidate` |
| `api:65fe183ac1f49224ae77f5bbbcaf304ad9377b3ee271fdd4e47c83ae42a2142a` | `UnityArchitect.Systems.Localization` | `UnityArchitect.Systems.Localization.LocalizationTable` | type | public | `public sealed class UnityArchitect.Systems.Localization.LocalizationTable` | `Assets/UnityArchitect/Modules/Localization/Runtime/Domain/LocalizationTable.cs` | `fresh-reference-candidate` |

## Deferred work

Promote individual APIs or this module only after the canonical coverage ledger records the owning contract and current evidence. Provider/device boundaries and missing candidates remain explicit; this generated file never changes those semantic decisions.
