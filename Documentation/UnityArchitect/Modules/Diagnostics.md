---
document_id: "UA-MODULE-DIAGNOSTICS"
title: "Diagnostics"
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
  - "Assets/UnityArchitect/Modules/Diagnostics/README.md"
---
# Diagnostics

Diagnostics supplies the Unity runtime host for the engine-independent debug page contracts in `UnityArchitect.Core.Diagnostics`. Projects own their page providers and register only recurring workflows that are useful during development or on-device QA.

## Evidence classification

- Curated ledger status: **Evidence Mapping**.
- Inventory campaign: `6`.
- Public types: **5**.
- Public API entries: **35**.
- API inventory proves surface identity only. Candidate references below are navigation evidence, not behavioral verification.
- Canonical operational guide: [Assets/UnityArchitect/Modules/Diagnostics/README.md](../../../Assets/UnityArchitect/Modules/Diagnostics/README.md).
- Coverage ledger: [module-public-api-coverage-ledger.md](../../../.agents/knowledge/module-public-api-coverage-ledger.md).

## Runtime composition records

No `IModule` composition record is attributed to this owner in the manifest. This can be valid for a Game-owned shell or a contract-only surface.

## Assemblies and dependency boundary

| Assembly | Owner kind | Source mode | Types | APIs |
|---|---|---|---:|---:|
| `UnityArchitect.Platforms.Unity.Diagnostics` | module | source-fallback | 5 | 35 |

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
| `fresh-reference-candidate` | 0 | Fresh reference candidate |
| `missing` | 0 | No compiled-reference candidate |
| `passive-owning-contract-review` | 0 | Owning-contract review candidate |
| `provider-pending` | 35 | Provider/device review pending |
| `stale-reference-candidate` | 0 | Stale reference candidate |

Lifecycle-related types found by name (review candidates, not proof):

- `UnityArchitect.Platforms.Unity.Diagnostics.DiagnosticsUiConfig`
- `UnityArchitect.Platforms.Unity.Diagnostics.UnityRuntimeDebugHost`
- `UnityArchitect.Platforms.Unity.Diagnostics.UnityRuntimeLogBuffer`

## Public API inventory

Each `api:<sha256>` value is a stable inventory identifier. Readiness is only a pointer to possible evidence.

