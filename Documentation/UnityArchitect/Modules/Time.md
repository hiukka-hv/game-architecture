---
document_id: "UA-MODULE-TIME"
title: "Time"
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
  - "Assets/UnityArchitect/Modules/Time/README.md"
---
# Time

Wall-clock and monotonic time, Unity frame timing, time-scale control, and ownership-safe pause handles for Unity Architect projects.

## Evidence classification

- Curated ledger status: **Inventory Pending**.
- Inventory campaign: `3`.
- Public types: **5**.
- Public API entries: **9**.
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
| `UnityArchitect.Platforms.Unity.Time` | module | source-fallback | 1 | 3 |
| `UnityArchitect.Systems.Time` | module | source-fallback | 4 | 6 |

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
| `fresh-reference-candidate` | 0 | Fresh reference candidate |
| `missing` | 0 | No compiled-reference candidate |
| `passive-owning-contract-review` | 0 | Owning-contract review candidate |
| `provider-pending` | 9 | Provider/device review pending |
| `stale-reference-candidate` | 0 | Stale reference candidate |

Lifecycle-related types found by name (review candidates, not proof):

- None found by the bounded naming scan.

## Public API inventory

Each `api:<sha256>` value is a stable inventory identifier. Readiness is only a pointer to possible evidence.

| Stable API ID | Assembly | Declaring type | Kind | Visibility | Signature | Source | Readiness |
|---|---|---|---|---|---|---|---|
| `api:a9125a0db4906eecf3cae0bce78d9008c468abdbde39719cbd8dd36074dd823a` | `UnityArchitect.Platforms.Unity.Time` | `UnityArchitect.Platforms.Unity.Timing.UnityTimeModule` | method | public | `public void ConfigureServices(ServiceCollection services)` | `Assets/UnityArchitect/Modules/Time/Runtime/Unity/UnityTimeModule.cs` | `provider-pending` |
| `api:646189166102c104a1a1de472f47f1c77ca21310f233b9a7aa2c10aa670038db` | `UnityArchitect.Platforms.Unity.Time` | `UnityArchitect.Platforms.Unity.Timing.UnityTimeModule` | property | public | `public IReadOnlyList&lt;Type&gt; Dependencies { get; }` | `Assets/UnityArchitect/Modules/Time/Runtime/Unity/UnityTimeModule.cs` | `provider-pending` |
| `api:7779eef190909c9e546845c0aac5d11d3aceca73d4cc683ca4163bb5ae3c197b` | `UnityArchitect.Platforms.Unity.Time` | `UnityArchitect.Platforms.Unity.Timing.UnityTimeModule` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Timing.UnityTimeModule : IModule` | `Assets/UnityArchitect/Modules/Time/Runtime/Unity/UnityTimeModule.cs` | `provider-pending` |
| `api:26ad38ff1036f3cdfb14cc0a0ac97c27fe8c099d9576aae81e14529186a3fe7f` | `UnityArchitect.Systems.Time` | `UnityArchitect.Systems.Time.IClock` | type | public | `public interface UnityArchitect.Systems.Time.IClock` | `Assets/UnityArchitect/Modules/Time/Runtime/Domain/IClock.cs` | `provider-pending` |
| `api:30b3e866b79d3c74b368e0ace62a3391b7539599c52acfeae0c2970428cdc176` | `UnityArchitect.Systems.Time` | `UnityArchitect.Systems.Time.IGameClock` | type | public | `public interface UnityArchitect.Systems.Time.IGameClock` | `Assets/UnityArchitect/Modules/Time/Runtime/Domain/IClock.cs` | `provider-pending` |
| `api:216ac1a429cc5df060ea11249ce3096910502096653d4ffcfa4b2a91f9e59fe5` | `UnityArchitect.Systems.Time` | `UnityArchitect.Systems.Time.IGamePauseHandle` | type | public | `public interface UnityArchitect.Systems.Time.IGamePauseHandle : IDisposable` | `Assets/UnityArchitect/Modules/Time/Runtime/Domain/IClock.cs` | `provider-pending` |
| `api:6e1f82d6b28a707b549234097fffffe732c3747cac8423fb1bddb2168ed0fc78` | `UnityArchitect.Systems.Time` | `UnityArchitect.Systems.Time.TimeModule` | method | public | `public void ConfigureServices(ServiceCollection services)` | `Assets/UnityArchitect/Modules/Time/Runtime/Domain/TimeModule.cs` | `provider-pending` |
| `api:528dbb12b9587a1f4801806d8a27ebe863d4efdf58692c7325212d978df00b17` | `UnityArchitect.Systems.Time` | `UnityArchitect.Systems.Time.TimeModule` | property | public | `public IReadOnlyList&lt;Type&gt; Dependencies { get; }` | `Assets/UnityArchitect/Modules/Time/Runtime/Domain/TimeModule.cs` | `provider-pending` |
| `api:f56e3994980f73552906efb4f624ced361a0ab7590b317d87867c93c70ad66ea` | `UnityArchitect.Systems.Time` | `UnityArchitect.Systems.Time.TimeModule` | type | public | `public sealed class UnityArchitect.Systems.Time.TimeModule : IModule` | `Assets/UnityArchitect/Modules/Time/Runtime/Domain/TimeModule.cs` | `provider-pending` |

## Deferred work

Promote individual APIs or this module only after the canonical coverage ledger records the owning contract and current evidence. Provider/device boundaries and missing candidates remain explicit; this generated file never changes those semantic decisions.
