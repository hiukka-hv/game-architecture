---
document_id: "UA-MODULE-DIAGNOSTICS"
title: "Diagnostics"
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
  - "Assets/UnityArchitect/Modules/Diagnostics/README.md"
---
# Diagnostics

Diagnostics supplies the Unity runtime host for the engine-independent debug page contracts in `UnityArchitect.Core.Diagnostics`. Projects own their page providers and register only recurring workflows that are useful during development or on-device QA.

## Evidence classification

- Curated ledger status: **Evidence Mapping**.
- Inventory campaign: `6`.
- Public types: **5**.
- Public API entries: **38**.
- API inventory proves surface identity only. Candidate references below are navigation evidence, not behavioral verification.
- Canonical operational guide: [Assets/UnityArchitect/Modules/Diagnostics/README.md](../../../Assets/UnityArchitect/Modules/Diagnostics/README.md).
- Coverage ledger: [module-public-api-coverage-ledger.md](../../../.agents/knowledge/module-public-api-coverage-ledger.md).

## Runtime composition records

No `IModule` composition record is attributed to this owner in the manifest. This can be valid for a Game-owned shell or a contract-only surface.

## Assemblies and dependency boundary

| Assembly | Owner kind | Source mode | Types | APIs |
|---|---|---|---:|---:|
| `UnityArchitect.Platforms.Unity.Diagnostics` | module | compiled-metadata | 5 | 38 |

Internal assembly references outside this owner:

- `UnityArchitect.Core`
- `UnityArchitect.Platforms.Unity.Bootstrap`

## Source and package adoption

Project-authored source boundaries observed in the inventory:

- `Assets/UnityArchitect/Modules/Diagnostics/Runtime`

No standalone package specification is currently mapped to this owner.

## Validation and lifecycle review boundary

| Candidate class | Count | Meaning |
|---|---:|---|
| `fresh-reference-candidate` | 21 | Fresh reference candidate |
| `missing` | 5 | No compiled-reference candidate |
| `passive-owning-contract-review` | 12 | Owning-contract review candidate |
| `provider-pending` | 0 | Provider/device review pending |
| `stale-reference-candidate` | 0 | Stale reference candidate |

Lifecycle-related types found by name (review candidates, not proof):

- `UnityArchitect.Platforms.Unity.Diagnostics.DiagnosticsUiConfig`
- `UnityArchitect.Platforms.Unity.Diagnostics.UnityRuntimeDebugHost`
- `UnityArchitect.Platforms.Unity.Diagnostics.UnityRuntimeLogBuffer`

## Public API inventory

Each `api:<sha256>` value is a stable inventory identifier. Readiness is only a pointer to possible evidence.

