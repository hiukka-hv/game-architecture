---
document_id: "UA-MODULE-SAVE"
title: "Save"
document_type: "module"
status: "generated-current"
verification_level: "mixed-curated-and-inventory"
implementation_state: "Evidence Mapping"
last_verified_at: "2026-10-11T17:43:14.1110060Z"
project_fingerprint: "030550025a001cdbec2779b89d0eabdd0bc4cc4f9b558f66d7b7a6716f2808c6"
source_scope:
  - ".agents/knowledge/foundation-public-api-inventory.json"
  - ".agents/knowledge/foundation-public-api-evidence-candidates.json"
  - ".agents/knowledge/module-public-api-coverage-ledger.md"
  - "Library/UnityArchitect/Architecture/manifest.json"
  - "Assets/UnityArchitect/Modules/Save/README.md"
---
# Save

Versioned save contracts, migration and corruption detection, atomic Unity file storage, JSON serialization, shared SaveKey authoring, and focused Editor save management for Unity Architect projects.

## Evidence classification

- Curated ledger status: **Evidence Mapping**.
- Inventory campaign: `1`.
- Public types: **19**.
- Public API entries: **67**.
- API inventory proves surface identity only. Candidate references below are navigation evidence, not behavioral verification.
- Canonical operational guide: [Assets/UnityArchitect/Modules/Save/README.md](../../../Assets/UnityArchitect/Modules/Save/README.md).
- Coverage ledger: [module-public-api-coverage-ledger.md](../../../.agents/knowledge/module-public-api-coverage-ledger.md).

## Runtime composition records

| Module type | Assembly | Layer | Declared module dependencies | Status |
|---|---|---|---|---|
| `UnityArchitect.Platforms.Unity.Save.UnitySaveModule` | `UnityArchitect.Platforms.Unity.Save` | Unity Adapter | — | Requires runtime composition |
| `UnityArchitect.Systems.Save.SaveModule` | `UnityArchitect.Systems.Save` | Engine Independent | — | Captured |

## Assemblies and dependency boundary

| Assembly | Owner kind | Source mode | Types | APIs |
|---|---|---|---:|---:|
| `UnityArchitect.Platforms.Unity.Save` | module | source-fallback | 3 | 15 |
| `UnityArchitect.Platforms.Unity.Save.Editor` | module | compiled-metadata | 3 | 10 |
| `UnityArchitect.Systems.Save` | module | source-fallback | 13 | 42 |

Internal assembly references outside this owner:

- `UnityArchitect.Core`
- `UnityArchitect.Platforms.Unity.EditorUi`

## Source and package adoption

Project-authored source boundaries observed in the inventory:

- `Assets/UnityArchitect/Modules/Save/Editor`
- `Assets/UnityArchitect/Modules/Save/Runtime`

Package specifications that include this owner's source:

| Package | Version | Description | Dependencies |
|---|---|---|---|
| `com.unityarchitect.save` | `0.1.0-beta.1` | Versioned save contracts, migration and corruption detection, atomic Unity file storage, JSON serialization, shared SaveKey authoring, and focused Editor save management for Unity Architect projects. | com.unityarchitect.core |

## Validation and lifecycle review boundary

| Candidate class | Count | Meaning |
|---|---:|---|
| `fresh-reference-candidate` | 5 | Fresh reference candidate |
| `missing` | 5 | No compiled-reference candidate |
| `passive-owning-contract-review` | 0 | Owning-contract review candidate |
| `provider-pending` | 57 | Provider/device review pending |
| `stale-reference-candidate` | 0 | Stale reference candidate |

Lifecycle-related types found by name (review candidates, not proof):

- `UnityArchitect.Systems.Save.SaveLoadResult`1`
- `UnityArchitect.Systems.Save.SaveLoadStatus`
- `UnityArchitect.Systems.Save.VersionedSaveLoadResult`1`
- `UnityArchitect.Systems.Save.VersionedSaveLoadStatus`

## Public API inventory

