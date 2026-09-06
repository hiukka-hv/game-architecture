---
document_id: "UA-MODULE-SAVE"
title: "Save"
document_type: "module"
status: "generated-current"
verification_level: "mixed-curated-and-inventory"
implementation_state: "Inventory Pending"
last_verified_at: "2026-08-29T13:46:17.2568461Z"
project_fingerprint: "a652b6aaf7db5ff7c0aeee46d5eba499517a2c4436674245812cc13bdd58f2e9"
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

- Curated ledger status: **Inventory Pending**.
- Inventory campaign: `1`.
- Public types: **18**.
- Public API entries: **77**.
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
| `UnityArchitect.Platforms.Unity.Save` | module | source-fallback | 3 | 10 |
| `UnityArchitect.Platforms.Unity.Save.Editor` | module | source-fallback | 3 | 8 |
| `UnityArchitect.Systems.Save` | module | compiled-metadata | 12 | 59 |

Internal assembly references outside this owner:

- `UnityArchitect.Core`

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
| `fresh-reference-candidate` | 26 | Fresh reference candidate |
| `missing` | 24 | No compiled-reference candidate |
| `passive-owning-contract-review` | 9 | Owning-contract review candidate |
| `provider-pending` | 18 | Provider/device review pending |
| `stale-reference-candidate` | 0 | Stale reference candidate |

