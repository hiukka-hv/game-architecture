---
document_id: "UA-MODULE-SAVE"
title: "Save"
document_type: "module"
status: "generated-current"
verification_level: "mixed-curated-and-inventory"
implementation_state: "Evidence Mapping"
last_verified_at: "2026-11-30T15:15:38.1305310Z"
project_fingerprint: "a120ebdb10a23896f92b7d237fb67b19f8376f5b92f63f74a0709421502349f2"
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
- Public API entries: **88**.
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
| `UnityArchitect.Platforms.Unity.Save` | module | compiled-metadata | 3 | 17 |
| `UnityArchitect.Platforms.Unity.Save.Editor` | module | compiled-metadata | 3 | 10 |
| `UnityArchitect.Systems.Save` | module | compiled-metadata | 13 | 61 |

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
| `com.unityarchitect.save` | `0.1.0-beta.2` | Versioned save contracts, migration and corruption detection, atomic Unity file storage, JSON serialization, shared SaveKey authoring, and focused Editor save management for Unity Architect projects. | com.unityarchitect.core, com.unityarchitect.editor-ui |

## Validation and lifecycle review boundary

| Candidate class | Count | Meaning |
|---|---:|---|
| `fresh-reference-candidate` | 59 | Fresh reference candidate |
| `missing` | 12 | No compiled-reference candidate |
| `passive-owning-contract-review` | 17 | Owning-contract review candidate |
| `provider-pending` | 0 | Provider/device review pending |
| `stale-reference-candidate` | 0 | Stale reference candidate |

Lifecycle-related types found by name (review candidates, not proof):

- `UnityArchitect.Systems.Save.ISaveInspection`
- `UnityArchitect.Systems.Save.ISaveService`
- `UnityArchitect.Systems.Save.ISaveStorage`
- `UnityArchitect.Systems.Save.IVersionedSaveService`
- `UnityArchitect.Systems.Save.SaveLoadResult`1`
- `UnityArchitect.Systems.Save.SaveLoadStatus`
- `UnityArchitect.Systems.Save.VersionedSaveLoadResult`1`
- `UnityArchitect.Systems.Save.VersionedSaveLoadStatus`

## Public API inventory

Each `api:<sha256>` value is a stable inventory identifier. Readiness is only a pointer to possible evidence.

