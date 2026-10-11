---
document_id: "UA-MODULE-SCHEDULING"
title: "Scheduling"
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
  - "Assets/UnityArchitect/Modules/Scheduling/README.md"
---
# Scheduling

Budgeted Unity-thread scheduling with scaled or unscaled time, cancellation-safe handles, repeating callbacks, and bounded failure policy for Unity Architect projects.

## Evidence classification

- Curated ledger status: **Inventory Pending**.
- Inventory campaign: `3`.
- Public types: **7**.
- Public API entries: **20**.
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
| `UnityArchitect.Platforms.Unity.Scheduling` | module | source-fallback | 2 | 7 |
| `UnityArchitect.Systems.Scheduling` | module | source-fallback | 5 | 13 |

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
| `fresh-reference-candidate` | 0 | Fresh reference candidate |
| `missing` | 0 | No compiled-reference candidate |
| `passive-owning-contract-review` | 0 | Owning-contract review candidate |
| `provider-pending` | 20 | Provider/device review pending |
| `stale-reference-candidate` | 0 | Stale reference candidate |

Lifecycle-related types found by name (review candidates, not proof):

- `UnityArchitect.Systems.Scheduling.ScheduledCallbackFailurePolicy`

## Public API inventory

Each `api:<sha256>` value is a stable inventory identifier. Readiness is only a pointer to possible evidence.

