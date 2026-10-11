---
document_id: "UA-MODULE-INPUT"
title: "Input"
document_type: "module"
status: "generated-current"
verification_level: "mixed-curated-and-inventory"
implementation_state: "Evidence Mapping"
last_verified_at: "2026-10-11T15:45:17.6959450Z"
project_fingerprint: "17ac3d329d3e999454f75dbbb83d89eb94ea2d6bcad97fa5fe5840c48bea06ba"
source_scope:
  - ".agents/knowledge/foundation-public-api-inventory.json"
  - ".agents/knowledge/foundation-public-api-evidence-candidates.json"
  - ".agents/knowledge/module-public-api-coverage-ledger.md"
  - "Library/UnityArchitect/Architecture/manifest.json"
  - "Assets/UnityArchitect/Modules/Input/README.md"
---
# Input

Engine-independent input maps, typed actions, reference-counted ownership and suspension, and an isolated Unity Input System adapter for Unity Architect projects.

## Evidence classification

- Curated ledger status: **Evidence Mapping**.
- Inventory campaign: `2`.
- Public types: **14**.
- Public API entries: **66**.
- API inventory proves surface identity only. Candidate references below are navigation evidence, not behavioral verification.
- Canonical operational guide: [Assets/UnityArchitect/Modules/Input/README.md](../../../Assets/UnityArchitect/Modules/Input/README.md).
- Coverage ledger: [module-public-api-coverage-ledger.md](../../../.agents/knowledge/module-public-api-coverage-ledger.md).

## Runtime composition records

| Module type | Assembly | Layer | Declared module dependencies | Status |
|---|---|---|---|---|
| `UnityArchitect.Platforms.Unity.Input.UnityInputModule` | `UnityArchitect.Platforms.Unity.Input` | Unity Adapter | — | Requires runtime composition |
| `UnityArchitect.Systems.Input.InputModule` | `UnityArchitect.Systems.Input` | Engine Independent | — | Captured |

## Assemblies and dependency boundary

| Assembly | Owner kind | Source mode | Types | APIs |
|---|---|---|---:|---:|
| `UnityArchitect.Platforms.Unity.Input` | module | compiled-metadata | 3 | 9 |
| `UnityArchitect.Platforms.Unity.Input.Editor` | module | compiled-metadata | 2 | 8 |
| `UnityArchitect.Systems.Input` | module | compiled-metadata | 9 | 49 |

Internal assembly references outside this owner:

- `UnityArchitect.Core`
- `UnityArchitect.Platforms.Unity.EditorUi`

## Source and package adoption

Project-authored source boundaries observed in the inventory:

- `Assets/UnityArchitect/Modules/Input/Editor`
- `Assets/UnityArchitect/Modules/Input/Runtime`

Package specifications that include this owner's source:

| Package | Version | Description | Dependencies |
|---|---|---|---|
| `com.unityarchitect.input` | `0.1.0-beta.1` | Engine-independent input maps, typed actions, reference-counted ownership and suspension, and an isolated Unity Input System adapter for Unity Architect projects. | com.unity.inputsystem, com.unityarchitect.core |

## Validation and lifecycle review boundary

| Candidate class | Count | Meaning |
|---|---:|---|
| `fresh-reference-candidate` | 38 | Fresh reference candidate |
| `missing` | 9 | No compiled-reference candidate |
| `passive-owning-contract-review` | 4 | Owning-contract review candidate |
| `provider-pending` | 0 | Provider/device review pending |
| `stale-reference-candidate` | 10 | Stale reference candidate |

Lifecycle-related types found by name (review candidates, not proof):

- `UnityArchitect.Systems.Input.IInputAction`
- `UnityArchitect.Systems.Input.InputActionPhase`

## Public API inventory

Each `api:<sha256>` value is a stable inventory identifier. Readiness is only a pointer to possible evidence.