| Stable API ID | Assembly | Declaring type | Kind | Visibility | Signature | Source | Readiness |
|---|---|---|---|---|---|---|---|
| `api:dfdeec9f83fcf837e860892a4264d6d4411ba818158fc73e2d8842e196137341` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.DiagnosticsUiConfig` | method | public | `public void Validate()` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/DiagnosticsUiConfig.cs` | `provider-pending` |
| `api:6241db4c7053909daad7f94d90e0f4d915e10266602e61034c58dea0bdd545a2` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.DiagnosticsUiConfig` | property | public | `public RuntimeDebugCorner FpsCorner { get; }` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/DiagnosticsUiConfig.cs` | `provider-pending` |
| `api:49c190200ac0192e5f6118cdc96ea5099e1b22a9b0f5186377bd47174dbdcbb1` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.DiagnosticsUiConfig` | property | public | `public Vector2 FpsOffset { get; }` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/DiagnosticsUiConfig.cs` | `provider-pending` |
| `api:b1d99afc0a3dad9e688f9183a32862062783a4f7e1440484928bc345c01fa6d3` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.DiagnosticsUiConfig` | property | public | `public bool ShowPerformanceSummary { get; }` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/DiagnosticsUiConfig.cs` | `provider-pending` |
| `api:415e30fb13c6e0044ec394294a8ceaaa79d100afb7220d5cc7ce042bd5092c08` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.DiagnosticsUiConfig` | property | public | `public bool StartOpen { get; }` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/DiagnosticsUiConfig.cs` | `provider-pending` |
| `api:392c803f2ef7c16a1deed2ba5ee9a7b776771ee52cc066fa9f9b9fc707413145` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.DiagnosticsUiConfig` | property | public | `public float DestructiveConfirmationSeconds { get; }` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/DiagnosticsUiConfig.cs` | `provider-pending` |
| `api:23c7e7f077c2e742790711b5f9b1dbe95dac3af220534b8bab0501bb2340f418` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.DiagnosticsUiConfig` | property | public | `public float ReferenceShortEdge { get; }` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/DiagnosticsUiConfig.cs` | `provider-pending` |
| `api:205a9aa928501f9f85d296c23f9055ebc54f9c8d0d37478255485509fa96c060` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.DiagnosticsUiConfig` | property | public | `public float RefreshInterval { get; }` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/DiagnosticsUiConfig.cs` | `provider-pending` |
| `api:635fefed3bd2cc9bfd09575ac47941ab497d906988f0a4b9877a01969eea5be7` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.DiagnosticsUiConfig` | property | public | `public float UiScale { get; }` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/DiagnosticsUiConfig.cs` | `provider-pending` |
| `api:8142daf16720f273c0f010099f5bbc546beea35401428093c215f1d3b249eab9` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.DiagnosticsUiConfig` | property | public | `public int FpsFontSize { get; }` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/DiagnosticsUiConfig.cs` | `provider-pending` |
| `api:080fb4848645f3d06b76e3cf43da596b47b10578378dfd0bac52ae6975321e26` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.DiagnosticsUiConfig` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Diagnostics.DiagnosticsUiConfig : ScriptableObject` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/DiagnosticsUiConfig.cs` | `provider-pending` |
| `api:2faa3216bd8d183cf2fbcf983658f0797c4765c891de477f2e57d6f4c202965e` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.RuntimeDebugCorner` | enum-value | public | `public BottomLeft` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/RuntimeDebugCorner.cs` | `provider-pending` |
| `api:9109b4b4c5b414222f4af2aed6774237300566ffb0775fe71464fedd019fbde5` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.RuntimeDebugCorner` | enum-value | public | `public BottomRight` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/RuntimeDebugCorner.cs` | `provider-pending` |
| `api:6ffcb2cb9b99568d715eebd8bc548bb574a046f51be7a5f715e7b4ce98d0f2eb` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.RuntimeDebugCorner` | enum-value | public | `public TopLeft` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/RuntimeDebugCorner.cs` | `provider-pending` |
| `api:40b8a2bf916e8dfa6650d33f07f628d7f5ff0effd8d6cec19520627699fd3eaa` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.RuntimeDebugCorner` | enum-value | public | `public TopRight` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/RuntimeDebugCorner.cs` | `provider-pending` |
| `api:4b7f9abaa05155d7d9282d6ea2c7ea705d224007926e005e1ea94c7f60074400` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.RuntimeDebugCorner` | type | public | `public enum UnityArchitect.Platforms.Unity.Diagnostics.RuntimeDebugCorner` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/RuntimeDebugCorner.cs` | `provider-pending` |
| `api:7d81793d5db7f680836633118aa910c9bb0f259bc42959f95bd4b4314b509b52` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.UnityRuntimeDebugHost` | method | public | `public Task ShutdownAsync(CancellationToken cancellationToken)` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/UnityRuntimeDebugHost.cs` | `provider-pending` |
| `api:4c39095011fc6c5df78431e0f7d772eaa41b8475243919a7742bb04f7713d58e` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.UnityRuntimeDebugHost` | method | public | `public void Configure(DiagnosticsUiConfig config, bool isAllowed)` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/UnityRuntimeDebugHost.cs` | `provider-pending` |
| `api:de21944e3bbbbe1bca70888b1cfddc592046bc438793952ba2fe55c66a7c4530` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.UnityRuntimeDebugHost` | method | public | `public void ConfigureLogShortcut(UnityRuntimeLogBuffer logs, string pageId, Action showErrors)` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/UnityRuntimeDebugHost.cs` | `provider-pending` |
| `api:8e93646bb541b3d2b3d11ee9cbf8b999e7839873b10c54df528d095fd875ab49` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.UnityRuntimeDebugHost` | method | public | `public void Initialize(IServiceProvider serviceProvider)` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/UnityRuntimeDebugHost.cs` | `provider-pending` |
| `api:8be00da60a1c9593faf170e2d2560e205e10dd4d618c76c1de39b030bdc396ff` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.UnityRuntimeDebugHost` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Diagnostics.UnityRuntimeDebugHost : MonoBehaviour, IUnityApplicationConsumer, IApplicationShutdownHandler` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/UnityRuntimeDebugHost.cs` | `provider-pending` |
| `api:6e83a2b43f79473f30e32bf1e44d6a60a465ec94e84a20dc73b83db7e5492210` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.UnityRuntimeLogBuffer` | method | public | `public UnityRuntimeLogEntry[] ReadEntries()` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/UnityRuntimeLogBuffer.cs` | `provider-pending` |
| `api:317615c57d1d134f448d36f96a6a001c0ed49c17089de8bd380a17857585da75` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.UnityRuntimeLogBuffer` | method | public | `public string[] Read()` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/UnityRuntimeLogBuffer.cs` | `provider-pending` |
| `api:66c35c2d96efb5728de8a1cd4c9d50afa5401ac489e63fe3deb3479ba672d81b` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.UnityRuntimeLogBuffer` | method | public | `public void Clear()` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/UnityRuntimeLogBuffer.cs` | `provider-pending` |
| `api:dd15a2eff5a52e242961d6e0beb7bdce98a17e8ad9d6dd0aefed18e8b8ee5376` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.UnityRuntimeLogBuffer` | method | public | `public void StopCapture()` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/UnityRuntimeLogBuffer.cs` | `provider-pending` |
| `api:d84f056fda5fb8a6e8f1c826793f82204953b3dbddf37eaa5b065b2a934a9647` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.UnityRuntimeLogBuffer` | property | public | `public long ErrorCount { get; }` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/UnityRuntimeLogBuffer.cs` | `provider-pending` |
| `api:167ee5421856eb1832c417114b63db15166a3da7172c14e91469885a582aa75b` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.UnityRuntimeLogBuffer` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Diagnostics.UnityRuntimeLogBuffer : MonoBehaviour` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/UnityRuntimeLogBuffer.cs` | `provider-pending` |
| `api:114c6739096cd6edbae393ede78e8408c869ba0bc70b6d559f015a02a4bd97c3` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.UnityRuntimeLogEntry` | constructor | public | `public ctor(DateTimeOffset time, LogType type, string message, string stackTrace)` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/UnityRuntimeLogEntry.cs` | `provider-pending` |
| `api:63d8fc3ee75e55eabad13783edbd21f7e0020b596cd448df9fad92eef2a588e7` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.UnityRuntimeLogEntry` | property | public | `public DateTimeOffset Time { get; }` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/UnityRuntimeLogEntry.cs` | `provider-pending` |
| `api:4e6948f43b9749211422a969dadc26fbac73930b5d638c1fd3daa0b4501a4cd9` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.UnityRuntimeLogEntry` | property | public | `public DebugSeverity Severity { get; }` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/UnityRuntimeLogEntry.cs` | `provider-pending` |
| `api:fd26888940d31cae5ee5d7f13cefda487280cf94a4a9395943db30ddd96564f9` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.UnityRuntimeLogEntry` | property | public | `public LogType Type { get; }` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/UnityRuntimeLogEntry.cs` | `provider-pending` |
| `api:85b55a112e3ed4b19ac714d8b1ba59036b01e2f1183f9b7b31b23f41fd0be41b` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.UnityRuntimeLogEntry` | property | public | `public string Message { get; }` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/UnityRuntimeLogEntry.cs` | `provider-pending` |
| `api:d20854956320b07ff7c253840db27f49ae86760fff117996a29e970d33d31fe0` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.UnityRuntimeLogEntry` | property | public | `public string StackTrace { get; }` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/UnityRuntimeLogEntry.cs` | `provider-pending` |
| `api:9808aa6abac056769ed7c170c315a6e2db8d680e35b5070b2a7a54af93145eab` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.UnityRuntimeLogEntry` | property | public | `public string Text { get; }` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/UnityRuntimeLogEntry.cs` | `provider-pending` |
| `api:e88a90c2568280e70012682f8b293364ccfd7509bcdc93712d4a951a92e790f4` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.UnityRuntimeLogEntry` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Diagnostics.UnityRuntimeLogEntry` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/UnityRuntimeLogEntry.cs` | `provider-pending` |

## Deferred work

Promote individual APIs or this module only after the canonical coverage ledger records the owning contract and current evidence. Provider/device boundaries and missing candidates remain explicit; this generated file never changes those semantic decisions.