| Stable API ID | Assembly | Declaring type | Kind | Visibility | Signature | Source | Readiness |
|---|---|---|---|---|---|---|---|
| `api:02c5c2993da331784e71e44eceea1d106826a0a73812c9753d8ca01a5ef2b0e0` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.DiagnosticsUiConfig` | constructor | public | `public ctor()` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/DiagnosticsUiConfig.cs` | `missing` |
| `api:29d28ab2756008edc762ff9aaabd5e50239d08c158e17c0dd66eb0f4698526d0` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.DiagnosticsUiConfig` | method | public | `public System.Void Validate()` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/DiagnosticsUiConfig.cs` | `fresh-reference-candidate` |
| `api:3766c76b2a5956e3cc55073adf6ea54f6c935b66f20642c5482205895f8416f5` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.DiagnosticsUiConfig` | property | public | `System.Boolean ShowPerformanceSummary { public get; }` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/DiagnosticsUiConfig.cs` | `passive-owning-contract-review` |
| `api:efcda4df0fd6833e6b3c482a045e803d3b28941b6c7239a5cb016141c22779e2` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.DiagnosticsUiConfig` | property | public | `System.Boolean StartOpen { public get; }` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/DiagnosticsUiConfig.cs` | `passive-owning-contract-review` |
| `api:2c83d59c31a376a0cc0051d5f34549ef2e497ad0c178403495800f53708b6bce` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.DiagnosticsUiConfig` | property | public | `System.Int32 FpsFontSize { public get; }` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/DiagnosticsUiConfig.cs` | `passive-owning-contract-review` |
| `api:eda7728a31f8649102bf5599cc3e94d0b88c30caceb12a11931eb7980540ad7b` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.DiagnosticsUiConfig` | property | public | `System.Single DestructiveConfirmationSeconds { public get; }` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/DiagnosticsUiConfig.cs` | `fresh-reference-candidate` |
| `api:6521610296bfaa1b839d57c693814b133ea913f4a0fefb749da9e907b86d1a4d` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.DiagnosticsUiConfig` | property | public | `System.Single ReferenceShortEdge { public get; }` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/DiagnosticsUiConfig.cs` | `passive-owning-contract-review` |
| `api:a2381d02520af05faef3e8377df41a8c1047061e615d0713c1d5f4c15795837f` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.DiagnosticsUiConfig` | property | public | `System.Single RefreshInterval { public get; }` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/DiagnosticsUiConfig.cs` | `passive-owning-contract-review` |
| `api:d7cb9d0788cc698524aadfe2306be2cdec0180e613cb9ae4cf3cc37aba456bdd` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.DiagnosticsUiConfig` | property | public | `System.Single UiScale { public get; }` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/DiagnosticsUiConfig.cs` | `passive-owning-contract-review` |
| `api:490150cd33adcdd108b7071883b70fb0d0184555692620735ba20ac1c27058e7` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.DiagnosticsUiConfig` | property | public | `UnityArchitect.Platforms.Unity.Diagnostics.RuntimeDebugCorner FpsCorner { public get; }` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/DiagnosticsUiConfig.cs` | `passive-owning-contract-review` |
| `api:252f60bdd67a29d162fa6e55b0413646e410675af7566755c65d0c00ff61abe4` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.DiagnosticsUiConfig` | property | public | `UnityEngine.Vector2 FpsOffset { public get; }` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/DiagnosticsUiConfig.cs` | `passive-owning-contract-review` |
| `api:b09d410a6f47ce2673080157803fc0705e50931d8da1925d9f7e715a8d126e37` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.DiagnosticsUiConfig` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Diagnostics.DiagnosticsUiConfig : UnityEngine.ScriptableObject` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/DiagnosticsUiConfig.cs` | `fresh-reference-candidate` |
| `api:c7b2f4b2db25ef68f5567af29fa46d5e92baa5e9908257f4c9e8d6a1ff391389` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.RuntimeDebugCorner` | enum-value | public | `public static const UnityArchitect.Platforms.Unity.Diagnostics.RuntimeDebugCorner BottomLeft = 2` | `` | `passive-owning-contract-review` |
| `api:756ca4c2d0d18be2ebdc3a9f6cdff2a14845886b1dfa1462e3ebd98cac357ee2` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.RuntimeDebugCorner` | enum-value | public | `public static const UnityArchitect.Platforms.Unity.Diagnostics.RuntimeDebugCorner BottomRight = 3` | `` | `passive-owning-contract-review` |
| `api:7ae558ccd42ceeba6b284c9c73bce3a53cb2fa743016f5efd33250d50bd95a40` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.RuntimeDebugCorner` | enum-value | public | `public static const UnityArchitect.Platforms.Unity.Diagnostics.RuntimeDebugCorner TopLeft = 0` | `` | `passive-owning-contract-review` |
| `api:ad97556b801936269a6b9c865a375cc3d80dd95896269d660051f27ca81c1af5` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.RuntimeDebugCorner` | enum-value | public | `public static const UnityArchitect.Platforms.Unity.Diagnostics.RuntimeDebugCorner TopRight = 1` | `` | `passive-owning-contract-review` |
| `api:93407f7c9bb558e12f42db1effac2b8165412a9d771392683ccdc65064ae101c` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.RuntimeDebugCorner` | type | public | `public sealed enum UnityArchitect.Platforms.Unity.Diagnostics.RuntimeDebugCorner` | `` | `fresh-reference-candidate` |
| `api:ec740e3c5f4347bf29eac13f14d3b0eb5722fadd64a4c1698384eb240e5c614a` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.UnityRuntimeDebugHost` | constructor | public | `public ctor()` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/UnityRuntimeDebugHost.cs` | `missing` |
| `api:40888bf0a0a2ad90b51ce1fd41207f1ff4ea45bcbe4ced674cfc32ef149ca5f1` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.UnityRuntimeDebugHost` | method | public | `public System.Void Configure(UnityArchitect.Platforms.Unity.Diagnostics.DiagnosticsUiConfig config, System.Boolean isAllowed)` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/UnityRuntimeDebugHost.cs` | `fresh-reference-candidate` |
| `api:354d22369e376b37ccbe2358c63726b7d791557c02a222e33142386cfb9aad41` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.UnityRuntimeDebugHost` | method | public | `public System.Void ConfigureLogShortcut(UnityArchitect.Platforms.Unity.Diagnostics.UnityRuntimeLogBuffer logs, System.String pageId, System.Action showErrors)` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/UnityRuntimeDebugHost.cs` | `fresh-reference-candidate` |
| `api:3e686aef0f851d4c93d3af7e78e9efa349522fd8c748692365a72eb6e51be944` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.UnityRuntimeDebugHost` | method | public | `public sealed override System.Threading.Tasks.Task ShutdownAsync(System.Threading.CancellationToken cancellationToken)` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/UnityRuntimeDebugHost.cs` | `fresh-reference-candidate` |
| `api:6e67bd89a13b1acfb508cc90fe77664306a00b225fdcd9655a642184c45a43e5` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.UnityRuntimeDebugHost` | method | public | `public sealed override System.Void Initialize(System.IServiceProvider serviceProvider)` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/UnityRuntimeDebugHost.cs` | `fresh-reference-candidate` |
| `api:d62716cacc86bb869ed5734516766f8f6ad3737857eed288a808e333c1500266` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.UnityRuntimeDebugHost` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Diagnostics.UnityRuntimeDebugHost : UnityEngine.MonoBehaviour, UnityArchitect.Core.Application.IApplicationShutdownHandler, UnityArchitect.Platforms.Unity.Bootstrap.IUnityApplicationConsumer` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/UnityRuntimeDebugHost.cs` | `fresh-reference-candidate` |
| `api:e2674809a884fe8490e93636737a78a026685dff835d3b92574f7964190fd881` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.UnityRuntimeLogBuffer` | constructor | public | `public ctor()` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/UnityRuntimeLogBuffer.cs` | `missing` |
| `api:b8bc970b5cc6b6672faa2e3ab7ddb4afb7e269bd7c5a5f4c5d53e18735022010` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.UnityRuntimeLogBuffer` | method | public | `public System.String[] Read()` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/UnityRuntimeLogBuffer.cs` | `fresh-reference-candidate` |
| `api:c903a413c21465c9772ae8125c6ddfc822778c996e195422a006815424f847f8` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.UnityRuntimeLogBuffer` | method | public | `public System.Void Clear()` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/UnityRuntimeLogBuffer.cs` | `fresh-reference-candidate` |
| `api:1ecdd205db158f65e89a301c363b55774566a8e31a1c4f8526345e625d8194f5` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.UnityRuntimeLogBuffer` | method | public | `public System.Void StopCapture()` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/UnityRuntimeLogBuffer.cs` | `missing` |
| `api:a7d2da98efe43ea72e5510218fee1da4e75b7643a3e565121deb9557d219a360` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.UnityRuntimeLogBuffer` | method | public | `public UnityArchitect.Platforms.Unity.Diagnostics.UnityRuntimeLogEntry[] ReadEntries()` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/UnityRuntimeLogBuffer.cs` | `fresh-reference-candidate` |
| `api:689476ada2dc4b0ecf28e77edd142c9d49b908b5c7d7be0fb82eb01862b3ba72` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.UnityRuntimeLogBuffer` | property | public | `System.Int64 ErrorCount { public get; }` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/UnityRuntimeLogBuffer.cs` | `fresh-reference-candidate` |
| `api:fcdff71cea71e352dc185f5080b0e1bb7c062051f362c1563ab44cdbee195dcb` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.UnityRuntimeLogBuffer` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Diagnostics.UnityRuntimeLogBuffer : UnityEngine.MonoBehaviour` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/UnityRuntimeLogBuffer.cs` | `fresh-reference-candidate` |
| `api:6ab775657f4fb38a9d64e9c06a66c0fd51de20b114a3018ea3c67f878fc2afde` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.UnityRuntimeLogEntry` | constructor | public | `public ctor(System.DateTimeOffset time, UnityEngine.LogType type, System.String message, System.String stackTrace)` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/UnityRuntimeLogEntry.cs` | `missing` |
| `api:027e8a57a6bf4fef2ccd9c78e513732797867662e44b653ee60c0c5e265f8fc1` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.UnityRuntimeLogEntry` | property | public | `System.DateTimeOffset Time { public get; }` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/UnityRuntimeLogEntry.cs` | `fresh-reference-candidate` |
| `api:2d3ad2730ff5abf7925bfd02ea6566d8ac803394fe1d16e2140468b8c904f789` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.UnityRuntimeLogEntry` | property | public | `System.String Message { public get; }` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/UnityRuntimeLogEntry.cs` | `fresh-reference-candidate` |
| `api:1788cab75e43ad2f741b060a779702b188d00e657aed77ec8747b57b5fccdbd2` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.UnityRuntimeLogEntry` | property | public | `System.String StackTrace { public get; }` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/UnityRuntimeLogEntry.cs` | `fresh-reference-candidate` |
| `api:0b30006b813f917e5349666234a34552be238fb8d343a5c2094326d20a83d825` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.UnityRuntimeLogEntry` | property | public | `System.String Text { public get; }` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/UnityRuntimeLogEntry.cs` | `fresh-reference-candidate` |
| `api:308d12beb509328760ae67e4df04e0a78c2f069e23d4630643f7be35adb420d0` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.UnityRuntimeLogEntry` | property | public | `UnityArchitect.Core.Diagnostics.DebugSeverity Severity { public get; }` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/UnityRuntimeLogEntry.cs` | `fresh-reference-candidate` |
| `api:c7424251fc2b2f55af593a98a7871d784f7c6973ac852d5274240222b1edf75b` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.UnityRuntimeLogEntry` | property | public | `UnityEngine.LogType Type { public get; }` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/UnityRuntimeLogEntry.cs` | `fresh-reference-candidate` |
| `api:e88a90c2568280e70012682f8b293364ccfd7509bcdc93712d4a951a92e790f4` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.UnityRuntimeLogEntry` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Diagnostics.UnityRuntimeLogEntry` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/UnityRuntimeLogEntry.cs` | `fresh-reference-candidate` |

## Deferred work

Promote individual APIs or this module only after the canonical coverage ledger records the owning contract and current evidence. Provider/device boundaries and missing candidates remain explicit; this generated file never changes those semantic decisions.