Lifecycle-related types found by name (review candidates, not proof):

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
| `api:52620afbf67bdcf45a6d9cd98eda8feaaf0c276263c66897fa643c6cafaeaad6` | `UnityArchitect.Platforms.Unity.Save` | `UnityArchitect.Platforms.Unity.Save.SaveConfig` | field | public | `public const string FileExtension = ".save"` | `Assets/UnityArchitect/Modules/Save/Runtime/Unity/SaveConfig.cs` | `provider-pending` |
| `api:6d5755468c49d0088d483855bd936ecc900d74c68c10b9a9b23f37aa80d61d70` | `UnityArchitect.Platforms.Unity.Save` | `UnityArchitect.Platforms.Unity.Save.SaveConfig` | method | public | `public string ResolveDirectoryPath()` | `Assets/UnityArchitect/Modules/Save/Runtime/Unity/SaveConfig.cs` | `provider-pending` |
| `api:f5e8662d21330c22dcb0dfb202533bd3ba098548c0d0492840a49af8e232e7b4` | `UnityArchitect.Platforms.Unity.Save` | `UnityArchitect.Platforms.Unity.Save.SaveConfig` | method | public | `public void Validate()` | `Assets/UnityArchitect/Modules/Save/Runtime/Unity/SaveConfig.cs` | `provider-pending` |
| `api:3c224f1de55eb463e6ffe907ca80039ccca7199b60e70a61c7b32046037a27f6` | `UnityArchitect.Platforms.Unity.Save` | `UnityArchitect.Platforms.Unity.Save.SaveConfig` | property | public | `public string DirectoryName { get; }` | `Assets/UnityArchitect/Modules/Save/Runtime/Unity/SaveConfig.cs` | `provider-pending` |
| `api:447ffe0d17a70f4ec2867e6ebb42533b7fab98861ff8ddf5fd0ab75a3259e408` | `UnityArchitect.Platforms.Unity.Save` | `UnityArchitect.Platforms.Unity.Save.SaveConfig` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Save.SaveConfig : ScriptableObject` | `Assets/UnityArchitect/Modules/Save/Runtime/Unity/SaveConfig.cs` | `provider-pending` |
| `api:c0554cc5f0a78f21d9b4d2caf3d7fca1976e63e1efcf3b764f59ba6ace139c82` | `UnityArchitect.Platforms.Unity.Save` | `UnityArchitect.Platforms.Unity.Save.SaveKeyAttribute` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Save.SaveKeyAttribute : PropertyAttribute` | `Assets/UnityArchitect/Modules/Save/Runtime/Unity/SaveKeyAttribute.cs` | `provider-pending` |
| `api:dead64e4dbb9a423877a0fce4cc36d4bb044955220a4619585fa0596ae26f63f` | `UnityArchitect.Platforms.Unity.Save` | `UnityArchitect.Platforms.Unity.Save.UnitySaveModule` | constructor | public | `public ctor(SaveConfig config)` | `Assets/UnityArchitect/Modules/Save/Runtime/Unity/UnitySaveModule.cs` | `provider-pending` |
| `api:0e6e6b71c0ccb2802a92db7046ac75d2c89ce882af0400903175bdb94ef7dff8` | `UnityArchitect.Platforms.Unity.Save` | `UnityArchitect.Platforms.Unity.Save.UnitySaveModule` | method | public | `public void ConfigureServices(ServiceCollection services)` | `Assets/UnityArchitect/Modules/Save/Runtime/Unity/UnitySaveModule.cs` | `provider-pending` |
| `api:abd057584800718ef33397858fdf598557b76f3810abe367546c5e97728e7b42` | `UnityArchitect.Platforms.Unity.Save` | `UnityArchitect.Platforms.Unity.Save.UnitySaveModule` | property | public | `public IReadOnlyList&lt;Type&gt; Dependencies { get; }` | `Assets/UnityArchitect/Modules/Save/Runtime/Unity/UnitySaveModule.cs` | `provider-pending` |
| `api:38e053c4af731c884fc0b18073ec52ea94860dbd9d157900799ce2453cd0bbba` | `UnityArchitect.Platforms.Unity.Save` | `UnityArchitect.Platforms.Unity.Save.UnitySaveModule` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Save.UnitySaveModule : IModule` | `Assets/UnityArchitect/Modules/Save/Runtime/Unity/UnitySaveModule.cs` | `provider-pending` |
| `api:f509e0cdc1e0fd2c3581fff9760b86debd7105f4b2ffe12265038a291801912d` | `UnityArchitect.Platforms.Unity.Save.Editor` | `UnityArchitect.Platforms.Unity.Save.Editor.SaveKeyGenerator` | method | public | `public static string Generate(string assetName)` | `Assets/UnityArchitect/Modules/Save/Editor/SaveKeyGenerator.cs` | `provider-pending` |
| `api:7d3e7cdbab12bcdc38d8dce3dbe5542dff67f74781cb64d549fbd766237c1970` | `UnityArchitect.Platforms.Unity.Save.Editor` | `UnityArchitect.Platforms.Unity.Save.Editor.SaveKeyGenerator` | type | public | `public static class UnityArchitect.Platforms.Unity.Save.Editor.SaveKeyGenerator` | `Assets/UnityArchitect/Modules/Save/Editor/SaveKeyGenerator.cs` | `provider-pending` |
| `api:4ac6167395a47f9d31911605a67865cefc3d16c1928a92037c68f217ca478052` | `UnityArchitect.Platforms.Unity.Save.Editor` | `UnityArchitect.Platforms.Unity.Save.Editor.SaveKeyPropertyDrawer` | method | public | `public override float GetPropertyHeight(SerializedProperty property, GUIContent label)` | `Assets/UnityArchitect/Modules/Save/Editor/SaveKeyPropertyDrawer.cs` | `provider-pending` |
| `api:b5d372fce00592194568caba999bbc429d0dc9a67909bf3804bf6ad52bf97082` | `UnityArchitect.Platforms.Unity.Save.Editor` | `UnityArchitect.Platforms.Unity.Save.Editor.SaveKeyPropertyDrawer` | method | public | `public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)` | `Assets/UnityArchitect/Modules/Save/Editor/SaveKeyPropertyDrawer.cs` | `provider-pending` |
| `api:b70225b922eb39ca8232fb61433a46a309b262f01ff283e1eef3f68a362ab2bf` | `UnityArchitect.Platforms.Unity.Save.Editor` | `UnityArchitect.Platforms.Unity.Save.Editor.SaveKeyPropertyDrawer` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Save.Editor.SaveKeyPropertyDrawer : PropertyDrawer` | `Assets/UnityArchitect/Modules/Save/Editor/SaveKeyPropertyDrawer.cs` | `provider-pending` |
| `api:b1b781d991a7b27a4d617c9ae552b99836077a33e9307c3849a0b12b3626cd0b` | `UnityArchitect.Platforms.Unity.Save.Editor` | `UnityArchitect.Platforms.Unity.Save.Editor.SaveManagerWindow` | method | public | `public static void Open()` | `Assets/UnityArchitect/Modules/Save/Editor/SaveManagerWindow.cs` | `provider-pending` |
| `api:da8148d7fcde5e445c44397bb061d55aca823026c7d4e9f0874a9f2d8272f069` | `UnityArchitect.Platforms.Unity.Save.Editor` | `UnityArchitect.Platforms.Unity.Save.Editor.SaveManagerWindow` | method | public | `public static void Open(SaveConfig config)` | `Assets/UnityArchitect/Modules/Save/Editor/SaveManagerWindow.cs` | `provider-pending` |
| `api:180d3375a85333736de140a7032bcad35e7dc29cd6fc0dc2cbd7ca95936786af` | `UnityArchitect.Platforms.Unity.Save.Editor` | `UnityArchitect.Platforms.Unity.Save.Editor.SaveManagerWindow` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Save.Editor.SaveManagerWindow : EditorWindow` | `Assets/UnityArchitect/Modules/Save/Editor/SaveManagerWindow.cs` | `provider-pending` |
| `api:9087e834a59b16c6cc8098915ec67c175f893bcf563d1ff28a8996b6939ffd33` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.ISaveMigrationRegistry` | method | public | `public abstract System.Void Register&lt;TValue&gt;(System.Int32 fromSchemaVersion, System.Int32 toSchemaVersion, System.Func&lt;!!0, !!0&gt; migration)` | `` | `fresh-reference-candidate` |
| `api:0ef992706c3c7300f76a070dbf504c461c9c78cf0c8453966da13e2c583d595d` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.ISaveMigrationRegistry` | type | public | `public abstract interface UnityArchitect.Systems.Save.ISaveMigrationRegistry` | `` | `fresh-reference-candidate` |
| `api:4983bfca6a8ccaa653b3d91c013b89d40948bb0ed5e081e95dcb72d06a2f7387` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.ISaveSerializer` | method | public | `public abstract !!0 Deserialize&lt;TValue&gt;(System.Byte[] data)` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/ISaveSerializer.cs` | `missing` |
| `api:23778f78c791591e62d1e747aa0a9f54f5faa745b5f86db6094a64cbddcd7739` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.ISaveSerializer` | method | public | `public abstract System.Byte[] Serialize&lt;TValue&gt;(!!0 value)` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/ISaveSerializer.cs` | `missing` |
| `api:4fbb06b307acbb14260deec31a68617712108fb980c7bfd5e32857a85f9ad9db` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.ISaveSerializer` | type | public | `public abstract interface UnityArchitect.Systems.Save.ISaveSerializer` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/ISaveSerializer.cs` | `missing` |
| `api:ef4902531e601b37ac75b8443551a0a2719363df21dbd0bbb5c1a51adab4dbc9` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.ISaveService` | method | public | `public abstract System.Threading.Tasks.Task DeleteAllAsync(System.Threading.CancellationToken cancellationToken = null)` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/ISaveService.cs` | `missing` |
| `api:94b2d26828409a0032c89592b1aec7d747c5b58ccce33f66ef0724c309bc2c3f` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.ISaveService` | method | public | `public abstract System.Threading.Tasks.Task DeleteAsync(System.String key, System.Threading.CancellationToken cancellationToken = null)` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/ISaveService.cs` | `missing` |
| `api:fcf9f406c6af5477436e9e8c0c96fe101b81aff01ff7a891a611ffb6828f1aba` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.ISaveService` | method | public | `public abstract System.Threading.Tasks.Task SaveAsync&lt;TValue&gt;(System.String key, !!0 value, System.Threading.CancellationToken cancellationToken = null)` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/ISaveService.cs` | `fresh-reference-candidate` |
| `api:db1ad878943aa222a02edc12971205236c29878d4c174e197083c6a1b67e1bc4` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.ISaveService` | method | public | `public abstract System.Threading.Tasks.Task&lt;!!0&gt; LoadAsync&lt;TValue&gt;(System.String key, System.Threading.CancellationToken cancellationToken = null)` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/ISaveService.cs` | `missing` |
| `api:2148050a3c57f20a33f313d95d2b5ab37acd50b8c2617fd132f637a542298141` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.ISaveService` | method | public | `public abstract System.Threading.Tasks.Task&lt;System.Boolean&gt; ExistsAsync(System.String key, System.Threading.CancellationToken cancellationToken = null)` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/ISaveService.cs` | `missing` |
| `api:f6b13b7d125d6d3d9a16461f6969a28c1202b54c6fb59ff9a142b54550f10f80` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.ISaveService` | method | public | `public abstract System.Threading.Tasks.Task&lt;UnityArchitect.Systems.Save.SaveLoadResult&lt;!!0&gt;&gt; TryLoadAsync&lt;TValue&gt;(System.String key, System.Threading.CancellationToken cancellationToken = null)` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/ISaveService.cs` | `fresh-reference-candidate` |
| `api:de0329834b17e8b790019c23afcf3e0f69ba1f110117369aecdcbc5607853ce5` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.ISaveService` | type | public | `public abstract interface UnityArchitect.Systems.Save.ISaveService` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/ISaveService.cs` | `fresh-reference-candidate` |
| `api:00ee040f87ed1155b8e599d206e8e6b92faf72c2fd70b28f645a5caaf296b298` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.ISaveStorage` | method | public | `public abstract System.Threading.Tasks.Task DeleteAllAsync(System.Threading.CancellationToken cancellationToken = null)` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/ISaveStorage.cs` | `missing` |
| `api:fbb67ffeec3fb66e8562191a1e74b4599b567166862dac0e7e19b31e99b1fd52` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.ISaveStorage` | method | public | `public abstract System.Threading.Tasks.Task DeleteAsync(System.String key, System.Threading.CancellationToken cancellationToken = null)` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/ISaveStorage.cs` | `missing` |
| `api:e6d9bcbfbfdc6dc841ed1f44f90d7443117f8737288396438d449bc5a9c806f3` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.ISaveStorage` | method | public | `public abstract System.Threading.Tasks.Task WriteAsync(System.String key, System.Byte[] data, System.Threading.CancellationToken cancellationToken = null)` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/ISaveStorage.cs` | `missing` |
| `api:dac5291805da6c4eb981c4a584550cc2c5778c3fd2c455a487289f194c0adef3` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.ISaveStorage` | method | public | `public abstract System.Threading.Tasks.Task&lt;System.Boolean&gt; ExistsAsync(System.String key, System.Threading.CancellationToken cancellationToken = null)` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/ISaveStorage.cs` | `missing` |
| `api:290edcc7cae3dd0d9b2b3dd453d7c13ed89e7406005a74f21b6102173b705383` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.ISaveStorage` | method | public | `public abstract System.Threading.Tasks.Task&lt;System.Byte[]&gt; ReadAsync(System.String key, System.Threading.CancellationToken cancellationToken = null)` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/ISaveStorage.cs` | `missing` |
| `api:7d8e5825d96cda80473494d941e542ba5789214a6965cdaa6cf7a3bf9891b0b1` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.ISaveStorage` | method | public | `public abstract System.Threading.Tasks.Task&lt;System.Byte[]&gt; TryReadAsync(System.String key, System.Threading.CancellationToken cancellationToken = null)` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/ISaveStorage.cs` | `missing` |
| `api:49ccd19fb2a6d62f92525cdbc35ef488145b81f3d073ff4387c4e94c5df8c482` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.ISaveStorage` | type | public | `public abstract interface UnityArchitect.Systems.Save.ISaveStorage` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/ISaveStorage.cs` | `missing` |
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
| `api:ea6068fcf38176f8b60efa33333a922158802bb8d89d92b827f38eab80e4470b` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.SaveLoadResult`1` | property | public | `System.String Error { public get; }` | `` | `passive-owning-contract-review` |
| `api:453642f1b214661521dc1a3b16db70a90737d8b3282667e1218f37fc73c4b239` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.SaveLoadResult`1` | property | public | `UnityArchitect.Systems.Save.SaveLoadStatus Status { public get; }` | `` | `passive-owning-contract-review` |
| `api:cc51af8fe9e6b316955044f7cbe25ad39089a1a21610b269fa9f79047202be35` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.SaveLoadResult`1` | type | public | `public sealed class UnityArchitect.Systems.Save.SaveLoadResult`1` | `` | `fresh-reference-candidate` |
| `api:9ccc387bcff66d98750cdd9a80e375d9899c1409003829c9de38b6d82d5f4310` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.SaveLoadStatus` | enum-value | public | `public static const UnityArchitect.Systems.Save.SaveLoadStatus Corrupted = 2` | `` | `missing` |
| `api:f603592f0b196d07e616fcf4061e18ed9f6af6d3d251bc4a05f6caa039c0c9be` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.SaveLoadStatus` | enum-value | public | `public static const UnityArchitect.Systems.Save.SaveLoadStatus NotFound = 1` | `` | `missing` |
| `api:6590b82b5ed68b435411090973514675c3afaad8c052a7a979e2e61db6c58c72` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.SaveLoadStatus` | enum-value | public | `public static const UnityArchitect.Systems.Save.SaveLoadStatus Succeeded = 0` | `` | `missing` |
| `api:cc5b5b7f9f8d595a83c7a2e02f2582a4790b30674342ecb3a29bf94e44c80aad` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.SaveLoadStatus` | type | public | `public sealed enum UnityArchitect.Systems.Save.SaveLoadStatus` | `` | `missing` |
| `api:d2bc1871dbe03451f6da0ffd5f58d8f0cb65cc1a2a6f3a2644fafaf9ed477f30` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.SaveModule` | constructor | public | `public ctor()` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/SaveModule.cs` | `fresh-reference-candidate` |
| `api:0ef37db49f116cd9360df831181faeefa70ce3ab5b0b36f5c41645f1cd115999` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.SaveModule` | method | public | `public sealed override System.Void ConfigureServices(UnityArchitect.Core.DependencyInjection.ServiceCollection services)` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/SaveModule.cs` | `fresh-reference-candidate` |
| `api:485e3584db58920a5040781c3805c85cf5b864bd676febbb7f1fef6d49e32282` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.SaveModule` | property | public | ` sealed overrideSystem.Collections.Generic.IReadOnlyList&lt;System.Type&gt; Dependencies { public get; }` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/SaveModule.cs` | `passive-owning-contract-review` |
| `api:210deecbe4a6d53535f168fd06d55bb4f35d791c68908644e0d71f62da6c2317` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.SaveModule` | type | public | `public sealed class UnityArchitect.Systems.Save.SaveModule : UnityArchitect.Core.Modules.IModule` | `Assets/UnityArchitect/Modules/Save/Runtime/Domain/SaveModule.cs` | `fresh-reference-candidate` |
| `api:8058d6ad6ec85740a1223cff3b1702651874c00d297d9b4674ab8f4a457e9255` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.VersionedSaveLoadResult`1` | property | public | `!0 Value { public get; }` | `` | `fresh-reference-candidate` |
| `api:df70418884f0bb595fb071ba1805d1e55c672b382a5a01045eca71107530b656` | `UnityArchitect.Systems.Save` | `UnityArchitect.Systems.Save.VersionedSaveLoadResult`1` | property | public | `System.Boolean Success { public get; }` | `` | `passive-owning-contract-review` |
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
