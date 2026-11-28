---
document_id: "UA-MODULE-TIME"
title: "Time"
document_type: "module"
status: "generated-current"
verification_level: "mixed-curated-and-inventory"
implementation_state: "Inventory Pending"
last_verified_at: "2026-11-28T13:45:03.3712790Z"
project_fingerprint: "6dc4a987f2a05cdfe995d22985cffc8be7ada379faf1c350529e119a710b26cb"
source_scope:
  - ".agents/knowledge/foundation-public-api-inventory.json"
  - ".agents/knowledge/foundation-public-api-evidence-candidates.json"
  - ".agents/knowledge/module-public-api-coverage-ledger.md"
  - "Library/UnityArchitect/Architecture/manifest.json"
  - "Assets/UnityArchitect/Modules/Time/README.md"
---
# Time

Wall-clock and monotonic time, Unity frame timing, time-scale control, and ownership-safe pause handles for Unity Architect projects.

## Evidence classification

- Curated ledger status: **Inventory Pending**.
- Inventory campaign: `3`.
- Public types: **5**.
- Public API entries: **24**.
- API inventory proves surface identity only. Candidate references below are navigation evidence, not behavioral verification.
- Canonical operational guide: [Assets/UnityArchitect/Modules/Time/README.md](../../../Assets/UnityArchitect/Modules/Time/README.md).
- Coverage ledger: [module-public-api-coverage-ledger.md](../../../.agents/knowledge/module-public-api-coverage-ledger.md).

## Runtime composition records

| Module type | Assembly | Layer | Declared module dependencies | Status |
|---|---|---|---|---|
| `UnityArchitect.Platforms.Unity.Timing.UnityTimeModule` | `UnityArchitect.Platforms.Unity.Time` | Unity Adapter | UnityArchitect.Platforms.Unity.Lifecycle.UnityLifecycleModule, UnityArchitect.Systems.Time.TimeModule | Captured |
| `UnityArchitect.Systems.Time.TimeModule` | `UnityArchitect.Systems.Time` | Engine Independent | — | Captured |

## Assemblies and dependency boundary

| Assembly | Owner kind | Source mode | Types | APIs |
|---|---|---|---:|---:|
| `UnityArchitect.Platforms.Unity.Time` | module | compiled-metadata | 1 | 4 |
| `UnityArchitect.Systems.Time` | module | compiled-metadata | 4 | 20 |

Internal assembly references outside this owner:

- `UnityArchitect.Core`
- `UnityArchitect.Platforms.Unity.Lifecycle`

## Source and package adoption

Project-authored source boundaries observed in the inventory:

- `Assets/UnityArchitect/Modules/Time/Runtime`

Package specifications that include this owner's source:

| Package | Version | Description | Dependencies |
|---|---|---|---|
| `com.unityarchitect.time` | `0.1.0-beta.1` | Wall-clock and monotonic time, Unity frame timing, time-scale control, and ownership-safe pause handles for Unity Architect projects. | com.unityarchitect.core, com.unityarchitect.lifecycle |

## Validation and lifecycle review boundary

| Candidate class | Count | Meaning |
|---|---:|---|
| `fresh-reference-candidate` | 22 | Fresh reference candidate |
| `missing` | 0 | No compiled-reference candidate |
| `passive-owning-contract-review` | 2 | Owning-contract review candidate |
| `provider-pending` | 0 | Provider/device review pending |
| `stale-reference-candidate` | 0 | Stale reference candidate |

Lifecycle-related types found by name (review candidates, not proof):

- None found by the bounded naming scan.

## Public API inventory

Each `api:<sha256>` value is a stable inventory identifier. Readiness is only a pointer to possible evidence.

