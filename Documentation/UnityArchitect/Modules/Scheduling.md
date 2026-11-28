---
document_id: "UA-MODULE-SCHEDULING"
title: "Scheduling"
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
  - "Assets/UnityArchitect/Modules/Scheduling/README.md"
---
# Scheduling

Budgeted Unity-thread scheduling with scaled or unscaled time, cancellation-safe handles, repeating callbacks, and bounded failure policy for Unity Architect projects.

## Evidence classification

- Curated ledger status: **Inventory Pending**.
- Inventory campaign: `3`.
- Public types: **7**.
- Public API entries: **24**.
- API inventory proves surface identity only. Candidate references below are navigation evidence, not behavioral verification.
- Canonical operational guide: [Assets/UnityArchitect/Modules/Scheduling/README.md](../../../Assets/UnityArchitect/Modules/Scheduling/README.md).
- Coverage ledger: [module-public-api-coverage-ledger.md](../../../.agents/knowledge/module-public-api-coverage-ledger.md).

## Runtime composition records

| Module type | Assembly | Layer | Declared module dependencies | Status |
|---|---|---|---|---|
| `UnityArchitect.Platforms.Unity.Timing.UnitySchedulerModule` | `UnityArchitect.Platforms.Unity.Scheduling` | Unity Adapter | UnityArchitect.Platforms.Unity.Lifecycle.UnityLifecycleModule, UnityArchitect.Platforms.Unity.Logging.UnityLoggingModule, UnityArchitect.Platforms.Unity.Timing.UnityTimeModule | Captured |

## Assemblies and dependency boundary

| Assembly | Owner kind | Source mode | Types | APIs |
|---|---|---|---:|---:|
| `UnityArchitect.Platforms.Unity.Scheduling` | module | compiled-metadata | 2 | 7 |
| `UnityArchitect.Systems.Scheduling` | module | compiled-metadata | 5 | 17 |

Internal assembly references outside this owner:

- `UnityArchitect.Core`
- `UnityArchitect.Platforms.Unity.Lifecycle`
- `UnityArchitect.Platforms.Unity.Logging`
- `UnityArchitect.Platforms.Unity.Time`
- `UnityArchitect.Systems.Logging`
- `UnityArchitect.Systems.Time`

## Source and package adoption

Project-authored source boundaries observed in the inventory:

- `Assets/UnityArchitect/Modules/Scheduling/Runtime`

Package specifications that include this owner's source:

| Package | Version | Description | Dependencies |
|---|---|---|---|
| `com.unityarchitect.scheduling` | `0.1.0-beta.1` | Budgeted Unity-thread scheduling with scaled or unscaled time, cancellation-safe handles, repeating callbacks, and bounded failure policy for Unity Architect projects. | com.unityarchitect.core, com.unityarchitect.lifecycle, com.unityarchitect.logging, com.unityarchitect.time |

## Validation and lifecycle review boundary

| Candidate class | Count | Meaning |
|---|---:|---|
| `fresh-reference-candidate` | 15 | Fresh reference candidate |
| `missing` | 1 | No compiled-reference candidate |
| `passive-owning-contract-review` | 8 | Owning-contract review candidate |
| `provider-pending` | 0 | Provider/device review pending |
| `stale-reference-candidate` | 0 | Stale reference candidate |

Lifecycle-related types found by name (review candidates, not proof):

- `UnityArchitect.Systems.Scheduling.ScheduledCallbackFailurePolicy`

## Public API inventory

Each `api:<sha256>` value is a stable inventory identifier. Readiness is only a pointer to possible evidence.

