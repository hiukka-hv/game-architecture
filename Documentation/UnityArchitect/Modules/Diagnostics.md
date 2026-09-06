---
document_id: "UA-MODULE-DIAGNOSTICS"
title: "Diagnostics"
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
  - "Assets/UnityArchitect/Modules/Diagnostics/README.md"
---
# Diagnostics

Diagnostics supplies the Unity runtime host for the engine-independent debug page contracts in `UnityArchitect.Core.Diagnostics`. Projects own their page providers and register only recurring workflows that are useful during development or on-device QA.

## Evidence classification

- Curated ledger status: **Inventory Pending**.
- Inventory campaign: `6`.
- Public types: **2**.
- Public API entries: **12**.
- API inventory proves surface identity only. Candidate references below are navigation evidence, not behavioral verification.
- Canonical operational guide: [Assets/UnityArchitect/Modules/Diagnostics/README.md](../../../Assets/UnityArchitect/Modules/Diagnostics/README.md).
- Coverage ledger: [module-public-api-coverage-ledger.md](../../../.agents/knowledge/module-public-api-coverage-ledger.md).

## Runtime composition records

No `IModule` composition record is attributed to this owner in the manifest. This can be valid for a Game-owned shell or a contract-only surface.

## Assemblies and dependency boundary

| Assembly | Owner kind | Source mode | Types | APIs |
|---|---|---|---:|---:|
| `UnityArchitect.Platforms.Unity.Diagnostics` | module | compiled-metadata | 2 | 12 |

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
| `fresh-reference-candidate` | 5 | Fresh reference candidate |
| `missing` | 3 | No compiled-reference candidate |
| `passive-owning-contract-review` | 4 | Owning-contract review candidate |
| `provider-pending` | 0 | Provider/device review pending |
| `stale-reference-candidate` | 0 | Stale reference candidate |

Lifecycle-related types found by name (review candidates, not proof):

- `UnityArchitect.Platforms.Unity.Diagnostics.RuntimeDebugConfig`
- `UnityArchitect.Platforms.Unity.Diagnostics.UnityRuntimeDebugHost`

## Public API inventory

Each `api:<sha256>` value is a stable inventory identifier. Readiness is only a pointer to possible evidence.

| Stable API ID | Assembly | Declaring type | Kind | Visibility | Signature | Source | Readiness |
|---|---|---|---|---|---|---|---|
| `api:d5ac55f8645394fecadc2685368c3cd7bbdfd37090aab538518c3f52b93054c5` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.RuntimeDebugConfig` | constructor | public | `public ctor()` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/RuntimeDebugConfig.cs` | `missing` |
| `api:8ef804572f5e991f414388e90a69b7c482f81473df37724669576da1b9bd7e8a` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.RuntimeDebugConfig` | method | public | `public System.Boolean ShouldEnable()` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/RuntimeDebugConfig.cs` | `fresh-reference-candidate` |
| `api:eabe4d1cb7c54d200e9c30b2fa4a7c91c0a4d699ba73c3a1e318fe042b21cfa7` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.RuntimeDebugConfig` | method | public | `public System.Void Validate()` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/RuntimeDebugConfig.cs` | `fresh-reference-candidate` |
| `api:89f26db8be8a90f0c713d00c30c3cf88c5485b595696a50648e9e3387178b4fb` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.RuntimeDebugConfig` | property | public | `System.Boolean ShowPerformanceSummary { public get; }` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/RuntimeDebugConfig.cs` | `passive-owning-contract-review` |
| `api:2acf58a4a316f9f9c8703b25a58d3718c69c68e747a2c287906a543100471f99` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.RuntimeDebugConfig` | property | public | `System.Boolean StartOpen { public get; }` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/RuntimeDebugConfig.cs` | `passive-owning-contract-review` |
| `api:ac022985e120fb4eaff89e87af95509cffe83f8102e7a9ced16ab5c273481d85` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.RuntimeDebugConfig` | property | public | `System.Single RefreshInterval { public get; }` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/RuntimeDebugConfig.cs` | `passive-owning-contract-review` |
| `api:0b767f61498dd972869549ee592a1ff67bac00f677ebab075b35e44b296ff9e5` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.RuntimeDebugConfig` | property | public | `System.Single UiScale { public get; }` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/RuntimeDebugConfig.cs` | `passive-owning-contract-review` |
| `api:e7eacd275d7c74ce77f8483cdaf9df02891f38233656e45172d84f037dc78d68` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.RuntimeDebugConfig` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Diagnostics.RuntimeDebugConfig : UnityEngine.ScriptableObject` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/RuntimeDebugConfig.cs` | `fresh-reference-candidate` |
| `api:ec740e3c5f4347bf29eac13f14d3b0eb5722fadd64a4c1698384eb240e5c614a` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.UnityRuntimeDebugHost` | constructor | public | `public ctor()` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/UnityRuntimeDebugHost.cs` | `missing` |
| `api:8f443734c4b3cdfc0be074dc00a839bc3715421379e0708fc7e01c7324f644eb` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.UnityRuntimeDebugHost` | method | public | `public System.Void Configure(UnityArchitect.Platforms.Unity.Diagnostics.RuntimeDebugConfig config)` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/UnityRuntimeDebugHost.cs` | `fresh-reference-candidate` |
| `api:6e67bd89a13b1acfb508cc90fe77664306a00b225fdcd9655a642184c45a43e5` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.UnityRuntimeDebugHost` | method | public | `public sealed override System.Void Initialize(System.IServiceProvider serviceProvider)` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/UnityRuntimeDebugHost.cs` | `missing` |
| `api:5b72866078ef76b394ad4b4398ec2351b0607402eccf52fac719a3f889ccf8d8` | `UnityArchitect.Platforms.Unity.Diagnostics` | `UnityArchitect.Platforms.Unity.Diagnostics.UnityRuntimeDebugHost` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Diagnostics.UnityRuntimeDebugHost : UnityEngine.MonoBehaviour, UnityArchitect.Platforms.Unity.Bootstrap.IUnityApplicationConsumer` | `Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/UnityRuntimeDebugHost.cs` | `fresh-reference-candidate` |

## Deferred work

Promote individual APIs or this module only after the canonical coverage ledger records the owning contract and current evidence. Provider/device boundaries and missing candidates remain explicit; this generated file never changes those semantic decisions.
