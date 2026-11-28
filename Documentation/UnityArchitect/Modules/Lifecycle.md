---
document_id: "UA-MODULE-LIFECYCLE"
title: "Lifecycle"
document_type: "module"
status: "generated-current"
verification_level: "mixed-curated-and-inventory"
implementation_state: "Inventory Pending"
last_verified_at: "2026-11-28T20:16:01.6641190Z"
project_fingerprint: "e81cb0772f3a63090b46275f18b715853d72b90687853fef73940ebfdf50b0a2"
source_scope:
  - ".agents/knowledge/foundation-public-api-inventory.json"
  - ".agents/knowledge/foundation-public-api-evidence-candidates.json"
  - ".agents/knowledge/module-public-api-coverage-ledger.md"
  - "Library/UnityArchitect/Architecture/manifest.json"
  - "Assets/UnityArchitect/Modules/Lifecycle/README.md"
---
# Lifecycle

Unity application callbacks, thread-safe lifecycle subscriptions, low-memory signaling, and deterministic shutdown for Unity Architect projects.

## Evidence classification

- Curated ledger status: **Inventory Pending**.
- Inventory campaign: `3`.
- Public types: **2**.
- Public API entries: **15**.
- API inventory proves surface identity only. Candidate references below are navigation evidence, not behavioral verification.
- Canonical operational guide: [Assets/UnityArchitect/Modules/Lifecycle/README.md](../../../Assets/UnityArchitect/Modules/Lifecycle/README.md).
- Coverage ledger: [module-public-api-coverage-ledger.md](../../../.agents/knowledge/module-public-api-coverage-ledger.md).

## Runtime composition records

| Module type | Assembly | Layer | Declared module dependencies | Status |
|---|---|---|---|---|
| `UnityArchitect.Platforms.Unity.Lifecycle.UnityLifecycleModule` | `UnityArchitect.Platforms.Unity.Lifecycle` | Unity Adapter | — | Requires runtime composition |

## Assemblies and dependency boundary

| Assembly | Owner kind | Source mode | Types | APIs |
|---|---|---|---:|---:|
| `UnityArchitect.Platforms.Unity.Lifecycle` | module | compiled-metadata | 2 | 15 |

Internal assembly references outside this owner:

- `UnityArchitect.Core`
- `UnityArchitect.Platforms.Unity.Bootstrap`
- `UnityArchitect.Platforms.Unity.Logging`
- `UnityArchitect.Platforms.Unity.Threading`
- `UnityArchitect.Systems.Logging`
- `UnityArchitect.Systems.Threading`

## Source and package adoption

Project-authored source boundaries observed in the inventory:

- `Assets/UnityArchitect/Modules/Lifecycle/Runtime`

Package specifications that include this owner's source:

| Package | Version | Description | Dependencies |
|---|---|---|---|
| `com.unityarchitect.lifecycle` | `0.1.0-beta.1` | Unity application callbacks, thread-safe lifecycle subscriptions, low-memory signaling, and deterministic shutdown for Unity Architect projects. | com.unityarchitect.core, com.unityarchitect.logging, com.unityarchitect.platforms.unity.bootstrap, com.unityarchitect.threading |

## Validation and lifecycle review boundary

| Candidate class | Count | Meaning |
|---|---:|---|
| `fresh-reference-candidate` | 14 | Fresh reference candidate |
| `missing` | 0 | No compiled-reference candidate |
| `passive-owning-contract-review` | 1 | Owning-contract review candidate |
| `provider-pending` | 0 | Provider/device review pending |
| `stale-reference-candidate` | 0 | Stale reference candidate |

Lifecycle-related types found by name (review candidates, not proof):

- None found by the bounded naming scan.

## Public API inventory

Each `api:<sha256>` value is a stable inventory identifier. Readiness is only a pointer to possible evidence.