| Stable API ID | Assembly | Declaring type | Kind | Visibility | Signature | Source | Readiness |
|---|---|---|---|---|---|---|---|
| `api:a0e249c6c76d2596f73135db9d3cd5cd3e563a435e47420e683398a1fa072cbf` | `UnityArchitect.Platforms.Unity.Input` | `UnityArchitect.Platforms.Unity.Input.InputActionIdAttribute` | constructor | public | `public ctor(System.String mapPropertyName)` | `Assets/UnityArchitect/Modules/Input/Runtime/Unity/InputActionIdAttribute.cs` | `fresh-reference-candidate` |
| `api:5fe420165ee79b1a24c73d5b4047f3afc8c1994688822b7660b29d57253166ad` | `UnityArchitect.Platforms.Unity.Input` | `UnityArchitect.Platforms.Unity.Input.InputActionIdAttribute` | property | public | `System.String MapPropertyName { public get; }` | `Assets/UnityArchitect/Modules/Input/Runtime/Unity/InputActionIdAttribute.cs` | `stale-reference-candidate` |
| `api:d952f6f6c4931623a125e68e041168c4b53445f49fb816611aab1d56bf705d03` | `UnityArchitect.Platforms.Unity.Input` | `UnityArchitect.Platforms.Unity.Input.InputActionIdAttribute` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Input.InputActionIdAttribute : UnityEngine.PropertyAttribute` | `Assets/UnityArchitect/Modules/Input/Runtime/Unity/InputActionIdAttribute.cs` | `fresh-reference-candidate` |
| `api:3d4e07a030149bb06f4518ff53c67462722f5cfde6eb5d5a82c82935c1a193f2` | `UnityArchitect.Platforms.Unity.Input` | `UnityArchitect.Platforms.Unity.Input.InputMapIdAttribute` | constructor | public | `public ctor()` | `Assets/UnityArchitect/Modules/Input/Runtime/Unity/InputMapIdAttribute.cs` | `stale-reference-candidate` |
| `api:8911730651bfad3e46758c97a489e0308404763ae0abd265ccaafcd743c71a80` | `UnityArchitect.Platforms.Unity.Input` | `UnityArchitect.Platforms.Unity.Input.InputMapIdAttribute` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Input.InputMapIdAttribute : UnityEngine.PropertyAttribute` | `Assets/UnityArchitect/Modules/Input/Runtime/Unity/InputMapIdAttribute.cs` | `stale-reference-candidate` |
| `api:bb670fef6d9f0806e331947a37c1548a6684dfac6805f8824bc3bef89828b03a` | `UnityArchitect.Platforms.Unity.Input` | `UnityArchitect.Platforms.Unity.Input.UnityInputModule` | constructor | public | `public ctor(UnityEngine.InputSystem.InputActionAsset inputActions)` | `Assets/UnityArchitect/Modules/Input/Runtime/Unity/UnityInputModule.cs` | `fresh-reference-candidate` |
| `api:29029c8dc21d7e2d7a00a1d89f6e990454c2f18244fc576a54e1d1a93d93e43f` | `UnityArchitect.Platforms.Unity.Input` | `UnityArchitect.Platforms.Unity.Input.UnityInputModule` | method | public | `public sealed override System.Void ConfigureServices(UnityArchitect.Core.DependencyInjection.ServiceCollection services)` | `Assets/UnityArchitect/Modules/Input/Runtime/Unity/UnityInputModule.cs` | `fresh-reference-candidate` |
| `api:86ad98dfd85b18d1da12d40706407953608b090bb8302e5920ce9e4f92d82065` | `UnityArchitect.Platforms.Unity.Input` | `UnityArchitect.Platforms.Unity.Input.UnityInputModule` | property | public | ` sealed overrideSystem.Collections.Generic.IReadOnlyList&lt;System.Type&gt; Dependencies { public get; }` | `Assets/UnityArchitect/Modules/Input/Runtime/Unity/UnityInputModule.cs` | `fresh-reference-candidate` |
| `api:84ecce52862a35463c492b6d0c7cf144e20122d6ce59347a89b0711f1a42dc2a` | `UnityArchitect.Platforms.Unity.Input` | `UnityArchitect.Platforms.Unity.Input.UnityInputModule` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Input.UnityInputModule : UnityArchitect.Core.Modules.IModule` | `Assets/UnityArchitect/Modules/Input/Runtime/Unity/UnityInputModule.cs` | `fresh-reference-candidate` |
| `api:cded18ce4723afbe033af68e6422ed9a6b9f3452c2ea105cffdd1b23e038da38` | `UnityArchitect.Platforms.Unity.Input.Editor` | `UnityArchitect.Platforms.Unity.Input.Editor.InputActionIdPropertyDrawer` | constructor | public | `public ctor()` | `Assets/UnityArchitect/Modules/Input/Editor/InputActionIdPropertyDrawer.cs` | `missing` |
| `api:19771ec8c8bb7aa09bffdb12c6ff732f2a55ab9ecb4d0e6c687ec3b231c7dae7` | `UnityArchitect.Platforms.Unity.Input.Editor` | `UnityArchitect.Platforms.Unity.Input.Editor.InputActionIdPropertyDrawer` | method | public | `public override System.Single GetPropertyHeight(UnityEditor.SerializedProperty property, UnityEngine.GUIContent label)` | `Assets/UnityArchitect/Modules/Input/Editor/InputActionIdPropertyDrawer.cs` | `missing` |
| `api:3830b64d0a05caf339b95f55710fdf79479e74e091409b3ae123fd241f43a491` | `UnityArchitect.Platforms.Unity.Input.Editor` | `UnityArchitect.Platforms.Unity.Input.Editor.InputActionIdPropertyDrawer` | method | public | `public override System.Void OnGUI(UnityEngine.Rect position, UnityEditor.SerializedProperty property, UnityEngine.GUIContent label)` | `Assets/UnityArchitect/Modules/Input/Editor/InputActionIdPropertyDrawer.cs` | `missing` |
| `api:709ed756c56442a659eeb4fa72447782feb5a4c2891a49bfdcfd28637aa51224` | `UnityArchitect.Platforms.Unity.Input.Editor` | `UnityArchitect.Platforms.Unity.Input.Editor.InputActionIdPropertyDrawer` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Input.Editor.InputActionIdPropertyDrawer : UnityEditor.PropertyDrawer` | `Assets/UnityArchitect/Modules/Input/Editor/InputActionIdPropertyDrawer.cs` | `missing` |
| `api:3fde938272ba3f0344d179cba8d9666fee118518b344dc84689e21ca7ef55cf5` | `UnityArchitect.Platforms.Unity.Input.Editor` | `UnityArchitect.Platforms.Unity.Input.Editor.InputMapIdPropertyDrawer` | constructor | public | `public ctor()` | `Assets/UnityArchitect/Modules/Input/Editor/InputMapIdPropertyDrawer.cs` | `missing` |
| `api:b9618543b191e1118233a315ea388ea3b7fb2e8e42ddac387a2c32b5ff8d3176` | `UnityArchitect.Platforms.Unity.Input.Editor` | `UnityArchitect.Platforms.Unity.Input.Editor.InputMapIdPropertyDrawer` | method | public | `public override System.Single GetPropertyHeight(UnityEditor.SerializedProperty property, UnityEngine.GUIContent label)` | `Assets/UnityArchitect/Modules/Input/Editor/InputMapIdPropertyDrawer.cs` | `missing` |
| `api:7e9c7b454a762bf01bc0551e98ded60f58ac84532527c208f182c8ef38e68057` | `UnityArchitect.Platforms.Unity.Input.Editor` | `UnityArchitect.Platforms.Unity.Input.Editor.InputMapIdPropertyDrawer` | method | public | `public override System.Void OnGUI(UnityEngine.Rect position, UnityEditor.SerializedProperty property, UnityEngine.GUIContent label)` | `Assets/UnityArchitect/Modules/Input/Editor/InputMapIdPropertyDrawer.cs` | `missing` |
| `api:d2a3459e6ffaafec1032c6003e6f68b6f7b4008482158b0558e5c48a887f273a` | `UnityArchitect.Platforms.Unity.Input.Editor` | `UnityArchitect.Platforms.Unity.Input.Editor.InputMapIdPropertyDrawer` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Input.Editor.InputMapIdPropertyDrawer : UnityEditor.PropertyDrawer` | `Assets/UnityArchitect/Modules/Input/Editor/InputMapIdPropertyDrawer.cs` | `missing` |
| `api:32cfa4cf06f06eaad04f36e3a28f3baf4e9e746a645f331a0affae7d1637012f` | `UnityArchitect.Systems.Input` | `UnityArchitect.Systems.Input.IInputAction` | event | public | ` abstractevent System.Action Canceled { public add; public remove; }` | `Assets/UnityArchitect/Modules/Input/Runtime/Domain/IInputAction.cs` | `stale-reference-candidate` |
| `api:e292b5a49c0892e0b36cf281a85bf2784c63e273195b8aeabeb12b06510e4945` | `UnityArchitect.Systems.Input` | `UnityArchitect.Systems.Input.IInputAction` | event | public | ` abstractevent System.Action Performed { public add; public remove; }` | `Assets/UnityArchitect/Modules/Input/Runtime/Domain/IInputAction.cs` | `stale-reference-candidate` |
| `api:45be42f2e5913968622a0a7b858107de6e94f0ab3f340b9d09c621aa0d630ef2` | `UnityArchitect.Systems.Input` | `UnityArchitect.Systems.Input.IInputAction` | event | public | ` abstractevent System.Action Started { public add; public remove; }` | `Assets/UnityArchitect/Modules/Input/Runtime/Domain/IInputAction.cs` | `fresh-reference-candidate` |
| `api:c9a55f7859eec0e840fc1e7504e1face7091dee2bcd27bf9f70474c86d6a3a14` | `UnityArchitect.Systems.Input` | `UnityArchitect.Systems.Input.IInputAction` | property | public | ` abstractSystem.Boolean IsEnabled { public get; }` | `Assets/UnityArchitect/Modules/Input/Runtime/Domain/IInputAction.cs` | `fresh-reference-candidate` |
| `api:0247f1513be94f8cb9ccefc408822faf715d2b4d76529837738a8945926b0205` | `UnityArchitect.Systems.Input` | `UnityArchitect.Systems.Input.IInputAction` | property | public | ` abstractSystem.String Id { public get; }` | `Assets/UnityArchitect/Modules/Input/Runtime/Domain/IInputAction.cs` | `fresh-reference-candidate` |
| `api:4d077ac2768ec8f860c2faa55d9e3ade0a5f28a0655bc9afa905314cc4fd9506` | `UnityArchitect.Systems.Input` | `UnityArchitect.Systems.Input.IInputAction` | property | public | ` abstractUnityArchitect.Systems.Input.InputActionPhase Phase { public get; }` | `Assets/UnityArchitect/Modules/Input/Runtime/Domain/IInputAction.cs` | `passive-owning-contract-review` |
| `api:b1d173a568dd2a33cccc70ed6acb8a7b323acd3f48078f6a346bf709f876e40e` | `UnityArchitect.Systems.Input` | `UnityArchitect.Systems.Input.IInputAction` | type | public | `public abstract interface UnityArchitect.Systems.Input.IInputAction` | `Assets/UnityArchitect/Modules/Input/Runtime/Domain/IInputAction.cs` | `fresh-reference-candidate` |
| `api:fbbf205fb0a210cc596636f9d961156a69a872e31cd85acb8ac0d946e1774b22` | `UnityArchitect.Systems.Input` | `UnityArchitect.Systems.Input.IInputMap` | method | public | `public abstract System.Boolean ContainsAction(System.String actionId)` | `Assets/UnityArchitect/Modules/Input/Runtime/Domain/IInputMap.cs` | `fresh-reference-candidate` |
| `api:22d578ba194a2a75de1960b98a2ca84fadc9f36130d359bc5ea09d4f21cc77b4` | `UnityArchitect.Systems.Input` | `UnityArchitect.Systems.Input.IInputMap` | method | public | `public abstract System.Boolean TryGetAction(System.String actionId, out UnityArchitect.Systems.Input.IInputAction action)` | `Assets/UnityArchitect/Modules/Input/Runtime/Domain/IInputMap.cs` | `fresh-reference-candidate` |
| `api:f0b5d07b814ea3819e282e731cf69dfa839bbc256c366c09bf95857f5a815679` | `UnityArchitect.Systems.Input` | `UnityArchitect.Systems.Input.IInputMap` | method | public | `public abstract System.Boolean TryGetValueAction&lt;TValue&gt;(System.String actionId, out UnityArchitect.Systems.Input.IInputValueAction&lt;!!0&gt; action)` | `Assets/UnityArchitect/Modules/Input/Runtime/Domain/IInputMap.cs` | `fresh-reference-candidate` |
| `api:c316d97e615ffd1c720fc9d7513a036925fd846b5da97396da282c40f87e16c9` | `UnityArchitect.Systems.Input` | `UnityArchitect.Systems.Input.IInputMap` | method | public | `public abstract System.Void Disable()` | `Assets/UnityArchitect/Modules/Input/Runtime/Domain/IInputMap.cs` | `stale-reference-candidate` |
| `api:ea0c10269454e11db6c094268858e79ec87a1b78a8551ab8568e4db85a1d1f9b` | `UnityArchitect.Systems.Input` | `UnityArchitect.Systems.Input.IInputMap` | method | public | `public abstract System.Void Enable()` | `Assets/UnityArchitect/Modules/Input/Runtime/Domain/IInputMap.cs` | `stale-reference-candidate` |
| `api:390f28799b01fb06a673da8482d37ec484be4df85b809fd0fcf0de0b1e9b666c` | `UnityArchitect.Systems.Input` | `UnityArchitect.Systems.Input.IInputMap` | method | public | `public abstract UnityArchitect.Systems.Input.IInputAction GetAction(System.String actionId)` | `Assets/UnityArchitect/Modules/Input/Runtime/Domain/IInputMap.cs` | `stale-reference-candidate` |
| `api:86f0c3ef12be757cc44a02594bcbf21ccb7d64f821c5a0ec18d43b84fd2220a7` | `UnityArchitect.Systems.Input` | `UnityArchitect.Systems.Input.IInputMap` | method | public | `public abstract UnityArchitect.Systems.Input.IInputValueAction&lt;!!0&gt; GetValueAction&lt;TValue&gt;(System.String actionId)` | `Assets/UnityArchitect/Modules/Input/Runtime/Domain/IInputMap.cs` | `fresh-reference-candidate` |
| `api:3786a4f60e24106dfab8693d20542c31ad09c4fc5f365d2adbc92d9b37553a53` | `UnityArchitect.Systems.Input` | `UnityArchitect.Systems.Input.IInputMap` | property | public | ` abstractSystem.Boolean IsEnabled { public get; }` | `Assets/UnityArchitect/Modules/Input/Runtime/Domain/IInputMap.cs` | `fresh-reference-candidate` |
| `api:e69c13786a3cc3cfc6f67fa4167492b1c5fafa52531c04e5ab1cec10471dabb1` | `UnityArchitect.Systems.Input` | `UnityArchitect.Systems.Input.IInputMap` | property | public | ` abstractSystem.Collections.Generic.IReadOnlyList&lt;UnityArchitect.Systems.Input.IInputAction&gt; Actions { public get; }` | `Assets/UnityArchitect/Modules/Input/Runtime/Domain/IInputMap.cs` | `passive-owning-contract-review` |
| `api:d238942f3239e44252d0adc1eeccba3cb0b99ea50bf7512cae7a2a41fdb74531` | `UnityArchitect.Systems.Input` | `UnityArchitect.Systems.Input.IInputMap` | property | public | ` abstractSystem.String Id { public get; }` | `Assets/UnityArchitect/Modules/Input/Runtime/Domain/IInputMap.cs` | `fresh-reference-candidate` |
| `api:0f483a0f82414fd19fa2560d5d26ef8a06ab51e61f97361337466d43fd3f337c` | `UnityArchitect.Systems.Input` | `UnityArchitect.Systems.Input.IInputMap` | type | public | `public abstract interface UnityArchitect.Systems.Input.IInputMap` | `Assets/UnityArchitect/Modules/Input/Runtime/Domain/IInputMap.cs` | `fresh-reference-candidate` |
| `api:e2cfdfb52cb0d12d3129daca337a1526ea1bed738753344a60681730e97bd06c` | `UnityArchitect.Systems.Input` | `UnityArchitect.Systems.Input.IInputMapHandle` | property | public | ` abstractSystem.Boolean IsActive { public get; }` | `Assets/UnityArchitect/Modules/Input/Runtime/Domain/IInputMapHandle.cs` | `fresh-reference-candidate` |
| `api:5e1d815813620566926d9481b2a7126af367055515720bbcc40cfba286efa520` | `UnityArchitect.Systems.Input` | `UnityArchitect.Systems.Input.IInputMapHandle` | property | public | ` abstractSystem.String MapId { public get; }` | `Assets/UnityArchitect/Modules/Input/Runtime/Domain/IInputMapHandle.cs` | `passive-owning-contract-review` |
| `api:0f59e07c18118a46f6de1e24eeead5fa87ee38c6ebf41c8230bed3069a7c7879` | `UnityArchitect.Systems.Input` | `UnityArchitect.Systems.Input.IInputMapHandle` | type | public | `public abstract interface UnityArchitect.Systems.Input.IInputMapHandle : System.IDisposable` | `Assets/UnityArchitect/Modules/Input/Runtime/Domain/IInputMapHandle.cs` | `fresh-reference-candidate` |
| `api:d4b55a884cb8a76d3b84b51400fabf7d997d711ddfee6a86ed5b6bfd32fc46cf` | `UnityArchitect.Systems.Input` | `UnityArchitect.Systems.Input.IInputService` | method | public | `public abstract System.Boolean ContainsMap(System.String mapId)` | `Assets/UnityArchitect/Modules/Input/Runtime/Domain/IInputService.cs` | `fresh-reference-candidate` |
| `api:81ce749c31f439435854470c40c57a3a016bf38aee8a17e7391c4297ec0b1ab1` | `UnityArchitect.Systems.Input` | `UnityArchitect.Systems.Input.IInputService` | method | public | `public abstract System.Boolean TryGetMap(System.String mapId, out UnityArchitect.Systems.Input.IInputMap map)` | `Assets/UnityArchitect/Modules/Input/Runtime/Domain/IInputService.cs` | `fresh-reference-candidate` |
| `api:228ba0c392321c304699c694ec8b4e986675fc14dab3691589298dfdf2c3fa09` | `UnityArchitect.Systems.Input` | `UnityArchitect.Systems.Input.IInputService` | method | public | `public abstract System.Void DisableAll()` | `Assets/UnityArchitect/Modules/Input/Runtime/Domain/IInputService.cs` | `fresh-reference-candidate` |
| `api:98b1488ff71f9d016234b349942fd0d414eb47eb855410a39e74d0550bd5a73f` | `UnityArchitect.Systems.Input` | `UnityArchitect.Systems.Input.IInputService` | method | public | `public abstract System.Void DisableMap(System.String mapId)` | `Assets/UnityArchitect/Modules/Input/Runtime/Domain/IInputService.cs` | `fresh-reference-candidate` |
| `api:cc0ecbca5e3d8f86a2aed715a50cc7f9a9d32e0cbc0704c1637f4f53b1fd0c8a` | `UnityArchitect.Systems.Input` | `UnityArchitect.Systems.Input.IInputService` | method | public | `public abstract System.Void EnableMap(System.String mapId)` | `Assets/UnityArchitect/Modules/Input/Runtime/Domain/IInputService.cs` | `fresh-reference-candidate` |
| `api:aea0071cc3e14d083a9159327a74f8e01771e861f8ef2f895f78cce978a7bddb` | `UnityArchitect.Systems.Input` | `UnityArchitect.Systems.Input.IInputService` | method | public | `public abstract UnityArchitect.Systems.Input.IInputMap GetMap(System.String mapId)` | `Assets/UnityArchitect/Modules/Input/Runtime/Domain/IInputService.cs` | `fresh-reference-candidate` |
| `api:fc3ceea9a3275f93277b8ad9323b54a8a80fc12ba01698acc45165527e9b6f4f` | `UnityArchitect.Systems.Input` | `UnityArchitect.Systems.Input.IInputService` | method | public | `public abstract UnityArchitect.Systems.Input.IInputMapHandle AcquireMap(System.String mapId)` | `Assets/UnityArchitect/Modules/Input/Runtime/Domain/IInputService.cs` | `fresh-reference-candidate` |
| `api:165443390bd5d2909c64fe222e246497e6b8a046c71fd8944c3f62ff2c65fa6c` | `UnityArchitect.Systems.Input` | `UnityArchitect.Systems.Input.IInputService` | method | public | `public abstract UnityArchitect.Systems.Input.IInputSuspensionHandle AcquireSuspension()` | `Assets/UnityArchitect/Modules/Input/Runtime/Domain/IInputService.cs` | `fresh-reference-candidate` |
| `api:5f59b599f38564f391b40ef1d7c4889047be272705c099aed39e0fd8416a6bf0` | `UnityArchitect.Systems.Input` | `UnityArchitect.Systems.Input.IInputService` | property | public | ` abstractSystem.Boolean IsSuspended { public get; }` | `Assets/UnityArchitect/Modules/Input/Runtime/Domain/IInputService.cs` | `fresh-reference-candidate` |
| `api:065f2ddc3f31cf99ce7f1da306425127584b27020574be09de386be0f241f159` | `UnityArchitect.Systems.Input` | `UnityArchitect.Systems.Input.IInputService` | property | public | ` abstractSystem.Collections.Generic.IReadOnlyList&lt;UnityArchitect.Systems.Input.IInputMap&gt; Maps { public get; }` | `Assets/UnityArchitect/Modules/Input/Runtime/Domain/IInputService.cs` | `fresh-reference-candidate` |
| `api:d0eea70e06b84730f023732063dfc9db58ca835abd3a7f78702e05e9dcf767d0` | `UnityArchitect.Systems.Input` | `UnityArchitect.Systems.Input.IInputService` | type | public | `public abstract interface UnityArchitect.Systems.Input.IInputService` | `Assets/UnityArchitect/Modules/Input/Runtime/Domain/IInputService.cs` | `fresh-reference-candidate` |
| `api:49f4ca4f8653cf38e380750ec3d13e3374974a78ae0881dac22db4bd22354f70` | `UnityArchitect.Systems.Input` | `UnityArchitect.Systems.Input.IInputSource` | property | public | ` abstractSystem.Collections.Generic.IReadOnlyList&lt;UnityArchitect.Systems.Input.IInputMap&gt; Maps { public get; }` | `Assets/UnityArchitect/Modules/Input/Runtime/Domain/IInputSource.cs` | `fresh-reference-candidate` |
| `api:ff065d32efbe6082293d31c4e30aed4f5df7bd6cfc426af00310ef15154bc932` | `UnityArchitect.Systems.Input` | `UnityArchitect.Systems.Input.IInputSource` | type | public | `public abstract interface UnityArchitect.Systems.Input.IInputSource` | `Assets/UnityArchitect/Modules/Input/Runtime/Domain/IInputSource.cs` | `fresh-reference-candidate` |
| `api:7375b6a11ea0c1bea3eb51201d28d856e54f0f2a34ea9ac02b014e07dd3c0a29` | `UnityArchitect.Systems.Input` | `UnityArchitect.Systems.Input.IInputSuspensionHandle` | property | public | ` abstractSystem.Boolean IsActive { public get; }` | `Assets/UnityArchitect/Modules/Input/Runtime/Domain/IInputSuspensionHandle.cs` | `fresh-reference-candidate` |
| `api:7d5135efa3e7d050b8107931d9efe0b5c6cfa9e74806803673955ef729caec55` | `UnityArchitect.Systems.Input` | `UnityArchitect.Systems.Input.IInputSuspensionHandle` | type | public | `public abstract interface UnityArchitect.Systems.Input.IInputSuspensionHandle : System.IDisposable` | `Assets/UnityArchitect/Modules/Input/Runtime/Domain/IInputSuspensionHandle.cs` | `fresh-reference-candidate` |
| `api:fdb2ed84ea04dee7449c2c0874db450d29e5bc8c1b840eb5cdfe7fa6bb93b3e8` | `UnityArchitect.Systems.Input` | `UnityArchitect.Systems.Input.IInputValueAction`1` | event | public | ` abstractevent System.Action&lt;!0&gt; ValueChanged { public add; public remove; }` | `` | `fresh-reference-candidate` |
| `api:45c4a4a5a1ccbbc6e518fe7ed7d45164ba4f0a779d92a8b27bda80a4e60cea71` | `UnityArchitect.Systems.Input` | `UnityArchitect.Systems.Input.IInputValueAction`1` | property | public | ` abstract!0 Value { public get; }` | `` | `stale-reference-candidate` |
| `api:480b8bdbdc4e4e946fff9918d0e99e0249a07a695ce217d7c7319b8dc1fc6885` | `UnityArchitect.Systems.Input` | `UnityArchitect.Systems.Input.IInputValueAction`1` | type | public | `public abstract interface UnityArchitect.Systems.Input.IInputValueAction`1 : UnityArchitect.Systems.Input.IInputAction` | `` | `fresh-reference-candidate` |
| `api:571aee3a19d80a9534a01643df51863f81df78b92e1f6734f983ad9eb44f3c57` | `UnityArchitect.Systems.Input` | `UnityArchitect.Systems.Input.InputActionPhase` | enum-value | public | `public static const UnityArchitect.Systems.Input.InputActionPhase Canceled = 4` | `` | `stale-passive-owning-contract-review` |
| `api:c06549c0d5783dc3c0ed15beafc50f2c2f9e84e466289a149fe46548a13a6fd9` | `UnityArchitect.Systems.Input` | `UnityArchitect.Systems.Input.InputActionPhase` | enum-value | public | `public static const UnityArchitect.Systems.Input.InputActionPhase Disabled = 0` | `` | `stale-passive-owning-contract-review` |
| `api:d7d10229d4ac2be35b7cdbadae0824c19079546c8457056025dfe8b7c92d6452` | `UnityArchitect.Systems.Input` | `UnityArchitect.Systems.Input.InputActionPhase` | enum-value | public | `public static const UnityArchitect.Systems.Input.InputActionPhase Performed = 3` | `` | `stale-passive-owning-contract-review` |
| `api:cc397f98f8f76af43f52c6ee8f051e1dd023915a63933d40ad1153334ae4d651` | `UnityArchitect.Systems.Input` | `UnityArchitect.Systems.Input.InputActionPhase` | enum-value | public | `public static const UnityArchitect.Systems.Input.InputActionPhase Started = 2` | `` | `stale-passive-owning-contract-review` |
| `api:eccd8adf54a2d2cdc16867d1deda893eb1e6e3e49fdcd663143bc545eec19b14` | `UnityArchitect.Systems.Input` | `UnityArchitect.Systems.Input.InputActionPhase` | enum-value | public | `public static const UnityArchitect.Systems.Input.InputActionPhase Waiting = 1` | `` | `stale-passive-owning-contract-review` |
| `api:51c99272dccf9aeddb0c7b31252d88d421087b761a05300a5701730e85792a19` | `UnityArchitect.Systems.Input` | `UnityArchitect.Systems.Input.InputActionPhase` | type | public | `public sealed enum UnityArchitect.Systems.Input.InputActionPhase` | `` | `stale-reference-candidate` |
| `api:8d7b02896eb7a25b05f6ea5a53ab36cdf40aa321202aef055c715c9929cf2c7a` | `UnityArchitect.Systems.Input` | `UnityArchitect.Systems.Input.InputModule` | constructor | public | `public ctor()` | `Assets/UnityArchitect/Modules/Input/Runtime/Domain/InputModule.cs` | `fresh-reference-candidate` |
| `api:5cb918da231f6abb322895ce187f64077c7671cdacfb37114fdbc4327b751090` | `UnityArchitect.Systems.Input` | `UnityArchitect.Systems.Input.InputModule` | method | public | `public sealed override System.Void ConfigureServices(UnityArchitect.Core.DependencyInjection.ServiceCollection services)` | `Assets/UnityArchitect/Modules/Input/Runtime/Domain/InputModule.cs` | `missing` |
| `api:1a38a3d2e8b2f448d35660352229955416947c117a4a6bc8354f922cb03e3f1e` | `UnityArchitect.Systems.Input` | `UnityArchitect.Systems.Input.InputModule` | property | public | ` sealed overrideSystem.Collections.Generic.IReadOnlyList&lt;System.Type&gt; Dependencies { public get; }` | `Assets/UnityArchitect/Modules/Input/Runtime/Domain/InputModule.cs` | `passive-owning-contract-review` |
| `api:66039f460d5464a75410f046e475b47b0f49f7c75bbc41ae50604d48ec5059d1` | `UnityArchitect.Systems.Input` | `UnityArchitect.Systems.Input.InputModule` | type | public | `public sealed class UnityArchitect.Systems.Input.InputModule : UnityArchitect.Core.Modules.IModule` | `Assets/UnityArchitect/Modules/Input/Runtime/Domain/InputModule.cs` | `fresh-reference-candidate` |

## Deferred work

Promote individual APIs or this module only after the canonical coverage ledger records the owning contract and current evidence. Provider/device boundaries and missing candidates remain explicit; this generated file never changes those semantic decisions.