| Stable API ID | Assembly | Declaring type | Kind | Visibility | Signature | Source | Readiness |
|---|---|---|---|---|---|---|---|
| `api:ca183b6b02a2514f557fb35f0889c0685d57e81da4602a75742fd2d311e04127` | `UnityArchitect.Platforms.Unity.Save` | `UnityArchitect.Platforms.Unity.Save.SaveConfig` | constructor | public | `public ctor()` | `Assets/UnityArchitect/Modules/Save/Runtime/Unity/SaveConfig.cs` | `missing` |
| `api:66b5fc30cd45143e80292fa4b18d382df912c8ea38e26851a2d20603b0cbc0f6` | `UnityArchitect.Platforms.Unity.Save` | `UnityArchitect.Platforms.Unity.Save.SaveConfig` | field | public | `public static const System.String BackupExtension = ".backup"` | `Assets/UnityArchitect/Modules/Save/Runtime/Unity/SaveConfig.cs` | `passive-owning-contract-review` |
| `api:953ba0198dd76ef2636e815087852415214f7501bedd7b99d3e1dceeb5663a28` | `UnityArchitect.Platforms.Unity.Save` | `UnityArchitect.Platforms.Unity.Save.SaveConfig` | field | public | `public static const System.String EditorBackupExtension = ".editor.backup"` | `Assets/UnityArchitect/Modules/Save/Runtime/Unity/SaveConfig.cs` | `passive-owning-contract-review` |
| `api:5efa751aad6de51c317c38810f7c6ece4d327ff280b504af01bf319710411fec` | `UnityArchitect.Platforms.Unity.Save` | `UnityArchitect.Platforms.Unity.Save.SaveConfig` | field | public | `public static const System.String EditorTemporaryExtension = ".editor.tmp"` | `Assets/UnityArchitect/Modules/Save/Runtime/Unity/SaveConfig.cs` | `passive-owning-contract-review` |
| `api:b131bed6273e25950fea9735c7b8ebba12b05a5d3bd0f9e3fb1f01d195f4884b` | `UnityArchitect.Platforms.Unity.Save` | `UnityArchitect.Platforms.Unity.Save.SaveConfig` | field | public | `public static const System.String FileExtension = ".save"` | `Assets/UnityArchitect/Modules/Save/Runtime/Unity/SaveConfig.cs` | `passive-owning-contract-review` |
| `api:dd8015ba0414ed2faaaebcedf3e3ba011134594e2cdf77b1174aa6de63a35c50` | `UnityArchitect.Platforms.Unity.Save` | `UnityArchitect.Platforms.Unity.Save.SaveConfig` | field | public | `public static const System.String LegacyBackupExtension = ".bak"` | `Assets/UnityArchitect/Modules/Save/Runtime/Unity/SaveConfig.cs` | `passive-owning-contract-review` |
| `api:29f8756844c80922f8104c27124b85bd1efa5dfa952812d764b5aa4fda72326c` | `UnityArchitect.Platforms.Unity.Save` | `UnityArchitect.Platforms.Unity.Save.SaveConfig` | field | public | `public static const System.String TemporaryExtension = ".tmp"` | `Assets/UnityArchitect/Modules/Save/Runtime/Unity/SaveConfig.cs` | `passive-owning-contract-review` |
| `api:9b3adf4d5f1d2ca0a41942720c7fa72fdfc326d5e7556d2ab493604f9925cd37` | `UnityArchitect.Platforms.Unity.Save` | `UnityArchitect.Platforms.Unity.Save.SaveConfig` | method | public | `public System.String ResolveDirectoryPath()` | `Assets/UnityArchitect/Modules/Save/Runtime/Unity/SaveConfig.cs` | `fresh-reference-candidate` |
| `api:679635a7b9be24478914b6a3042302b89e0f01d3677d3276c61c0a8abe61af70` | `UnityArchitect.Platforms.Unity.Save` | `UnityArchitect.Platforms.Unity.Save.SaveConfig` | method | public | `public System.Void Validate()` | `Assets/UnityArchitect/Modules/Save/Runtime/Unity/SaveConfig.cs` | `fresh-reference-candidate` |
| `api:7b132fa90d4339302b3d248f80239183dcf800bdc811b374cf62453efda9faf4` | `UnityArchitect.Platforms.Unity.Save` | `UnityArchitect.Platforms.Unity.Save.SaveConfig` | property | public | `System.String DirectoryName { public get; }` | `Assets/UnityArchitect/Modules/Save/Runtime/Unity/SaveConfig.cs` | `passive-owning-contract-review` |
| `api:e231771521f34e2b709769e72047ad44c5720b23a734cb8f2f09ae4e82d7922a` | `UnityArchitect.Platforms.Unity.Save` | `UnityArchitect.Platforms.Unity.Save.SaveConfig` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Save.SaveConfig : UnityEngine.ScriptableObject` | `Assets/UnityArchitect/Modules/Save/Runtime/Unity/SaveConfig.cs` | `fresh-reference-candidate` |
| `api:3836d731c3471df49a2cacb1bec7a3255a46f447e273ec11b310369f1a229106` | `UnityArchitect.Platforms.Unity.Save` | `UnityArchitect.Platforms.Unity.Save.SaveKeyAttribute` | constructor | public | `public ctor()` | `Assets/UnityArchitect/Modules/Save/Runtime/Unity/SaveKeyAttribute.cs` | `fresh-reference-candidate` |
| `api:0fc8e859f6c5985f9cd9b34ce521bbee856d091498293cc90bc6ed15a52abeb4` | `UnityArchitect.Platforms.Unity.Save` | `UnityArchitect.Platforms.Unity.Save.SaveKeyAttribute` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Save.SaveKeyAttribute : UnityEngine.PropertyAttribute` | `Assets/UnityArchitect/Modules/Save/Runtime/Unity/SaveKeyAttribute.cs` | `fresh-reference-candidate` |
| `api:a9666c6fb3a6873d323e2fb997aae00e394337819253a521672cfd3a457a42c2` | `UnityArchitect.Platforms.Unity.Save` | `UnityArchitect.Platforms.Unity.Save.UnitySaveModule` | constructor | public | `public ctor(UnityArchitect.Platforms.Unity.Save.SaveConfig config)` | `Assets/UnityArchitect/Modules/Save/Runtime/Unity/UnitySaveModule.cs` | `fresh-reference-candidate` |
| `api:bf53cfa0ca7856a175afaaca85e2c36d23b0f93568722243b575fdad9d6a57f7` | `UnityArchitect.Platforms.Unity.Save` | `UnityArchitect.Platforms.Unity.Save.UnitySaveModule` | method | public | `public sealed override System.Void ConfigureServices(UnityArchitect.Core.DependencyInjection.ServiceCollection services)` | `Assets/UnityArchitect/Modules/Save/Runtime/Unity/UnitySaveModule.cs` | `fresh-reference-candidate` |
| `api:4f7ccd1665250dea404a3f5ade4ca43c3e50f8c424845ae37ffe47dfc0ca1ae3` | `UnityArchitect.Platforms.Unity.Save` | `UnityArchitect.Platforms.Unity.Save.UnitySaveModule` | property | public | ` sealed overrideSystem.Collections.Generic.IReadOnlyList&lt;System.Type&gt; Dependencies { public get; }` | `Assets/UnityArchitect/Modules/Save/Runtime/Unity/UnitySaveModule.cs` | `passive-owning-contract-review` |
| `api:721380e6626dc51bf0fc42e79ea1a3084e7ee9ef74ec7193c70d8fe2dae9d293` | `UnityArchitect.Platforms.Unity.Save` | `UnityArchitect.Platforms.Unity.Save.UnitySaveModule` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Save.UnitySaveModule : UnityArchitect.Core.Modules.IModule` | `Assets/UnityArchitect/Modules/Save/Runtime/Unity/UnitySaveModule.cs` | `fresh-reference-candidate` |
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
| `api:be7cbc3fec4e0be652cdea23af146fe7a2c41140a84d4f964b5353cf41924715` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.ISaveInspection` | method | public | `public abstract System.Threading.Tasks.Task&lt;System.String[]&gt; ListKeysAsync(System.Threading.CancellationToken cancellationToken = null)` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/ISaveInspection.cs` | `fresh-reference-candidate` |
| `api:3f98b083899ec9af3d129a28ab0a1fde3cb40c838156e722a7e1f107e2ee969a` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.ISaveInspection` | type | public | `public abstract interface UnityArchitect.Systems.Save.ISaveInspection` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/ISaveInspection.cs` | `fresh-reference-candidate` |
| `api:9087e834a59b16c6cc8098915ec67c175f893bcf563d1ff28a8996b6939ffd33` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.ISaveMigrationRegistry` | method | public | `public abstract System.Void Register&lt;TValue&gt;(System.Int32 fromSchemaVersion, System.Int32 toSchemaVersion, System.Func&lt;!!0, !!0&gt; migration)` | `` | `fresh-reference-candidate` |
| `api:0ef992706c3c7300f76a070dbf504c461c9c78cf0c8453966da13e2c583d595d` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.ISaveMigrationRegistry` | type | public | `public abstract interface UnityArchitect.Systems.Save.ISaveMigrationRegistry` | `` | `fresh-reference-candidate` |
| `api:4983bfca6a8ccaa653b3d91c013b89d40948bb0ed5e081e95dcb72d06a2f7387` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.ISaveSerializer` | method | public | `public abstract !!0 Deserialize&lt;TValue&gt;(System.Byte[] data)` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/ISaveSerializer.cs` | `fresh-reference-candidate` |
| `api:23778f78c791591e62d1e747aa0a9f54f5faa745b5f86db6094a64cbddcd7739` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.ISaveSerializer` | method | public | `public abstract System.Byte[] Serialize&lt;TValue&gt;(!!0 value)` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/ISaveSerializer.cs` | `fresh-reference-candidate` |
| `api:4fbb06b307acbb14260deec31a68617712108fb980c7bfd5e32857a85f9ad9db` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.ISaveSerializer` | type | public | `public abstract interface UnityArchitect.Systems.Save.ISaveSerializer` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/ISaveSerializer.cs` | `fresh-reference-candidate` |
| `api:ef4902531e601b37ac75b8443551a0a2719363df21dbd0bbb5c1a51adab4dbc9` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.ISaveService` | method | public | `public abstract System.Threading.Tasks.Task DeleteAllAsync(System.Threading.CancellationToken cancellationToken = null)` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/ISaveService.cs` | `fresh-reference-candidate` |
| `api:94b2d26828409a0032c89592b1aec7d747c5b58ccce33f66ef0724c309bc2c3f` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.ISaveService` | method | public | `public abstract System.Threading.Tasks.Task DeleteAsync(System.String key, System.Threading.CancellationToken cancellationToken = null)` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/ISaveService.cs` | `fresh-reference-candidate` |
| `api:fcf9f406c6af5477436e9e8c0c96fe101b81aff01ff7a891a611ffb6828f1aba` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.ISaveService` | method | public | `public abstract System.Threading.Tasks.Task SaveAsync&lt;TValue&gt;(System.String key, !!0 value, System.Threading.CancellationToken cancellationToken = null)` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/ISaveService.cs` | `fresh-reference-candidate` |
| `api:db1ad878943aa222a02edc12971205236c29878d4c174e197083c6a1b67e1bc4` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.ISaveService` | method | public | `public abstract System.Threading.Tasks.Task&lt;!!0&gt; LoadAsync&lt;TValue&gt;(System.String key, System.Threading.CancellationToken cancellationToken = null)` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/ISaveService.cs` | `fresh-reference-candidate` |
| `api:2148050a3c57f20a33f313d95d2b5ab37acd50b8c2617fd132f637a542298141` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.ISaveService` | method | public | `public abstract System.Threading.Tasks.Task&lt;System.Boolean&gt; ExistsAsync(System.String key, System.Threading.CancellationToken cancellationToken = null)` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/ISaveService.cs` | `fresh-reference-candidate` |
| `api:f6b13b7d125d6d3d9a16461f6969a28c1202b54c6fb59ff9a142b54550f10f80` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.ISaveService` | method | public | `public abstract System.Threading.Tasks.Task&lt;UnityArchitect.Systems.Save.SaveLoadResult&lt;!!0&gt;&gt; TryLoadAsync&lt;TValue&gt;(System.String key, System.Threading.CancellationToken cancellationToken = null)` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/ISaveService.cs` | `fresh-reference-candidate` |
| `api:de0329834b17e8b790019c23afcf3e0f69ba1f110117369aecdcbc5607853ce5` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.ISaveService` | type | public | `public abstract interface UnityArchitect.Systems.Save.ISaveService` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/ISaveService.cs` | `fresh-reference-candidate` |
| `api:00ee040f87ed1155b8e599d206e8e6b92faf72c2fd70b28f645a5caaf296b298` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.ISaveStorage` | method | public | `public abstract System.Threading.Tasks.Task DeleteAllAsync(System.Threading.CancellationToken cancellationToken = null)` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/ISaveStorage.cs` | `fresh-reference-candidate` |
| `api:fbb67ffeec3fb66e8562191a1e74b4599b567166862dac0e7e19b31e99b1fd52` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.ISaveStorage` | method | public | `public abstract System.Threading.Tasks.Task DeleteAsync(System.String key, System.Threading.CancellationToken cancellationToken = null)` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/ISaveStorage.cs` | `fresh-reference-candidate` |
| `api:e6d9bcbfbfdc6dc841ed1f44f90d7443117f8737288396438d449bc5a9c806f3` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.ISaveStorage` | method | public | `public abstract System.Threading.Tasks.Task WriteAsync(System.String key, System.Byte[] data, System.Threading.CancellationToken cancellationToken = null)` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/ISaveStorage.cs` | `fresh-reference-candidate` |
| `api:dac5291805da6c4eb981c4a584550cc2c5778c3fd2c455a487289f194c0adef3` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.ISaveStorage` | method | public | `public abstract System.Threading.Tasks.Task&lt;System.Boolean&gt; ExistsAsync(System.String key, System.Threading.CancellationToken cancellationToken = null)` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/ISaveStorage.cs` | `fresh-reference-candidate` |
| `api:290edcc7cae3dd0d9b2b3dd453d7c13ed89e7406005a74f21b6102173b705383` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.ISaveStorage` | method | public | `public abstract System.Threading.Tasks.Task&lt;System.Byte[]&gt; ReadAsync(System.String key, System.Threading.CancellationToken cancellationToken = null)` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/ISaveStorage.cs` | `fresh-reference-candidate` |
| `api:7d8e5825d96cda80473494d941e542ba5789214a6965cdaa6cf7a3bf9891b0b1` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.ISaveStorage` | method | public | `public abstract System.Threading.Tasks.Task&lt;System.Byte[]&gt; TryReadAsync(System.String key, System.Threading.CancellationToken cancellationToken = null)` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/ISaveStorage.cs` | `fresh-reference-candidate` |
| `api:49ccd19fb2a6d62f92525cdbc35ef488145b81f3d073ff4387c4e94c5df8c482` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.ISaveStorage` | type | public | `public abstract interface UnityArchitect.Systems.Save.ISaveStorage` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/ISaveStorage.cs` | `fresh-reference-candidate` |
| `api:15fd3dfccc1cb8f92e0165a958cc504b7a5059b304631586023e34dc6bf303e0` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.IVersionedSaveService` | method | public | `public abstract System.Threading.Tasks.Task SaveAsync&lt;TValue&gt;(System.String key, !!0 value, System.Int32 schemaVersion, System.Threading.CancellationToken cancellationToken = null)` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/IVersionedSaveService.cs` | `fresh-reference-candidate` |
| `api:b1aec52c137ae68604af65513fa774a6804ffa38d396ca6f5e411d2c8b1bf5e8` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.IVersionedSaveService` | method | public | `public abstract System.Threading.Tasks.Task&lt;UnityArchitect.Systems.Save.VersionedSaveLoadResult&lt;!!0&gt;&gt; TryLoadAsync&lt;TValue&gt;(System.String key, System.Int32 targetSchemaVersion, System.Threading.CancellationToken cancellationToken = null)` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/IVersionedSaveService.cs` | `fresh-reference-candidate` |
| `api:83fe9770b5b56f11b30700f2746987033ecf51425525fe1bccbb18af7d55554d` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.IVersionedSaveService` | type | public | `public abstract interface UnityArchitect.Systems.Save.IVersionedSaveService` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/IVersionedSaveService.cs` | `fresh-reference-candidate` |
| `api:84f5dae4a4f7991bcaf8f41a94878f91d9f4f344ae00430acb385a8cd607504c` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.SaveEnvelopeFormat` | field | public | `public static const System.Int32 Current = 2` | `` | `missing` |
| `api:fd3db0cd054a25a656da170fae93c4040a3bdb6dfda0d144a0623b2f9ccf6299` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.SaveEnvelopeFormat` | field | public | `public static const System.Int32 Legacy = 1` | `` | `missing` |
| `api:cfb51fcab34f443fa44112e1a383ca0120729783e9f888ece62db483d4851627` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.SaveEnvelopeFormat` | method | public | `public static System.Boolean IsSupported(System.Int32 formatVersion)` | `` | `missing` |
| `api:fabfc3be737df88bf814d89ce87a4507cf476d71c28a3b0e805b41cc9b546432` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.SaveEnvelopeFormat` | type | public | `public static class UnityArchitect.Systems.Save.SaveEnvelopeFormat` | `` | `missing` |
| `api:edb98414ccc549085d2363e89cf6670dbfb5016057710a231358a9b680311bb2` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.SaveKeyValidator` | method | public | `public static System.Void Validate(System.String key)` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/SaveKeyValidator.cs` | `fresh-reference-candidate` |
| `api:08fcd5b17f5ac366beb5ab5e059c8f0cebfbdba4a0c2f20b5e99c6e7bd046d84` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.SaveKeyValidator` | type | public | `public static class UnityArchitect.Systems.Save.SaveKeyValidator` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/SaveKeyValidator.cs` | `fresh-reference-candidate` |
| `api:9a6f97b4b61dd4840bf18b11457d587564060932be7420df4f4915cd3c2d613a` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.SaveLoadResult`1` | constructor | public | `public ctor(System.Boolean success, !0 value)` | `` | `missing` |
| `api:037461ee601d542266f549a1e971d084af544f0bde2a018f8cbcda87a4d1d7b8` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.SaveLoadResult`1` | method | public | `public static UnityArchitect.Systems.Save.SaveLoadResult&lt;!0&gt; Corrupted(System.String error = null)` | `` | `missing` |
| `api:71ef818f2652ca19111a0b5cf5b63a93907c6f12697c9a13d8895cb9837ea990` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.SaveLoadResult`1` | method | public | `public static UnityArchitect.Systems.Save.SaveLoadResult&lt;!0&gt; NotFound()` | `` | `fresh-reference-candidate` |
| `api:946a13ed1ded35f6e267678b848223ad0ad7f5efc56991b120c552ee5f992003` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.SaveLoadResult`1` | method | public | `public static UnityArchitect.Systems.Save.SaveLoadResult&lt;!0&gt; Succeeded(!0 value)` | `` | `fresh-reference-candidate` |
| `api:033bf6333a8fce41d707a56e597f25a696b37e3f1be63b668c963c136eb1b101` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.SaveLoadResult`1` | property | public | `!0 Value { public get; }` | `` | `fresh-reference-candidate` |
| `api:4f3bfb97ef7f5d8a2aeb0b3f4ab917e84ef72528a44578fe4bd2c427bc4eb025` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.SaveLoadResult`1` | property | public | `System.Boolean Success { public get; }` | `` | `fresh-reference-candidate` |
| `api:ea6068fcf38176f8b60efa33333a922158802bb8d89d92b827f38eab80e4470b` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.SaveLoadResult`1` | property | public | `System.String Error { public get; }` | `` | `fresh-reference-candidate` |
| `api:453642f1b214661521dc1a3b16db70a90737d8b3282667e1218f37fc73c4b239` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.SaveLoadResult`1` | property | public | `UnityArchitect.Systems.Save.SaveLoadStatus Status { public get; }` | `` | `fresh-reference-candidate` |
| `api:cc51af8fe9e6b316955044f7cbe25ad39089a1a21610b269fa9f79047202be35` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.SaveLoadResult`1` | type | public | `public sealed class UnityArchitect.Systems.Save.SaveLoadResult`1` | `` | `fresh-reference-candidate` |
| `api:9ccc387bcff66d98750cdd9a80e375d9899c1409003829c9de38b6d82d5f4310` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.SaveLoadStatus` | enum-value | public | `public static const UnityArchitect.Systems.Save.SaveLoadStatus Corrupted = 2` | `` | `passive-owning-contract-review` |
| `api:f603592f0b196d07e616fcf4061e18ed9f6af6d3d251bc4a05f6caa039c0c9be` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.SaveLoadStatus` | enum-value | public | `public static const UnityArchitect.Systems.Save.SaveLoadStatus NotFound = 1` | `` | `passive-owning-contract-review` |
| `api:6590b82b5ed68b435411090973514675c3afaad8c052a7a979e2e61db6c58c72` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.SaveLoadStatus` | enum-value | public | `public static const UnityArchitect.Systems.Save.SaveLoadStatus Succeeded = 0` | `` | `passive-owning-contract-review` |
| `api:cc5b5b7f9f8d595a83c7a2e02f2582a4790b30674342ecb3a29bf94e44c80aad` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.SaveLoadStatus` | type | public | `public sealed enum UnityArchitect.Systems.Save.SaveLoadStatus` | `` | `fresh-reference-candidate` |
| `api:d2bc1871dbe03451f6da0ffd5f58d8f0cb65cc1a2a6f3a2644fafaf9ed477f30` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.SaveModule` | constructor | public | `public ctor()` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/SaveModule.cs` | `fresh-reference-candidate` |
| `api:0ef37db49f116cd9360df831181faeefa70ce3ab5b0b36f5c41645f1cd115999` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.SaveModule` | method | public | `public sealed override System.Void ConfigureServices(UnityArchitect.Core.DependencyInjection.ServiceCollection services)` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/SaveModule.cs` | `fresh-reference-candidate` |
| `api:485e3584db58920a5040781c3805c85cf5b864bd676febbb7f1fef6d49e32282` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.SaveModule` | property | public | ` sealed overrideSystem.Collections.Generic.IReadOnlyList&lt;System.Type&gt; Dependencies { public get; }` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/SaveModule.cs` | `passive-owning-contract-review` |
| `api:210deecbe4a6d53535f168fd06d55bb4f35d791c68908644e0d71f62da6c2317` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.SaveModule` | type | public | `public sealed class UnityArchitect.Systems.Save.SaveModule : UnityArchitect.Core.Modules.IModule` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/SaveModule.cs` | `fresh-reference-candidate` |
| `api:8058d6ad6ec85740a1223cff3b1702651874c00d297d9b4674ab8f4a457e9255` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.VersionedSaveLoadResult`1` | property | public | `!0 Value { public get; }` | `` | `fresh-reference-candidate` |
| `api:df70418884f0bb595fb071ba1805d1e55c672b382a5a01045eca71107530b656` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.VersionedSaveLoadResult`1` | property | public | `System.Boolean Success { public get; }` | `` | `fresh-reference-candidate` |
| `api:5656e3db6b7cbecce117de40fc2a102d1c4f8b801488d072ace8db97fd9360f0` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.VersionedSaveLoadResult`1` | property | public | `System.Boolean WasMigrated { public get; }` | `` | `fresh-reference-candidate` |
| `api:f99ef0a4c62277f6d34b1537769d33967ef057e9f877346e6c4b17c0a6a7dd71` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.VersionedSaveLoadResult`1` | property | public | `System.Int32 StoredSchemaVersion { public get; }` | `` | `fresh-reference-candidate` |
| `api:0364c6eb99023ee8fdbfe80faec5e67ee8ca77aceeaf8b221c415d2bdc44b7c9` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.VersionedSaveLoadResult`1` | property | public | `System.Int32 TargetSchemaVersion { public get; }` | `` | `fresh-reference-candidate` |
| `api:b16c5b030ef1b1f1cedcefea085be6410f5199922df5309714b4f0f3d31039e9` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.VersionedSaveLoadResult`1` | property | public | `System.String Error { public get; }` | `` | `fresh-reference-candidate` |
| `api:2362a56a8420c62ab2b51fc0edd33a11456c0113c05aa6b38d82f1768cf428ca` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.VersionedSaveLoadResult`1` | property | public | `UnityArchitect.Systems.Save.VersionedSaveLoadStatus Status { public get; }` | `` | `fresh-reference-candidate` |
| `api:41833a8a927807c46033a6296582a1a8188370cfc9ee934d93786bfd0ad67657` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.VersionedSaveLoadResult`1` | type | public | `public sealed class UnityArchitect.Systems.Save.VersionedSaveLoadResult`1` | `` | `fresh-reference-candidate` |
| `api:0f44d43fadb4e97ea3b3a36fe5e783b1f59eb34abdeab64c47ebae011c03a7d7` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.VersionedSaveLoadStatus` | enum-value | public | `public static const UnityArchitect.Systems.Save.VersionedSaveLoadStatus Corrupted = 2` | `` | `passive-owning-contract-review` |
| `api:db7ae615cfe998274ae02db24152ebaef9d2ac41e13a64c3d372ce6457321a29` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.VersionedSaveLoadStatus` | enum-value | public | `public static const UnityArchitect.Systems.Save.VersionedSaveLoadStatus MigrationMissing = 4` | `` | `passive-owning-contract-review` |
| `api:545588d7db558f7d0b77770ba4cca6cefe737ed609b421b4c0dff3a1e0390baf` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.VersionedSaveLoadStatus` | enum-value | public | `public static const UnityArchitect.Systems.Save.VersionedSaveLoadStatus NewerSchema = 3` | `` | `passive-owning-contract-review` |
| `api:2819ca42d1a2c61afd1f2d675a9f62b67951f22fb5de9b40abfcf84514167db2` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.VersionedSaveLoadStatus` | enum-value | public | `public static const UnityArchitect.Systems.Save.VersionedSaveLoadStatus NotFound = 1` | `` | `passive-owning-contract-review` |
| `api:f0868de6cc11d77d76f430bb49451caef90054d42df6490d3c5a4063cee21125` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.VersionedSaveLoadStatus` | enum-value | public | `public static const UnityArchitect.Systems.Save.VersionedSaveLoadStatus Succeeded = 0` | `` | `passive-owning-contract-review` |
| `api:ede3fd31a3cd5f10fdcdc0f41ceabaadf69220b66bee5bee0256e82b84b546fb` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.VersionedSaveLoadStatus` | type | public | `public sealed enum UnityArchitect.Systems.Save.VersionedSaveLoadStatus` | `` | `fresh-reference-candidate` |

## Deferred work

Promote individual APIs or this module only after the canonical coverage ledger records the owning contract and current evidence. Provider/device boundaries and missing candidates remain explicit; this generated file never changes those semantic decisions.