Each `api:<sha256>` value is a stable inventory identifier. Readiness is only a pointer to possible evidence.

| Stable API ID | Assembly | Declaring type | Kind | Visibility | Signature | Source | Readiness |
|---|---|---|---|---|---|---|---|
| `api:362ea78b6a691ec8423774e3faa02f7ab4cac750206efc1576c11e931e663482` | `UnityArchitect.Platforms.Unity.Save` | `UnityArchitect.Platforms.Unity.Save.SaveConfig` | field | public | `public const string BackupExtension = ".backup"` | `Assets/UnityArchitect/Modules/Save/Runtime/Unity/SaveConfig.cs` | `provider-pending` |
| `api:821bc9415ad29be05f0d5851dfbbe31b4298988042078d7e52658f51eea1de08` | `UnityArchitect.Platforms.Unity.Save` | `UnityArchitect.Platforms.Unity.Save.SaveConfig` | field | public | `public const string EditorBackupExtension = ".editor.backup"` | `Assets/UnityArchitect/Modules/Save/Runtime/Unity/SaveConfig.cs` | `provider-pending` |
| `api:fa851a01bc46319a2d8556d4e5dcc5b660686d6f277c67274792789aba383cb8` | `UnityArchitect.Platforms.Unity.Save` | `UnityArchitect.Platforms.Unity.Save.SaveConfig` | field | public | `public const string EditorTemporaryExtension = ".editor.tmp"` | `Assets/UnityArchitect/Modules/Save/Runtime/Unity/SaveConfig.cs` | `provider-pending` |
| `api:52620afbf67bdcf45a6d9cd98eda8feaaf0c276263c66897fa643c6cafaeaad6` | `UnityArchitect.Platforms.Unity.Save` | `UnityArchitect.Platforms.Unity.Save.SaveConfig` | field | public | `public const string FileExtension = ".save"` | `Assets/UnityArchitect/Modules/Save/Runtime/Unity/SaveConfig.cs` | `provider-pending` |
| `api:df1ff87e3f0c6f9a73bb19ad8e0b8cad6c875b381a54724543746a29ced77dab` | `UnityArchitect.Platforms.Unity.Save` | `UnityArchitect.Platforms.Unity.Save.SaveConfig` | field | public | `public const string LegacyBackupExtension = ".bak"` | `Assets/UnityArchitect/Modules/Save/Runtime/Unity/SaveConfig.cs` | `provider-pending` |
| `api:35490689dd649a24980bf66f7e912c87ab6c7a13571c33dbf83466028e0c67b8` | `UnityArchitect.Platforms.Unity.Save` | `UnityArchitect.Platforms.Unity.Save.SaveConfig` | field | public | `public const string TemporaryExtension = ".tmp"` | `Assets/UnityArchitect/Modules/Save/Runtime/Unity/SaveConfig.cs` | `provider-pending` |
| `api:6d5755468c49d0088d483855bd936ecc900d74c68c10b9a9b23f37aa80d61d70` | `UnityArchitect.Platforms.Unity.Save` | `UnityArchitect.Platforms.Unity.Save.SaveConfig` | method | public | `public string ResolveDirectoryPath()` | `Assets/UnityArchitect/Modules/Save/Runtime/Unity/SaveConfig.cs` | `provider-pending` |
| `api:f5e8662d21330c22dcb0dfb202533bd3ba098548c0d0492840a49af8e232e7b4` | `UnityArchitect.Platforms.Unity.Save` | `UnityArchitect.Platforms.Unity.Save.SaveConfig` | method | public | `public void Validate()` | `Assets/UnityArchitect/Modules/Save/Runtime/Unity/SaveConfig.cs` | `provider-pending` |
| `api:3c224f1de55eb463e6ffe907ca80039ccca7199b60e70a61c7b32046037a27f6` | `UnityArchitect.Platforms.Unity.Save` | `UnityArchitect.Platforms.Unity.Save.SaveConfig` | property | public | `public string DirectoryName { get; }` | `Assets/UnityArchitect/Modules/Save/Runtime/Unity/SaveConfig.cs` | `provider-pending` |
| `api:447ffe0d17a70f4ec2867e6ebb42533b7fab98861ff8ddf5fd0ab75a3259e408` | `UnityArchitect.Platforms.Unity.Save` | `UnityArchitect.Platforms.Unity.Save.SaveConfig` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Save.SaveConfig : ScriptableObject` | `Assets/UnityArchitect/Modules/Save/Runtime/Unity/SaveConfig.cs` | `provider-pending` |
| `api:c0554cc5f0a78f21d9b4d2caf3d7fca1976e63e1efcf3b764f59ba6ace139c82` | `UnityArchitect.Platforms.Unity.Save` | `UnityArchitect.Platforms.Unity.Save.SaveKeyAttribute` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Save.SaveKeyAttribute : PropertyAttribute` | `Assets/UnityArchitect/Modules/Save/Runtime/Unity/SaveKeyAttribute.cs` | `provider-pending` |
| `api:dead64e4dbb9a423877a0fce4cc36d4bb044955220a4619585fa0596ae26f63f` | `UnityArchitect.Platforms.Unity.Save` | `UnityArchitect.Platforms.Unity.Save.UnitySaveModule` | constructor | public | `public ctor(SaveConfig config)` | `Assets/UnityArchitect/Modules/Save/Runtime/Unity/UnitySaveModule.cs` | `provider-pending` |
| `api:0e6e6b71c0ccb2802a92db7046ac75d2c89ce882af0400903175bdb94ef7dff8` | `UnityArchitect.Platforms.Unity.Save` | `UnityArchitect.Platforms.Unity.Save.UnitySaveModule` | method | public | `public void ConfigureServices(ServiceCollection services)` | `Assets/UnityArchitect/Modules/Save/Runtime/Unity/UnitySaveModule.cs` | `provider-pending` |
| `api:abd057584800718ef33397858fdf598557b76f3810abe367546c5e97728e7b42` | `UnityArchitect.Platforms.Unity.Save` | `UnityArchitect.Platforms.Unity.Save.UnitySaveModule` | property | public | `public IReadOnlyList&lt;Type&gt; Dependencies { get; }` | `Assets/UnityArchitect/Modules/Save/Runtime/Unity/UnitySaveModule.cs` | `provider-pending` |
| `api:38e053c4af731c884fc0b18073ec52ea94860dbd9d157900799ce2453cd0bbba` | `UnityArchitect.Platforms.Unity.Save` | `UnityArchitect.Platforms.Unity.Save.UnitySaveModule` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Save.UnitySaveModule : IModule` | `Assets/UnityArchitect/Modules/Save/Runtime/Unity/UnitySaveModule.cs` | `provider-pending` |
| `api:3d9b4c21164c866fb232273bb94dd0ff5d594530e5b2f5e723990699b1325a8c` | `UnityArchitect.Platforms.Unity.Save.Editor` | `UnityArchitect.Platforms.Unity.Save.Editor.SaveKeyGenerator` | method | public | `public static System.String Generate(System.String assetName)` | `Assets/UnityArchitect/Modules/Save/Editor/SaveKeyGenerator.cs` | `fresh-reference-candidate` |
| `api:7d3e7cdbab12bcdc38d8dce3dbe5542dff67f74781cb64d549fbd766237c1970` | `UnityArchitect.Platforms.Unity.Save.Editor` | `UnityArchitect.Platforms.Unity.Save.Editor.SaveKeyGenerator` | type | public | `public static class UnityArchitect.Platforms.Unity.Save.Editor.SaveKeyGenerator` | `Assets/UnityArchitect/Modules/Save/Editor/SaveKeyGenerator.cs` | `fresh-reference-candidate` |
| `api:8994a252b5529049aca6ef6e78e2d4dd4a3c39c53520b74370a74a0f45b29b75` | `UnityArchitect.Platforms.Unity.Save.Editor` | `UnityArchitect.Platforms.Unity.Save.Editor.SaveKeyPropertyDrawer` | constructor | public | `public ctor()` | `Assets/UnityArchitect/Modules/Save/Editor/SaveKeyPropertyDrawer.cs` | `missing` |
| `api:b3a66c41ce9d5d277f0644baa79e26de4ae9d77e780aeb901e519da36600ccaa` | `UnityArchitect.Platforms.Unity.Save.Editor` | `UnityArchitect.Platforms.Unity.Save.Editor.SaveKeyPropertyDrawer` | method | public | `public override System.Single GetPropertyHeight(UnityEditor.SerializedProperty property, UnityEngine.GUIContent label)` | `Assets/UnityArchitect/Modules/Save/Editor/SaveKeyPropertyDrawer.cs` | `missing` |
| `api:9981e84c6c4510d3ddec2bd7b1db9cf672e4717ea73ed7f70669211ce26a0153` | `UnityArchitect.Platforms.Unity.Save.Editor` | `UnityArchitect.Platforms.Unity.Save.Editor.SaveKeyPropertyDrawer` | method | public | `public override System.Void OnGUI(UnityEngine.Rect position, UnityEditor.SerializedProperty property, UnityEngine.GUIContent label)` | `Assets/UnityArchitect/Modules/Save/Editor/SaveKeyPropertyDrawer.cs` | `missing` |
| `api:20948c2fa2371df3dc3cbb82f8b886181aff1d3b2f3211a99d3c50be9f82c7b6` | `UnityArchitect.Platforms.Unity.Save.Editor` | `UnityArchitect.Platforms.Unity.Save.Editor.SaveKeyPropertyDrawer` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Save.Editor.SaveKeyPropertyDrawer : UnityEditor.PropertyDrawer` | `Assets/UnityArchitect/Modules/Save/Editor/SaveKeyPropertyDrawer.cs` | `fresh-reference-candidate` |
| `api:978f79b93ac382304bf4d641a1448dc123af689b4ecdf9d80ae9697b8d42e3bc` | `UnityArchitect.Platforms.Unity.Save.Editor` | `UnityArchitect.Platforms.Unity.Save.Editor.SaveManagerWindow` | constructor | public | `public ctor()` | `Assets/UnityArchitect/Modules/Save/Editor/SaveManagerWindow.cs` | `missing` |
| `api:f8b9d2122c63f5ce20b5b651515e7543ade2fa475b85b2d421a56655b043e269` | `UnityArchitect.Platforms.Unity.Save.Editor` | `UnityArchitect.Platforms.Unity.Save.Editor.SaveManagerWindow` | method | public | `public static System.Void Open()` | `Assets/UnityArchitect/Modules/Save/Editor/SaveManagerWindow.cs` | `fresh-reference-candidate` |
| `api:5f7d46c4e965543c6398aaa2380736cdaa7774316d7481df9819fdcd75ce1d7a` | `UnityArchitect.Platforms.Unity.Save.Editor` | `UnityArchitect.Platforms.Unity.Save.Editor.SaveManagerWindow` | method | public | `public static System.Void Open(UnityArchitect.Platforms.Unity.Save.SaveConfig config)` | `Assets/UnityArchitect/Modules/Save/Editor/SaveManagerWindow.cs` | `missing` |
| `api:ec1edd6f899b2d73e0e8496893f67191fdf7e1e39c742c2412683cee7c2ae8b1` | `UnityArchitect.Platforms.Unity.Save.Editor` | `UnityArchitect.Platforms.Unity.Save.Editor.SaveManagerWindow` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Save.Editor.SaveManagerWindow : UnityEditor.EditorWindow` | `Assets/UnityArchitect/Modules/Save/Editor/SaveManagerWindow.cs` | `fresh-reference-candidate` |
| `api:b9d28a242d99ad7026e40807cd30a75b8d6b596e355c85f049d88bd1c80ff8a3` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.ISaveInspection` | type | public | `public interface UnityArchitect.Systems.Save.ISaveInspection` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/ISaveInspection.cs` | `provider-pending` |
| `api:6c4b355fb7dc0751000a7c36798b424ae4a61139f4a56f5f152064b46fe9c2d4` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.ISaveMigrationRegistry` | type | public | `public interface UnityArchitect.Systems.Save.ISaveMigrationRegistry` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/IVersionedSaveService.cs` | `provider-pending` |
| `api:c93169eb0982a8abe808ade58b00ae60448543374a1980bf885a3efc6b4a7af0` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.ISaveSerializer` | type | public | `public interface UnityArchitect.Systems.Save.ISaveSerializer` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/ISaveSerializer.cs` | `provider-pending` |
| `api:3234be80fecdfedd05bcd6808257a952497a38eb754669b7a9d626c6d1045522` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.ISaveService` | type | public | `public interface UnityArchitect.Systems.Save.ISaveService` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/ISaveService.cs` | `provider-pending` |
| `api:cfbc557139da7ee34160fc288b7095ab19d3a6bf831141209860f8d55bd3af66` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.ISaveStorage` | type | public | `public interface UnityArchitect.Systems.Save.ISaveStorage` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/ISaveStorage.cs` | `provider-pending` |
| `api:b249190bd4d5a39fd99ce16e3ebd1d0defe2b90df48ecb83db6452f6aa1d5484` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.IVersionedSaveService` | type | public | `public interface UnityArchitect.Systems.Save.IVersionedSaveService` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/IVersionedSaveService.cs` | `provider-pending` |
| `api:55a5058054f9f44af2a49beaff63223da5ae0509e0775b246995aa39d3ed1c8d` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.SaveEnvelopeFormat` | field | public | `public const int Current = 2` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/IVersionedSaveService.cs` | `provider-pending` |
| `api:d41f3d1685a9a89535b461039b49bcae8ee3967b78e45cefbe48a8b1f1fe9d3a` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.SaveEnvelopeFormat` | field | public | `public const int Legacy = 1` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/IVersionedSaveService.cs` | `provider-pending` |
| `api:4bd8b273a02d00c25e168fbcde26ad9af5af8ff267d4eb754c778c0ed5d47251` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.SaveEnvelopeFormat` | method | public | `public static bool IsSupported(int formatVersion)` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/IVersionedSaveService.cs` | `provider-pending` |
| `api:fabfc3be737df88bf814d89ce87a4507cf476d71c28a3b0e805b41cc9b546432` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.SaveEnvelopeFormat` | type | public | `public static class UnityArchitect.Systems.Save.SaveEnvelopeFormat` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/IVersionedSaveService.cs` | `provider-pending` |
| `api:e61d0d4556c792ab735817b5a708a5486ae1cbff929651717d9847c9edb47d6a` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.SaveKeyValidator` | method | public | `public static void Validate(string key)` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/SaveKeyValidator.cs` | `provider-pending` |
| `api:08fcd5b17f5ac366beb5ab5e059c8f0cebfbdba4a0c2f20b5e99c6e7bd046d84` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.SaveKeyValidator` | type | public | `public static class UnityArchitect.Systems.Save.SaveKeyValidator` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/SaveKeyValidator.cs` | `provider-pending` |
| `api:90de3d98ad3cddcdd7cf0a20eed14d2ece5f77903bc710532543aa25a9cd9abb` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.SaveLoadResult`1` | constructor | public | `public ctor(bool success, TValue value)` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/SaveLoadResult.cs` | `provider-pending` |
| `api:c77368eecdff0fb6b3cd09a822cf51fba67d9dd56891daef712357f9eeeba187` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.SaveLoadResult`1` | method | public | `public static SaveLoadResult&lt;TValue&gt; Corrupted(string error = null)` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/SaveLoadResult.cs` | `provider-pending` |
| `api:7bd21617e45426cb16946ad9aa260dac9d2f1c2abf2ae12c367ced8a1a443155` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.SaveLoadResult`1` | method | public | `public static SaveLoadResult&lt;TValue&gt; NotFound()` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/SaveLoadResult.cs` | `provider-pending` |
| `api:44e9afd0fd010ef353ad7fd33d7a3f88588468fd8a1974bbab5b6ea87e265665` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.SaveLoadResult`1` | method | public | `public static SaveLoadResult&lt;TValue&gt; Succeeded(TValue value)` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/SaveLoadResult.cs` | `provider-pending` |
| `api:f6db07b4ce3f864a1a1e3ecab4841f7b64a4bff7ba6ed389a0e5c1cb8b2edff3` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.SaveLoadResult`1` | property | public | `public SaveLoadStatus Status { get; }` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/SaveLoadResult.cs` | `provider-pending` |
| `api:cac0d4b3b696a59e0796c9613443324da96238471d1c91373805912645729141` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.SaveLoadResult`1` | property | public | `public TValue Value { get; }` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/SaveLoadResult.cs` | `provider-pending` |
| `api:32bb47cc9a75a2c725f5023e3b5ad2a174aa67e1246cf0837aa94153eedae22e` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.SaveLoadResult`1` | property | public | `public bool Success { get; }` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/SaveLoadResult.cs` | `provider-pending` |
| `api:7cd3424de0282d04050deea8be758383268dbcecb8e3dab8cff7bb932ec5204f` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.SaveLoadResult`1` | property | public | `public string Error { get; }` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/SaveLoadResult.cs` | `provider-pending` |
| `api:cc51af8fe9e6b316955044f7cbe25ad39089a1a21610b269fa9f79047202be35` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.SaveLoadResult`1` | type | public | `public sealed class UnityArchitect.Systems.Save.SaveLoadResult`1` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/SaveLoadResult.cs` | `provider-pending` |
| `api:1861a163de693b606f2b16708362c50e3181f90df360cd66898c855138caa331` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.SaveLoadStatus` | enum-value | public | `public Corrupted = 2` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/SaveLoadResult.cs` | `provider-pending` |
| `api:c2ef3243d98271d66a83df8f818fbb6ca6c1ed22b3d6441d2705f14e76303ab3` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.SaveLoadStatus` | enum-value | public | `public NotFound = 1` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/SaveLoadResult.cs` | `provider-pending` |
| `api:7a05b582a433a98472f23fcf012b2e8c4b90305228497205aa168221561e0ecb` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.SaveLoadStatus` | enum-value | public | `public Succeeded = 0` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/SaveLoadResult.cs` | `provider-pending` |
| `api:595c2bc0cf47cdc28fe70096e711379983afd6a671f3a7ded622b6124d5f8e3c` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.SaveLoadStatus` | type | public | `public enum UnityArchitect.Systems.Save.SaveLoadStatus` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/SaveLoadResult.cs` | `provider-pending` |
| `api:dcda6a8c10989c57e38d1cf02d4ab2e5f2fb6b3a75a076eb8772cd275ef2a966` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.SaveModule` | method | public | `public void ConfigureServices(ServiceCollection services)` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/SaveModule.cs` | `provider-pending` |
| `api:6a397599c9c63fcbbc7dcbe8cd6c0dc9474e8f6cdcb8a7f81e012728b608db3e` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.SaveModule` | property | public | `public IReadOnlyList&lt;Type&gt; Dependencies { get; }` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/SaveModule.cs` | `provider-pending` |
| `api:2ab43c3b2617029f0389aa975faf274262b5bd87b9f8f877e71f9242e52cdf9b` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.SaveModule` | type | public | `public sealed class UnityArchitect.Systems.Save.SaveModule : IModule` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/SaveModule.cs` | `provider-pending` |
| `api:4f2a5dc35fb481cd5851b1290b04ca473d104e8e9d34010776561d2dc43ac3f8` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.VersionedSaveLoadResult`1` | property | public | `public TValue Value { get; }` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/IVersionedSaveService.cs` | `provider-pending` |
| `api:e9a15f64498ac5b07baace173841694b2192cec73da8d2894a8a3b35e19bfb9c` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.VersionedSaveLoadResult`1` | property | public | `public VersionedSaveLoadStatus Status { get; }` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/IVersionedSaveService.cs` | `provider-pending` |
| `api:981cb0889ca0d3c7dd1b01596873054d25c0346ae6e558986df9886673a443db` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.VersionedSaveLoadResult`1` | property | public | `public bool Success { get; }` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/IVersionedSaveService.cs` | `provider-pending` |
| `api:1d292f9d6563be9e48403d4250971a16eb499f675c37a6e9a75b4d9fcb06a20c` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.VersionedSaveLoadResult`1` | property | public | `public bool WasMigrated { get; }` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/IVersionedSaveService.cs` | `provider-pending` |
| `api:5bcda5c15e9246b2d26e396f0c2be4cf4f4e1b08853b808ab5479c47b5218e55` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.VersionedSaveLoadResult`1` | property | public | `public int StoredSchemaVersion { get; }` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/IVersionedSaveService.cs` | `provider-pending` |
| `api:71698827471c2dc90c7a77167fd63a94ee18b85f3da65a3ee768453cdfd3e35c` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.VersionedSaveLoadResult`1` | property | public | `public int TargetSchemaVersion { get; }` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/IVersionedSaveService.cs` | `provider-pending` |
| `api:daf3d56dab08c97ddea3739fc8703f28a4fdb74db78fa87936b30177b9f3e3c6` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.VersionedSaveLoadResult`1` | property | public | `public string Error { get; }` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/IVersionedSaveService.cs` | `provider-pending` |
| `api:41833a8a927807c46033a6296582a1a8188370cfc9ee934d93786bfd0ad67657` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.VersionedSaveLoadResult`1` | type | public | `public sealed class UnityArchitect.Systems.Save.VersionedSaveLoadResult`1` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/IVersionedSaveService.cs` | `provider-pending` |
| `api:a84fdf33363526ec9b8d65e1c3326f5b4c2f970eff2ca9d4c9de4da2fd0f8468` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.VersionedSaveLoadStatus` | enum-value | public | `public Corrupted = 2` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/IVersionedSaveService.cs` | `provider-pending` |
| `api:2f6c29898d3f588bfa1877249a37974014099b1c16f430c0ccc4c7789b18b215` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.VersionedSaveLoadStatus` | enum-value | public | `public MigrationMissing = 4` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/IVersionedSaveService.cs` | `provider-pending` |
| `api:080603e11eac28b0e8cb48894dcd0ad9b31f09be6006c546c32ec72a96c10b00` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.VersionedSaveLoadStatus` | enum-value | public | `public NewerSchema = 3` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/IVersionedSaveService.cs` | `provider-pending` |
| `api:9769dc437cb37760b48cfdf5f4af6ac05326009ae97afca224b337b582cb1455` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.VersionedSaveLoadStatus` | enum-value | public | `public NotFound = 1` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/IVersionedSaveService.cs` | `provider-pending` |
| `api:b61274f34fcd27fdff2f15aad742d858003f1288918a917beeba0dee849c9bdb` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.VersionedSaveLoadStatus` | enum-value | public | `public Succeeded = 0` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/IVersionedSaveService.cs` | `provider-pending` |
| `api:1f52ead0173173e88745ce06590b6add35710855f8fcd3084b1660fc5ee60f08` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.VersionedSaveLoadStatus` | type | public | `public enum UnityArchitect.Systems.Save.VersionedSaveLoadStatus` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/IVersionedSaveService.cs` | `provider-pending` |

## Deferred work

Promote individual APIs or this module only after the canonical coverage ledger records the owning contract and current evidence. Provider/device boundaries and missing candidates remain explicit; this generated file never changes those semantic decisions.