| Stable API ID | Assembly | Declaring type | Kind | Visibility | Signature | Source | Readiness |
|---|---|---|---|---|---|---|---|
| `api:c103a3bc99c43a91de12ea93b4e5d3f3ebf801240b2ee6180805c00b84c77b93` | `UnityArchitect.Platforms.Unity.Scheduling` | `UnityArchitect.Platforms.Unity.Timing.UnitySchedulerModule` | constructor | public | `public ctor()` | `Assets/UnityArchitect/Modules/Scheduling/Runtime/Unity/UnitySchedulerModule.cs` | `missing` |
| `api:1453c51e4c6aa04bc762291e7f9bad4ed6908a79542cbd6a4bebc38fe1944a3b` | `UnityArchitect.Platforms.Unity.Scheduling` | `UnityArchitect.Platforms.Unity.Timing.UnitySchedulerModule` | constructor | public | `public ctor(UnityArchitect.Systems.Scheduling.SchedulerOptions options)` | `Assets/UnityArchitect/Modules/Scheduling/Runtime/Unity/UnitySchedulerModule.cs` | `fresh-reference-candidate` |
| `api:f86ef6fc82c2713c7d84434abeb4f86c2a00991a8d5d2af5ce6e81207ee255d2` | `UnityArchitect.Platforms.Unity.Scheduling` | `UnityArchitect.Platforms.Unity.Timing.UnitySchedulerModule` | method | public | `public sealed override System.Void ConfigureServices(UnityArchitect.Core.DependencyInjection.ServiceCollection services)` | `Assets/UnityArchitect/Modules/Scheduling/Runtime/Unity/UnitySchedulerModule.cs` | `fresh-reference-candidate` |
| `api:27b254325a6ae197ac0825013fcff0707431af0237c6aa29187ff5457b5666b5` | `UnityArchitect.Platforms.Unity.Scheduling` | `UnityArchitect.Platforms.Unity.Timing.UnitySchedulerModule` | property | public | ` sealed overrideSystem.Collections.Generic.IReadOnlyList&lt;System.Type&gt; Dependencies { public get; }` | `Assets/UnityArchitect/Modules/Scheduling/Runtime/Unity/UnitySchedulerModule.cs` | `passive-owning-contract-review` |
| `api:2ab518a2842fd0a970d4c539fe29a9be9a4205ddf1e74ca584d8bd75fc0ee651` | `UnityArchitect.Platforms.Unity.Scheduling` | `UnityArchitect.Platforms.Unity.Timing.UnitySchedulerModule` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Timing.UnitySchedulerModule : UnityArchitect.Core.Modules.IModule` | `Assets/UnityArchitect/Modules/Scheduling/Runtime/Unity/UnitySchedulerModule.cs` | `fresh-reference-candidate` |
| `api:0203df2e2f8604078a00207dac3bfe2d4c5ce001ae7a56c350f480f71382397a` | `UnityArchitect.Platforms.Unity.Scheduling` | `UnityArchitect.Platforms.Unity.Timing.UnitySchedulingServiceCollectionExtensions` | method | public | `public static UnityArchitect.Core.DependencyInjection.ServiceCollection AddUnityScheduling(UnityArchitect.Core.DependencyInjection.ServiceCollection services, UnityArchitect.Systems.Scheduling.SchedulerOptions options = null)` | `Assets/UnityArchitect/Modules/Scheduling/Runtime/Unity/UnitySchedulingServiceCollectionExtensions.cs` | `fresh-reference-candidate` |
| `api:ae7ba61e1e786419958df565706be2c30ddc01c0c9b0e7a6029ebeafafa39642` | `UnityArchitect.Platforms.Unity.Scheduling` | `UnityArchitect.Platforms.Unity.Timing.UnitySchedulingServiceCollectionExtensions` | type | public | `public static class UnityArchitect.Platforms.Unity.Timing.UnitySchedulingServiceCollectionExtensions` | `Assets/UnityArchitect/Modules/Scheduling/Runtime/Unity/UnitySchedulingServiceCollectionExtensions.cs` | `fresh-reference-candidate` |
| `api:ec4b1ffbc72acfebf1cf52fb112d00d3db71719df6e424e24986a78802a1cf50` | `UnityArchitect.Systems.Scheduling` | `UnityArchitect.Systems.Scheduling.IScheduledTask` | property | public | ` abstractSystem.Boolean IsActive { public get; }` | `` | `fresh-reference-candidate` |
| `api:eadcf6c9bf6c3ad36f636c5d1adb60c69f53b3922ecae44853849f8774536589` | `UnityArchitect.Systems.Scheduling` | `UnityArchitect.Systems.Scheduling.IScheduledTask` | type | public | `public abstract interface UnityArchitect.Systems.Scheduling.IScheduledTask : System.IDisposable` | `` | `fresh-reference-candidate` |
| `api:d563e52511d3535aee64b33381c5cd6c975bbf6c3b3bd834fb1eef351ed24c9c` | `UnityArchitect.Systems.Scheduling` | `UnityArchitect.Systems.Scheduling.IScheduler` | method | public | `public abstract UnityArchitect.Systems.Scheduling.IScheduledTask Schedule(System.TimeSpan delay, System.Action action, UnityArchitect.Systems.Scheduling.ScheduleTimeMode timeMode = 1)` | `Assets/UnityArchitect/Modules/Scheduling/Runtime/Domain/IScheduler.cs` | `fresh-reference-candidate` |
| `api:65cc4442c666cbd495c8521d294df0cf8a3fa02b39f224fb0d8b3f4959686f62` | `UnityArchitect.Systems.Scheduling` | `UnityArchitect.Systems.Scheduling.IScheduler` | method | public | `public abstract UnityArchitect.Systems.Scheduling.IScheduledTask ScheduleRepeating(System.TimeSpan initialDelay, System.TimeSpan interval, System.Action action, UnityArchitect.Systems.Scheduling.ScheduleTimeMode timeMode = 1, UnityArchitect.Systems.Scheduling.ScheduledCallbackFailurePolicy failurePolicy = 0)` | `Assets/UnityArchitect/Modules/Scheduling/Runtime/Domain/IScheduler.cs` | `fresh-reference-candidate` |
| `api:63280b4bb37b64c7e3834c1d7c6463623fab0af8891c07eee5b643f9f1f543cc` | `UnityArchitect.Systems.Scheduling` | `UnityArchitect.Systems.Scheduling.IScheduler` | property | public | ` abstractSystem.Int32 ScheduledCount { public get; }` | `Assets/UnityArchitect/Modules/Scheduling/Runtime/Domain/IScheduler.cs` | `fresh-reference-candidate` |
| `api:27743c834d9663d2fae0af9c8257f18d5d7860ad57e6ed8a89445a0904a49167` | `UnityArchitect.Systems.Scheduling` | `UnityArchitect.Systems.Scheduling.IScheduler` | type | public | `public abstract interface UnityArchitect.Systems.Scheduling.IScheduler` | `Assets/UnityArchitect/Modules/Scheduling/Runtime/Domain/IScheduler.cs` | `fresh-reference-candidate` |
| `api:6921c6d7c7297f7d3b1a37b2ff4d492b573bf8e41efa8ef594d4a339b6bfd9de` | `UnityArchitect.Systems.Scheduling` | `UnityArchitect.Systems.Scheduling.ScheduleTimeMode` | enum-value | public | `public static const UnityArchitect.Systems.Scheduling.ScheduleTimeMode Scaled = 0` | `` | `passive-owning-contract-review` |
| `api:88effa3d72be1ea3d0658086d06b6ef2bce3a87fb83a01a93c193e2d40419f5c` | `UnityArchitect.Systems.Scheduling` | `UnityArchitect.Systems.Scheduling.ScheduleTimeMode` | enum-value | public | `public static const UnityArchitect.Systems.Scheduling.ScheduleTimeMode Unscaled = 1` | `` | `passive-owning-contract-review` |
| `api:c17e9c64eb6eb47ac4b406a08721f38866525c622d0f451a4c822c65a54b1413` | `UnityArchitect.Systems.Scheduling` | `UnityArchitect.Systems.Scheduling.ScheduleTimeMode` | type | public | `public sealed enum UnityArchitect.Systems.Scheduling.ScheduleTimeMode` | `` | `fresh-reference-candidate` |
| `api:4dace78ef7cc974f4ba22bf54ca6350ac380f67e0d6729ae2864e46e9b6944d9` | `UnityArchitect.Systems.Scheduling` | `UnityArchitect.Systems.Scheduling.ScheduledCallbackFailurePolicy` | enum-value | public | `public static const UnityArchitect.Systems.Scheduling.ScheduledCallbackFailurePolicy CancelTask = 0` | `` | `passive-owning-contract-review` |
| `api:406177483c576774ea9b4de6d051eec195a295783ea9851fa7d61f4777241561` | `UnityArchitect.Systems.Scheduling` | `UnityArchitect.Systems.Scheduling.ScheduledCallbackFailurePolicy` | enum-value | public | `public static const UnityArchitect.Systems.Scheduling.ScheduledCallbackFailurePolicy Continue = 1` | `` | `passive-owning-contract-review` |
| `api:4cf6a41496bdc5a0b012137bd3588c0be4dc40935725a446c3d42317b350c8eb` | `UnityArchitect.Systems.Scheduling` | `UnityArchitect.Systems.Scheduling.ScheduledCallbackFailurePolicy` | type | public | `public sealed enum UnityArchitect.Systems.Scheduling.ScheduledCallbackFailurePolicy` | `` | `fresh-reference-candidate` |
| `api:132b9751fb643205de5d1718e54fbc78a1f6ad6c2a7f858273ce03d6f24b7b35` | `UnityArchitect.Systems.Scheduling` | `UnityArchitect.Systems.Scheduling.SchedulerOptions` | constructor | public | `public ctor(System.Int32 maxCallbacksPerUpdate = 64)` | `` | `fresh-reference-candidate` |
| `api:07de59f1e0f88a554d231b8b0a396d98e8f8d9ad0fa610615d9cbbd076bcad5e` | `UnityArchitect.Systems.Scheduling` | `UnityArchitect.Systems.Scheduling.SchedulerOptions` | field | public | `public static const System.Int32 DefaultMaxCallbacksPerUpdate = 64` | `` | `passive-owning-contract-review` |
| `api:ed4291d740e79616b8b62a5cefffec9013bc94a5d91d75df729aa825903de79f` | `UnityArchitect.Systems.Scheduling` | `UnityArchitect.Systems.Scheduling.SchedulerOptions` | property | public | ` staticUnityArchitect.Systems.Scheduling.SchedulerOptions Default { public get; }` | `` | `passive-owning-contract-review` |
| `api:1bef510aefc98d7097bb47ac366bd422d6317bd622b0395ea5da778d2012a0dd` | `UnityArchitect.Systems.Scheduling` | `UnityArchitect.Systems.Scheduling.SchedulerOptions` | property | public | `System.Int32 MaxCallbacksPerUpdate { public get; }` | `` | `passive-owning-contract-review` |
| `api:63a8fd56df034d14fe2c4f9b7a18134768ebe377cbfab513c80eb4bde7a48799` | `UnityArchitect.Systems.Scheduling` | `UnityArchitect.Systems.Scheduling.SchedulerOptions` | type | public | `public sealed class UnityArchitect.Systems.Scheduling.SchedulerOptions` | `` | `fresh-reference-candidate` |

## Deferred work

Promote individual APIs or this module only after the canonical coverage ledger records the owning contract and current evidence. Provider/device boundaries and missing candidates remain explicit; this generated file never changes those semantic decisions.