| Stable API ID | Assembly | Declaring type | Kind | Visibility | Signature | Source | Readiness |
|---|---|---|---|---|---|---|---|
| `api:c103a3bc99c43a91de12ea93b4e5d3f3ebf801240b2ee6180805c00b84c77b93` | `UnityArchitect.Platforms.Unity.Scheduling` | `UnityArchitect.Platforms.Unity.Timing.UnitySchedulerModule` | constructor | public | `public ctor()` | `Assets/UnityArchitect/Modules/Scheduling/Runtime/Unity/UnitySchedulerModule.cs` | `provider-pending` |
| `api:8a47cca0e8458c7e9615736bf0388221b9cb98466e14548ac5b112825322b06b` | `UnityArchitect.Platforms.Unity.Scheduling` | `UnityArchitect.Platforms.Unity.Timing.UnitySchedulerModule` | constructor | public | `public ctor(SchedulerOptions options)` | `Assets/UnityArchitect/Modules/Scheduling/Runtime/Unity/UnitySchedulerModule.cs` | `provider-pending` |
| `api:f7a69505179054f119235a1421cb4665be6660f2b87a52bee00a6db9fc253e80` | `UnityArchitect.Platforms.Unity.Scheduling` | `UnityArchitect.Platforms.Unity.Timing.UnitySchedulerModule` | method | public | `public void ConfigureServices(ServiceCollection services)` | `Assets/UnityArchitect/Modules/Scheduling/Runtime/Unity/UnitySchedulerModule.cs` | `provider-pending` |
| `api:fef8d5cd5035d22816de8d8a19bdec87d714ee70cc0d98e0e91aabffab3a6062` | `UnityArchitect.Platforms.Unity.Scheduling` | `UnityArchitect.Platforms.Unity.Timing.UnitySchedulerModule` | property | public | `public IReadOnlyList&lt;Type&gt; Dependencies { get; }` | `Assets/UnityArchitect/Modules/Scheduling/Runtime/Unity/UnitySchedulerModule.cs` | `provider-pending` |
| `api:c360c3e2a52601b6b597f299cdc4f86d954376cf32f30215374b1346c9372a7b` | `UnityArchitect.Platforms.Unity.Scheduling` | `UnityArchitect.Platforms.Unity.Timing.UnitySchedulerModule` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Timing.UnitySchedulerModule : IModule` | `Assets/UnityArchitect/Modules/Scheduling/Runtime/Unity/UnitySchedulerModule.cs` | `provider-pending` |
| `api:68f6f86e52a6167b21d701ce50b61094c0b4da2353c1ab3e529e1ed1d24bbc87` | `UnityArchitect.Platforms.Unity.Scheduling` | `UnityArchitect.Platforms.Unity.Timing.UnitySchedulingServiceCollectionExtensions` | method | public | `public static ServiceCollection AddUnityScheduling(this ServiceCollection services, SchedulerOptions options = null)` | `Assets/UnityArchitect/Modules/Scheduling/Runtime/Unity/UnitySchedulingServiceCollectionExtensions.cs` | `provider-pending` |
| `api:ae7ba61e1e786419958df565706be2c30ddc01c0c9b0e7a6029ebeafafa39642` | `UnityArchitect.Platforms.Unity.Scheduling` | `UnityArchitect.Platforms.Unity.Timing.UnitySchedulingServiceCollectionExtensions` | type | public | `public static class UnityArchitect.Platforms.Unity.Timing.UnitySchedulingServiceCollectionExtensions` | `Assets/UnityArchitect/Modules/Scheduling/Runtime/Unity/UnitySchedulingServiceCollectionExtensions.cs` | `provider-pending` |
| `api:e6942978ea9a5806df23d01b0d7dd35671dc684ba9ca20c344176adac6095432` | `UnityArchitect.Systems.Scheduling` | `UnityArchitect.Systems.Scheduling.IScheduledTask` | type | public | `public interface UnityArchitect.Systems.Scheduling.IScheduledTask : IDisposable` | `Assets/UnityArchitect/Modules/Scheduling/Runtime/Domain/IScheduler.cs` | `provider-pending` |
| `api:de01072079fcb74acdd544a0eb9cc5dbe90317aa4c0e8609bb48d8adaa1d0945` | `UnityArchitect.Systems.Scheduling` | `UnityArchitect.Systems.Scheduling.IScheduler` | type | public | `public interface UnityArchitect.Systems.Scheduling.IScheduler` | `Assets/UnityArchitect/Modules/Scheduling/Runtime/Domain/IScheduler.cs` | `provider-pending` |
| `api:309de0101ebf4ca7610c54bb7021063fe481ec7ae5a0926c3d7b297fe26c4aaa` | `UnityArchitect.Systems.Scheduling` | `UnityArchitect.Systems.Scheduling.ScheduleTimeMode` | enum-value | public | `public Scaled` | `Assets/UnityArchitect/Modules/Scheduling/Runtime/Domain/IScheduler.cs` | `provider-pending` |
| `api:a764dfd922995baf1b5f32a2b507052d1b727d3b7fc363289f1057f888198a66` | `UnityArchitect.Systems.Scheduling` | `UnityArchitect.Systems.Scheduling.ScheduleTimeMode` | enum-value | public | `public Unscaled` | `Assets/UnityArchitect/Modules/Scheduling/Runtime/Domain/IScheduler.cs` | `provider-pending` |
| `api:898a301e850b29f18c577cd6d92aa72811c37206b125844773fc7968c11de5ae` | `UnityArchitect.Systems.Scheduling` | `UnityArchitect.Systems.Scheduling.ScheduleTimeMode` | type | public | `public enum UnityArchitect.Systems.Scheduling.ScheduleTimeMode` | `Assets/UnityArchitect/Modules/Scheduling/Runtime/Domain/IScheduler.cs` | `provider-pending` |
| `api:983873ddcf2ce415fd8c06f48af46d03eb5d0f5686b91cff0840d19166d2c235` | `UnityArchitect.Systems.Scheduling` | `UnityArchitect.Systems.Scheduling.ScheduledCallbackFailurePolicy` | enum-value | public | `public CancelTask` | `Assets/UnityArchitect/Modules/Scheduling/Runtime/Domain/IScheduler.cs` | `provider-pending` |
| `api:2c34944098c737e2c651a36f2c899b415b63c26dd3e2aa1a77fa2da442509538` | `UnityArchitect.Systems.Scheduling` | `UnityArchitect.Systems.Scheduling.ScheduledCallbackFailurePolicy` | enum-value | public | `public Continue` | `Assets/UnityArchitect/Modules/Scheduling/Runtime/Domain/IScheduler.cs` | `provider-pending` |
| `api:bce26a4dacd949d28a6581981dacb1e16475f9bbb4b6293ff0d1adf8176681e8` | `UnityArchitect.Systems.Scheduling` | `UnityArchitect.Systems.Scheduling.ScheduledCallbackFailurePolicy` | type | public | `public enum UnityArchitect.Systems.Scheduling.ScheduledCallbackFailurePolicy` | `Assets/UnityArchitect/Modules/Scheduling/Runtime/Domain/IScheduler.cs` | `provider-pending` |
| `api:39ca64cfaa1c45a95235652d2c8714478b79874fbe627d5c27aa6ca080131d0f` | `UnityArchitect.Systems.Scheduling` | `UnityArchitect.Systems.Scheduling.SchedulerOptions` | constructor | public | `public ctor(int maxCallbacksPerUpdate = DefaultMaxCallbacksPerUpdate)` | `Assets/UnityArchitect/Modules/Scheduling/Runtime/Domain/IScheduler.cs` | `provider-pending` |
| `api:c09bc2e6a2aff3bb46c40583cb03eb6648de850a35857ce2194aaffc6b463c7d` | `UnityArchitect.Systems.Scheduling` | `UnityArchitect.Systems.Scheduling.SchedulerOptions` | field | public | `public const int DefaultMaxCallbacksPerUpdate = 64` | `Assets/UnityArchitect/Modules/Scheduling/Runtime/Domain/IScheduler.cs` | `provider-pending` |
| `api:660aab27bba065902aa70ce67226aefaad53618343c8a54e00f3b3fcf27b7885` | `UnityArchitect.Systems.Scheduling` | `UnityArchitect.Systems.Scheduling.SchedulerOptions` | property | public | `public int MaxCallbacksPerUpdate { get; }` | `Assets/UnityArchitect/Modules/Scheduling/Runtime/Domain/IScheduler.cs` | `provider-pending` |
| `api:c39289b2dc2652f3240b2e685e73be6db0146d810bf3c68b44b5e475c5112b70` | `UnityArchitect.Systems.Scheduling` | `UnityArchitect.Systems.Scheduling.SchedulerOptions` | property | public | `public static SchedulerOptions Default { get; }` | `Assets/UnityArchitect/Modules/Scheduling/Runtime/Domain/IScheduler.cs` | `provider-pending` |
| `api:63a8fd56df034d14fe2c4f9b7a18134768ebe377cbfab513c80eb4bde7a48799` | `UnityArchitect.Systems.Scheduling` | `UnityArchitect.Systems.Scheduling.SchedulerOptions` | type | public | `public sealed class UnityArchitect.Systems.Scheduling.SchedulerOptions` | `Assets/UnityArchitect/Modules/Scheduling/Runtime/Domain/IScheduler.cs` | `provider-pending` |

## Deferred work

Promote individual APIs or this module only after the canonical coverage ledger records the owning contract and current evidence. Provider/device boundaries and missing candidates remain explicit; this generated file never changes those semantic decisions.