| Stable API ID | Assembly | Declaring type | Kind | Visibility | Signature | Source | Readiness |
|---|---|---|---|---|---|---|---|
| `api:f48cdeae69303edd52c1993db2d6ad11b3edd8b55a59108a09942c93039609ab` | `UnityArchitect.Platforms.Unity.Time` | `UnityArchitect.Platforms.Unity.Timing.UnityTimeModule` | constructor | public | `public ctor()` | `Assets/UnityArchitect/Modules/Time/Runtime/Unity/UnityTimeModule.cs` | `fresh-reference-candidate` |
| `api:fc49b8a306da49afbf68f85ff071d7ed8f6d3f3019198d2bf3e8b52b84a49419` | `UnityArchitect.Platforms.Unity.Time` | `UnityArchitect.Platforms.Unity.Timing.UnityTimeModule` | method | public | `public sealed override System.Void ConfigureServices(UnityArchitect.Core.DependencyInjection.ServiceCollection services)` | `Assets/UnityArchitect/Modules/Time/Runtime/Unity/UnityTimeModule.cs` | `fresh-reference-candidate` |
| `api:0ef2f0226c10c64f730856e58b5eb311fa7aed160594bd00443bf1048850f97e` | `UnityArchitect.Platforms.Unity.Time` | `UnityArchitect.Platforms.Unity.Timing.UnityTimeModule` | property | public | ` sealed overrideSystem.Collections.Generic.IReadOnlyList&lt;System.Type&gt; Dependencies { public get; }` | `Assets/UnityArchitect/Modules/Time/Runtime/Unity/UnityTimeModule.cs` | `passive-owning-contract-review` |
| `api:cd790d7c0342412c4fe84a6fa48cfc4889174f19cc63599da7110ca6f1c1c369` | `UnityArchitect.Platforms.Unity.Time` | `UnityArchitect.Platforms.Unity.Timing.UnityTimeModule` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Timing.UnityTimeModule : UnityArchitect.Core.Modules.IModule` | `Assets/UnityArchitect/Modules/Time/Runtime/Unity/UnityTimeModule.cs` | `fresh-reference-candidate` |
| `api:ab3ec90f98e6f2bf355144372bb1608a174a3cac7c9720ee0737bc4532436875` | `UnityArchitect.Systems.Time` | `UnityArchitect.Systems.Time.IClock` | property | public | ` abstractSystem.DateTimeOffset UtcNow { public get; }` | `Assets/UnityArchitect/Modules/Time/Runtime/Domain/IClock.cs` | `fresh-reference-candidate` |
| `api:27bf355d2b592f10e696d1101aa7e9632a67079f8e6e88a688b71ecda33d60dc` | `UnityArchitect.Systems.Time` | `UnityArchitect.Systems.Time.IClock` | property | public | ` abstractSystem.Int64 UnixTimeMilliseconds { public get; }` | `Assets/UnityArchitect/Modules/Time/Runtime/Domain/IClock.cs` | `fresh-reference-candidate` |
| `api:f2c022ebe60cd599cd31f060b526d8016d8874e80098997522da11dacfe3ff16` | `UnityArchitect.Systems.Time` | `UnityArchitect.Systems.Time.IClock` | property | public | ` abstractSystem.TimeSpan Elapsed { public get; }` | `Assets/UnityArchitect/Modules/Time/Runtime/Domain/IClock.cs` | `fresh-reference-candidate` |
| `api:7b214149960db664dd8b3d70224e238e20f0e20c1b97bcea2b3dc2ae40496a3e` | `UnityArchitect.Systems.Time` | `UnityArchitect.Systems.Time.IClock` | type | public | `public abstract interface UnityArchitect.Systems.Time.IClock` | `Assets/UnityArchitect/Modules/Time/Runtime/Domain/IClock.cs` | `fresh-reference-candidate` |
| `api:64cb3fce8def1a4353dab8b73c3ea9b66647f925bfc18d0a6d0d2ba976e102b9` | `UnityArchitect.Systems.Time` | `UnityArchitect.Systems.Time.IGameClock` | event | public | ` abstractevent System.Action&lt;System.Single&gt; TimeScaleChanged { public add; public remove; }` | `` | `fresh-reference-candidate` |
| `api:370a490227a36172172730b2a3ce66bbe0e9f57e47ce464ea608bd0878071ae3` | `UnityArchitect.Systems.Time` | `UnityArchitect.Systems.Time.IGameClock` | method | public | `public abstract System.Void SetTimeScale(System.Single value)` | `` | `fresh-reference-candidate` |
| `api:83aa09a71cf24a525f166aea8070ca21d5dd1f370f8f27d60d3c257a4a9ff21a` | `UnityArchitect.Systems.Time` | `UnityArchitect.Systems.Time.IGameClock` | method | public | `public abstract UnityArchitect.Systems.Time.IGamePauseHandle AcquirePause()` | `` | `fresh-reference-candidate` |
| `api:8734e344c8aa1a3c807f27ad823ed39886c41da5e6b91b35c1dc63300665ee43` | `UnityArchitect.Systems.Time` | `UnityArchitect.Systems.Time.IGameClock` | property | public | ` abstractSystem.Boolean IsPaused { public get; }` | `` | `fresh-reference-candidate` |
| `api:4fb0ebbfa9a7cef1c5c5ad175484293f5260a01743139907d5a022491e8d0614` | `UnityArchitect.Systems.Time` | `UnityArchitect.Systems.Time.IGameClock` | property | public | ` abstractSystem.Single DeltaTime { public get; }` | `` | `fresh-reference-candidate` |
| `api:79de0b44f36082cae1e101c9362285966076d1a4c55e8e264d1845d903316ab6` | `UnityArchitect.Systems.Time` | `UnityArchitect.Systems.Time.IGameClock` | property | public | ` abstractSystem.Single DesiredTimeScale { public get; }` | `` | `fresh-reference-candidate` |
| `api:00656f588aa1a9472a46cf8b6cd3bad4448c135c97074c7db29da9f0c2076382` | `UnityArchitect.Systems.Time` | `UnityArchitect.Systems.Time.IGameClock` | property | public | ` abstractSystem.Single FixedDeltaTime { public get; }` | `` | `fresh-reference-candidate` |
| `api:aed078afd37272e278007d47fa7aa23e2f398173e986ff7c4dd706230a43e904` | `UnityArchitect.Systems.Time` | `UnityArchitect.Systems.Time.IGameClock` | property | public | ` abstractSystem.Single TimeScale { public get; }` | `` | `fresh-reference-candidate` |
| `api:b75c3422350f42b2f01d4c1c3dc04c1cd048e2321130579d94642e3c03e5e109` | `UnityArchitect.Systems.Time` | `UnityArchitect.Systems.Time.IGameClock` | property | public | ` abstractSystem.Single UnscaledDeltaTime { public get; }` | `` | `fresh-reference-candidate` |
| `api:4bfbbd7b561ffd22ab76c72bada2d2ca3ccb77425bcee74301944d959653ae12` | `UnityArchitect.Systems.Time` | `UnityArchitect.Systems.Time.IGameClock` | type | public | `public abstract interface UnityArchitect.Systems.Time.IGameClock` | `` | `fresh-reference-candidate` |
| `api:354ab2890c1b5e0b735217011d89e9d321cb7b525f88784fdb172acd0033cca6` | `UnityArchitect.Systems.Time` | `UnityArchitect.Systems.Time.IGamePauseHandle` | property | public | ` abstractSystem.Boolean IsActive { public get; }` | `` | `fresh-reference-candidate` |
| `api:92a0d162047ba9d3d8765bbca427a82af3cea8075d25f1d5837adc01ad774fcf` | `UnityArchitect.Systems.Time` | `UnityArchitect.Systems.Time.IGamePauseHandle` | type | public | `public abstract interface UnityArchitect.Systems.Time.IGamePauseHandle : System.IDisposable` | `` | `fresh-reference-candidate` |
| `api:69943afd5cf4ef0542c171375e44ee4f00a3fa1c6d503805aeeae6d9026c69a3` | `UnityArchitect.Systems.Time` | `UnityArchitect.Systems.Time.TimeModule` | constructor | public | `public ctor()` | `Assets/UnityArchitect/Modules/Time/Runtime/Domain/TimeModule.cs` | `fresh-reference-candidate` |
| `api:b2345590ed26f99e1b429943ae2fcfa7aaec351abaf972b0c45c20d555d74eeb` | `UnityArchitect.Systems.Time` | `UnityArchitect.Systems.Time.TimeModule` | method | public | `public sealed override System.Void ConfigureServices(UnityArchitect.Core.DependencyInjection.ServiceCollection services)` | `Assets/UnityArchitect/Modules/Time/Runtime/Domain/TimeModule.cs` | `fresh-reference-candidate` |
| `api:1d40c14fd3323de373552f40feabfc768bef3d1213b5de4e1ed4c1e732f23e03` | `UnityArchitect.Systems.Time` | `UnityArchitect.Systems.Time.TimeModule` | property | public | ` sealed overrideSystem.Collections.Generic.IReadOnlyList&lt;System.Type&gt; Dependencies { public get; }` | `Assets/UnityArchitect/Modules/Time/Runtime/Domain/TimeModule.cs` | `passive-owning-contract-review` |
| `api:c8e4f1e8a1c67d1d1ff0ad19ba0053422f2c03b705022229406fb7b38a5c4e92` | `UnityArchitect.Systems.Time` | `UnityArchitect.Systems.Time.TimeModule` | type | public | `public sealed class UnityArchitect.Systems.Time.TimeModule : UnityArchitect.Core.Modules.IModule` | `Assets/UnityArchitect/Modules/Time/Runtime/Domain/TimeModule.cs` | `fresh-reference-candidate` |

## Deferred work

Promote individual APIs or this module only after the canonical coverage ledger records the owning contract and current evidence. Provider/device boundaries and missing candidates remain explicit; this generated file never changes those semantic decisions.