| Stable API ID | Assembly | Declaring type | Kind | Visibility | Signature | Source | Readiness |
|---|---|---|---|---|---|---|---|
| `api:06cd11c7a71f1fbe4fa7babba86e2ff02390d11feb818e1703eb08537502b251` | `UnityArchitect.Platforms.Unity.Lifecycle` | `UnityArchitect.Platforms.Unity.Lifecycle.IUnityLifecycle` | event | public | ` abstractevent System.Action FixedUpdated { public add; public remove; }` | `Assets/UnityArchitect/Modules/Lifecycle/Runtime/Unity/IUnityLifecycle.cs` | `fresh-reference-candidate` |
| `api:62a805f4eaa8114319c185e824dda91e1587ea2e1c77cf4e26f6a25beed251f3` | `UnityArchitect.Platforms.Unity.Lifecycle` | `UnityArchitect.Platforms.Unity.Lifecycle.IUnityLifecycle` | event | public | ` abstractevent System.Action LateUpdated { public add; public remove; }` | `Assets/UnityArchitect/Modules/Lifecycle/Runtime/Unity/IUnityLifecycle.cs` | `fresh-reference-candidate` |
| `api:6211225182a1d21d832ca0209657e35d4f5b164548b734e3002b0a794d14efda` | `UnityArchitect.Platforms.Unity.Lifecycle` | `UnityArchitect.Platforms.Unity.Lifecycle.IUnityLifecycle` | event | public | ` abstractevent System.Action LowMemory { public add; public remove; }` | `Assets/UnityArchitect/Modules/Lifecycle/Runtime/Unity/IUnityLifecycle.cs` | `fresh-reference-candidate` |
| `api:afedbd6553a6500d1d9023c38abc899116fdc324eac8de4751bd9a510a9cf8ac` | `UnityArchitect.Platforms.Unity.Lifecycle` | `UnityArchitect.Platforms.Unity.Lifecycle.IUnityLifecycle` | event | public | ` abstractevent System.Action Quitting { public add; public remove; }` | `Assets/UnityArchitect/Modules/Lifecycle/Runtime/Unity/IUnityLifecycle.cs` | `fresh-reference-candidate` |
| `api:f013e7f89bb14d7a323606830e0d761c021f267fdd8065abb89145e19325c678` | `UnityArchitect.Platforms.Unity.Lifecycle` | `UnityArchitect.Platforms.Unity.Lifecycle.IUnityLifecycle` | event | public | ` abstractevent System.Action Updated { public add; public remove; }` | `Assets/UnityArchitect/Modules/Lifecycle/Runtime/Unity/IUnityLifecycle.cs` | `fresh-reference-candidate` |
| `api:3112ee7abbadd9538d23e425998addd788686e6d4d2b19f1b11418ff9b7d009f` | `UnityArchitect.Platforms.Unity.Lifecycle` | `UnityArchitect.Platforms.Unity.Lifecycle.IUnityLifecycle` | event | public | ` abstractevent System.Action&lt;System.Boolean&gt; FocusChanged { public add; public remove; }` | `Assets/UnityArchitect/Modules/Lifecycle/Runtime/Unity/IUnityLifecycle.cs` | `fresh-reference-candidate` |
| `api:b77a94054d8fe8f924a69f477c3d7bf7118f41239466722e351b95c5ed73d7aa` | `UnityArchitect.Platforms.Unity.Lifecycle` | `UnityArchitect.Platforms.Unity.Lifecycle.IUnityLifecycle` | event | public | ` abstractevent System.Action&lt;System.Boolean&gt; PauseChanged { public add; public remove; }` | `Assets/UnityArchitect/Modules/Lifecycle/Runtime/Unity/IUnityLifecycle.cs` | `fresh-reference-candidate` |
| `api:f3ae0cd52ccf112fb599876b90c8ef778aca8df77710887f106f190186f1833b` | `UnityArchitect.Platforms.Unity.Lifecycle` | `UnityArchitect.Platforms.Unity.Lifecycle.IUnityLifecycle` | property | public | ` abstractSystem.Boolean HasFocus { public get; }` | `Assets/UnityArchitect/Modules/Lifecycle/Runtime/Unity/IUnityLifecycle.cs` | `fresh-reference-candidate` |
| `api:b19e2b739f6403780eb49a5428fe9b14693fa72235d1c3132a8e23e07aaead6a` | `UnityArchitect.Platforms.Unity.Lifecycle` | `UnityArchitect.Platforms.Unity.Lifecycle.IUnityLifecycle` | property | public | ` abstractSystem.Boolean IsPaused { public get; }` | `Assets/UnityArchitect/Modules/Lifecycle/Runtime/Unity/IUnityLifecycle.cs` | `fresh-reference-candidate` |
| `api:ac9781e6506b389b4650615948e3dae3c49a1ead3ce39d414fc057077eef594b` | `UnityArchitect.Platforms.Unity.Lifecycle` | `UnityArchitect.Platforms.Unity.Lifecycle.IUnityLifecycle` | property | public | ` abstractSystem.Boolean IsQuitting { public get; }` | `Assets/UnityArchitect/Modules/Lifecycle/Runtime/Unity/IUnityLifecycle.cs` | `fresh-reference-candidate` |
| `api:3f659264bc74ae8cdd900fd7596872b9c6c24270d9442f7a43dcb40efc2311e3` | `UnityArchitect.Platforms.Unity.Lifecycle` | `UnityArchitect.Platforms.Unity.Lifecycle.IUnityLifecycle` | type | public | `public abstract interface UnityArchitect.Platforms.Unity.Lifecycle.IUnityLifecycle` | `Assets/UnityArchitect/Modules/Lifecycle/Runtime/Unity/IUnityLifecycle.cs` | `fresh-reference-candidate` |
| `api:a99412f328b10ff1374b4024c1f24ddbb9d23344b7b752a96adb00914948d096` | `UnityArchitect.Platforms.Unity.Lifecycle` | `UnityArchitect.Platforms.Unity.Lifecycle.UnityLifecycleModule` | constructor | public | `public ctor(UnityArchitect.Platforms.Unity.Bootstrap.UnityApplicationContext context)` | `Assets/UnityArchitect/Modules/Lifecycle/Runtime/Unity/UnityLifecycleModule.cs` | `fresh-reference-candidate` |
| `api:1a51effe6f912c499d4651352a877ce0e51fc491d97160c5e2cbadb8c5ac3213` | `UnityArchitect.Platforms.Unity.Lifecycle` | `UnityArchitect.Platforms.Unity.Lifecycle.UnityLifecycleModule` | method | public | `public sealed override System.Void ConfigureServices(UnityArchitect.Core.DependencyInjection.ServiceCollection services)` | `Assets/UnityArchitect/Modules/Lifecycle/Runtime/Unity/UnityLifecycleModule.cs` | `fresh-reference-candidate` |
| `api:70fc9cd2017c14530ca0502fd38cf8b5cc8956d3b8e741d6b1c727763f8006e3` | `UnityArchitect.Platforms.Unity.Lifecycle` | `UnityArchitect.Platforms.Unity.Lifecycle.UnityLifecycleModule` | property | public | ` sealed overrideSystem.Collections.Generic.IReadOnlyList&lt;System.Type&gt; Dependencies { public get; }` | `Assets/UnityArchitect/Modules/Lifecycle/Runtime/Unity/UnityLifecycleModule.cs` | `passive-owning-contract-review` |
| `api:c1d68e25c99b78cfb4fe93978f221a6c635260829b556798489ac0903eb036f3` | `UnityArchitect.Platforms.Unity.Lifecycle` | `UnityArchitect.Platforms.Unity.Lifecycle.UnityLifecycleModule` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Lifecycle.UnityLifecycleModule : UnityArchitect.Core.Modules.IModule` | `Assets/UnityArchitect/Modules/Lifecycle/Runtime/Unity/UnityLifecycleModule.cs` | `fresh-reference-candidate` |

## Deferred work

Promote individual APIs or this module only after the canonical coverage ledger records the owning contract and current evidence. Provider/device boundaries and missing candidates remain explicit; this generated file never changes those semantic decisions.
