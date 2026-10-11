---
document_id: "UA-MODULE-HAPTICS"
title: "Haptics"
document_type: "module"
status: "generated-current"
verification_level: "mixed-curated-and-inventory"
implementation_state: "Inventory Pending"
last_verified_at: "2026-10-11T15:45:17.6959450Z"
project_fingerprint: "17ac3d329d3e999454f75dbbb83d89eb94ea2d6bcad97fa5fe5840c48bea06ba"
source_scope:
  - ".agents/knowledge/foundation-public-api-inventory.json"
  - ".agents/knowledge/foundation-public-api-evidence-candidates.json"
  - ".agents/knowledge/module-public-api-coverage-ledger.md"
  - "Library/UnityArchitect/Architecture/manifest.json"
  - "Assets/UnityArchitect/Modules/Haptics/README.md"
---
# Haptics

Semantic haptics contracts, enable and rate-limit policy, and a main-thread-safe Unity mobile vibration provider for Unity Architect projects.

## Evidence classification

- Curated ledger status: **Inventory Pending**.
- Inventory campaign: `1`.
- Public types: **10**.
- Public API entries: **49**.
- API inventory proves surface identity only. Candidate references below are navigation evidence, not behavioral verification.
- Canonical operational guide: [Assets/UnityArchitect/Modules/Haptics/README.md](../../../Assets/UnityArchitect/Modules/Haptics/README.md).
- Coverage ledger: [module-public-api-coverage-ledger.md](../../../.agents/knowledge/module-public-api-coverage-ledger.md).

## Runtime composition records

| Module type | Assembly | Layer | Declared module dependencies | Status |
|---|---|---|---|---|
| `UnityArchitect.Platforms.Unity.Haptics.UnityHapticsModule` | `UnityArchitect.Platforms.Unity.Haptics` | Unity Adapter | — | Requires runtime composition |
| `UnityArchitect.Systems.Haptics.HapticsModule` | `UnityArchitect.Systems.Haptics` | Engine Independent | — | Captured |

## Assemblies and dependency boundary

| Assembly | Owner kind | Source mode | Types | APIs |
|---|---|---|---:|---:|
| `UnityArchitect.Platforms.Unity.Haptics` | module | compiled-metadata | 3 | 12 |
| `UnityArchitect.Systems.Haptics` | module | compiled-metadata | 7 | 37 |

Internal assembly references outside this owner:

- `UnityArchitect.Core`
- `UnityArchitect.Platforms.Unity.Threading`
- `UnityArchitect.Systems.Threading`

## Source and package adoption

Project-authored source boundaries observed in the inventory:

- `Assets/UnityArchitect/Modules/Haptics/Runtime`

Package specifications that include this owner's source:

| Package | Version | Description | Dependencies |
|---|---|---|---|
| `com.unityarchitect.haptics` | `0.1.0-beta.2` | Semantic haptics contracts, enable and rate-limit policy, and a main-thread-safe Unity mobile vibration provider for Unity Architect projects. | com.unityarchitect.core, com.unityarchitect.threading |

## Validation and lifecycle review boundary

| Candidate class | Count | Meaning |
|---|---:|---|
| `fresh-reference-candidate` | 6 | Fresh reference candidate |
| `missing` | 19 | No compiled-reference candidate |
| `passive-owning-contract-review` | 2 | Owning-contract review candidate |
| `provider-pending` | 0 | Provider/device review pending |
| `stale-reference-candidate` | 6 | Stale reference candidate |

Lifecycle-related types found by name (review candidates, not proof):

- None found by the bounded naming scan.

## Public API inventory

Each `api:<sha256>` value is a stable inventory identifier. Readiness is only a pointer to possible evidence.

| Stable API ID | Assembly | Declaring type | Kind | Visibility | Signature | Source | Readiness |
|---|---|---|---|---|---|---|---|
| `api:d892098e630bd0a62460322549f45bde25109376d45af704c66bf4ff47065bb3` | `UnityArchitect.Platforms.Unity.Haptics` | `UnityArchitect.Platforms.Unity.Haptics.HapticsConfig` | constructor | public | `public ctor()` | `Assets/UnityArchitect/Modules/Haptics/Runtime/Unity/HapticsConfig.cs` | `missing` |
| `api:c5499e100cdf26639dda95316f61f4b6f4f102151ff18de9669e395c10ef52c0` | `UnityArchitect.Platforms.Unity.Haptics` | `UnityArchitect.Platforms.Unity.Haptics.HapticsConfig` | method | public | `public System.Void Validate()` | `Assets/UnityArchitect/Modules/Haptics/Runtime/Unity/HapticsConfig.cs` | `fresh-reference-candidate` |
| `api:25d8e323a57dc94e30a0f8e514b5c07010c63ba2e194c448059cbbda49e0f23d` | `UnityArchitect.Platforms.Unity.Haptics` | `UnityArchitect.Platforms.Unity.Haptics.HapticsConfig` | method | public | `public UnityArchitect.Systems.Haptics.HapticsOptions CreateOptions()` | `Assets/UnityArchitect/Modules/Haptics/Runtime/Unity/HapticsConfig.cs` | `missing` |
| `api:ab8c198d0ccbbfe80c92bb6f5e166cf55006e76a23e652558c5cfd8790d472c3` | `UnityArchitect.Platforms.Unity.Haptics` | `UnityArchitect.Platforms.Unity.Haptics.HapticsConfig` | property | public | `System.Boolean EnabledByDefault { public get; }` | `Assets/UnityArchitect/Modules/Haptics/Runtime/Unity/HapticsConfig.cs` | `passive-owning-contract-review` |
| `api:ff7e5ca7df70bbad2991e3b3e70c5ec9000adb25417b6470f21d677613715ad1` | `UnityArchitect.Platforms.Unity.Haptics` | `UnityArchitect.Platforms.Unity.Haptics.HapticsConfig` | property | public | `System.Single MinimumIntervalSeconds { public get; }` | `Assets/UnityArchitect/Modules/Haptics/Runtime/Unity/HapticsConfig.cs` | `passive-owning-contract-review` |
| `api:6f760f0c0644e05c4e65d4f362d39316e30d2bf5901b4690c29c47208ab4375f` | `UnityArchitect.Platforms.Unity.Haptics` | `UnityArchitect.Platforms.Unity.Haptics.HapticsConfig` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Haptics.HapticsConfig : UnityEngine.ScriptableObject` | `Assets/UnityArchitect/Modules/Haptics/Runtime/Unity/HapticsConfig.cs` | `fresh-reference-candidate` |
| `api:3e093983ea8f53e673fafb8f1dec5cb280180f4ef1e6a21fe74857d2caa73205` | `UnityArchitect.Platforms.Unity.Haptics` | `UnityArchitect.Platforms.Unity.Haptics.UnityHapticsModule` | constructor | public | `public ctor(UnityArchitect.Platforms.Unity.Haptics.HapticsConfig config)` | `Assets/UnityArchitect/Modules/Haptics/Runtime/Unity/UnityHapticsModule.cs` | `missing` |
| `api:a10631d19aa82069d6813c04c732c304e71145ae7126b3cde01fe16565ce88aa` | `UnityArchitect.Platforms.Unity.Haptics` | `UnityArchitect.Platforms.Unity.Haptics.UnityHapticsModule` | method | public | `public sealed override System.Void ConfigureServices(UnityArchitect.Core.DependencyInjection.ServiceCollection services)` | `Assets/UnityArchitect/Modules/Haptics/Runtime/Unity/UnityHapticsModule.cs` | `missing` |
| `api:37add84b3c1ab684b5e4b85cacf3c26bf151c6e9266ba7f4f07294342f6b6fd2` | `UnityArchitect.Platforms.Unity.Haptics` | `UnityArchitect.Platforms.Unity.Haptics.UnityHapticsModule` | property | public | ` sealed overrideSystem.Collections.Generic.IReadOnlyList&lt;System.Type&gt; Dependencies { public get; }` | `Assets/UnityArchitect/Modules/Haptics/Runtime/Unity/UnityHapticsModule.cs` | `missing` |
| `api:71e5e625679a5be9aea36862796c749bada9fba2c7c32b774ac1f1b27c0e197a` | `UnityArchitect.Platforms.Unity.Haptics` | `UnityArchitect.Platforms.Unity.Haptics.UnityHapticsModule` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Haptics.UnityHapticsModule : UnityArchitect.Core.Modules.IModule` | `Assets/UnityArchitect/Modules/Haptics/Runtime/Unity/UnityHapticsModule.cs` | `missing` |
| `api:0b60a1303d845b7553049ebf55d5c5695904c74390842e5f6e410b417b5a9992` | `UnityArchitect.Platforms.Unity.Haptics` | `UnityArchitect.Platforms.Unity.Haptics.UnityHapticsServiceCollectionExtensions` | method | public | `public static UnityArchitect.Core.DependencyInjection.ServiceCollection AddUnityHaptics(UnityArchitect.Core.DependencyInjection.ServiceCollection services, UnityArchitect.Platforms.Unity.Haptics.HapticsConfig config)` | `Assets/UnityArchitect/Modules/Haptics/Runtime/Unity/UnityHapticsServiceCollectionExtensions.cs` | `fresh-reference-candidate` |
| `api:28de512dc6499923f69ec1aea51568466f07fa0b21f76e08bf9d382e435a3820` | `UnityArchitect.Platforms.Unity.Haptics` | `UnityArchitect.Platforms.Unity.Haptics.UnityHapticsServiceCollectionExtensions` | type | public | `public static class UnityArchitect.Platforms.Unity.Haptics.UnityHapticsServiceCollectionExtensions` | `Assets/UnityArchitect/Modules/Haptics/Runtime/Unity/UnityHapticsServiceCollectionExtensions.cs` | `fresh-reference-candidate` |
| `api:55ba4d4f587444f6c4effd1f0dca3e6c7d5241663e286aeaea35a28ff3fe19c0` | `UnityArchitect.Systems.Haptics` | `UnityArchitect.Systems.Haptics.HapticCapabilities` | enum-value | public | `public static const UnityArchitect.Systems.Haptics.HapticCapabilities Basic = 1` | `` | `stale-passive-owning-contract-review` |
| `api:3454fb8198c85374a538a1991a2c39dde431d50d36b06717c598b6a8263a3c07` | `UnityArchitect.Systems.Haptics` | `UnityArchitect.Systems.Haptics.HapticCapabilities` | enum-value | public | `public static const UnityArchitect.Systems.Haptics.HapticCapabilities None = 0` | `` | `stale-passive-owning-contract-review` |
| `api:253b65a534ef631239f8cdac9aa3ed4bf4483fed37dd5ec30e9ece1069e30cf6` | `UnityArchitect.Systems.Haptics` | `UnityArchitect.Systems.Haptics.HapticCapabilities` | enum-value | public | `public static const UnityArchitect.Systems.Haptics.HapticCapabilities SemanticPatterns = 2` | `` | `stale-passive-owning-contract-review` |
| `api:e89b4c9aedf982076f6b8eaacc47386f63688c3f1dcbfd30ac2baf4704c56170` | `UnityArchitect.Systems.Haptics` | `UnityArchitect.Systems.Haptics.HapticCapabilities` | type | public | `public sealed enum UnityArchitect.Systems.Haptics.HapticCapabilities` | `` | `stale-reference-candidate` |
| `api:11aa65da8b362aa8dc3c912a18bfad43c26f02e3f90cc2edc4c91f0c613e81d0` | `UnityArchitect.Systems.Haptics` | `UnityArchitect.Systems.Haptics.HapticPattern` | enum-value | public | `public static const UnityArchitect.Systems.Haptics.HapticPattern Error = 6` | `` | `stale-passive-owning-contract-review` |
| `api:167aaa8e3ae26a901f6446ccb6476e9d555871fe33b8f412256fe942cb33343f` | `UnityArchitect.Systems.Haptics` | `UnityArchitect.Systems.Haptics.HapticPattern` | enum-value | public | `public static const UnityArchitect.Systems.Haptics.HapticPattern Heavy = 3` | `` | `stale-passive-owning-contract-review` |
| `api:d95bb56a37a8ac8d1e73696f1fdf4eb6328253eee34d335b05078b7bba57db8c` | `UnityArchitect.Systems.Haptics` | `UnityArchitect.Systems.Haptics.HapticPattern` | enum-value | public | `public static const UnityArchitect.Systems.Haptics.HapticPattern Light = 1` | `` | `stale-passive-owning-contract-review` |
| `api:8030ec6fc35766fbe1bbf9c6a53986fb0e8ad75afdc09db756e9d7b8905670d0` | `UnityArchitect.Systems.Haptics` | `UnityArchitect.Systems.Haptics.HapticPattern` | enum-value | public | `public static const UnityArchitect.Systems.Haptics.HapticPattern Medium = 2` | `` | `stale-passive-owning-contract-review` |
| `api:ad1991b58b170bfacdb1bc45bad8d8b4a0702cf5397724b90901b8e39d189683` | `UnityArchitect.Systems.Haptics` | `UnityArchitect.Systems.Haptics.HapticPattern` | enum-value | public | `public static const UnityArchitect.Systems.Haptics.HapticPattern Selection = 0` | `` | `stale-passive-owning-contract-review` |
| `api:eb7058bfda9f6e69df1b2c7c77685264ae62c2b2a8b59c21639a98a7eec5ef2f` | `UnityArchitect.Systems.Haptics` | `UnityArchitect.Systems.Haptics.HapticPattern` | enum-value | public | `public static const UnityArchitect.Systems.Haptics.HapticPattern Success = 4` | `` | `stale-passive-owning-contract-review` |
| `api:3c35f31361a45e9bb443c870011ea6e634bedfee45feff04957bcb4b4d682510` | `UnityArchitect.Systems.Haptics` | `UnityArchitect.Systems.Haptics.HapticPattern` | enum-value | public | `public static const UnityArchitect.Systems.Haptics.HapticPattern Warning = 5` | `` | `stale-passive-owning-contract-review` |
| `api:0a094ad64af3da3422d121350219f5486a9f99946e3dca537d8aecd3649b8790` | `UnityArchitect.Systems.Haptics` | `UnityArchitect.Systems.Haptics.HapticPattern` | type | public | `public sealed enum UnityArchitect.Systems.Haptics.HapticPattern` | `` | `stale-reference-candidate` |
| `api:0dddaa5faf71780886a3ac907c72df6694d183daafb84c3f690af35a6a71ce36` | `UnityArchitect.Systems.Haptics` | `UnityArchitect.Systems.Haptics.HapticPlayResult` | enum-value | public | `public static const UnityArchitect.Systems.Haptics.HapticPlayResult Disabled = 1` | `` | `stale-passive-owning-contract-review` |
| `api:7c19b279fc66229392aa8c0eb56762ca1878b9cb846cef42aaccba365111bb64` | `UnityArchitect.Systems.Haptics` | `UnityArchitect.Systems.Haptics.HapticPlayResult` | enum-value | public | `public static const UnityArchitect.Systems.Haptics.HapticPlayResult Failed = 5` | `` | `stale-passive-owning-contract-review` |
| `api:faf2787ced391a955bc71205424df3831455422ada8c77366d351f734c810094` | `UnityArchitect.Systems.Haptics` | `UnityArchitect.Systems.Haptics.HapticPlayResult` | enum-value | public | `public static const UnityArchitect.Systems.Haptics.HapticPlayResult Played = 0` | `` | `stale-passive-owning-contract-review` |
| `api:4a2f9b2c808034b30a0451fc69361147631a10acec21546fb492e80c6f6a1e4a` | `UnityArchitect.Systems.Haptics` | `UnityArchitect.Systems.Haptics.HapticPlayResult` | enum-value | public | `public static const UnityArchitect.Systems.Haptics.HapticPlayResult RateLimited = 3` | `` | `stale-passive-owning-contract-review` |
| `api:d84af713adbd482c492ab0ec1eac5f403e6ddefe2c71f1a44114ec31d3302bb4` | `UnityArchitect.Systems.Haptics` | `UnityArchitect.Systems.Haptics.HapticPlayResult` | enum-value | public | `public static const UnityArchitect.Systems.Haptics.HapticPlayResult Unsupported = 2` | `` | `stale-passive-owning-contract-review` |
| `api:795f80f34a8ae64aa1a8cee750c689af9a6453b0f40ab1257b27c5938e157c6e` | `UnityArchitect.Systems.Haptics` | `UnityArchitect.Systems.Haptics.HapticPlayResult` | enum-value | public | `public static const UnityArchitect.Systems.Haptics.HapticPlayResult WrongThread = 4` | `` | `stale-passive-owning-contract-review` |
| `api:981515002e628899a814aa5eca26e2d3c2581d21156b76586f6a88f5ea5ed4f0` | `UnityArchitect.Systems.Haptics` | `UnityArchitect.Systems.Haptics.HapticPlayResult` | type | public | `public sealed enum UnityArchitect.Systems.Haptics.HapticPlayResult` | `` | `stale-reference-candidate` |
| `api:896b28b02b160951147fc58b4f7cc3946d1b444009b1c4586f708eeb72835e36` | `UnityArchitect.Systems.Haptics` | `UnityArchitect.Systems.Haptics.HapticsModule` | constructor | public | `public ctor()` | `Assets/UnityArchitect/Modules/Haptics/Runtime/Domain/HapticsModule.cs` | `missing` |
| `api:81d368fd729b0505b9a6cb3e6c5d4fca5b4179b0b35aa7f3985b19f32f4220fa` | `UnityArchitect.Systems.Haptics` | `UnityArchitect.Systems.Haptics.HapticsModule` | method | public | `public sealed override System.Void ConfigureServices(UnityArchitect.Core.DependencyInjection.ServiceCollection services)` | `Assets/UnityArchitect/Modules/Haptics/Runtime/Domain/HapticsModule.cs` | `missing` |
| `api:68db19399d4a941905e4de050f9d84f4847436eccab562cc41f1fb1205f9b28d` | `UnityArchitect.Systems.Haptics` | `UnityArchitect.Systems.Haptics.HapticsModule` | property | public | ` sealed overrideSystem.Collections.Generic.IReadOnlyList&lt;System.Type&gt; Dependencies { public get; }` | `Assets/UnityArchitect/Modules/Haptics/Runtime/Domain/HapticsModule.cs` | `missing` |
| `api:6010bf54e09010398f745361d56cf57539b31d77f9e3fe816c9adfe9a91c6fad` | `UnityArchitect.Systems.Haptics` | `UnityArchitect.Systems.Haptics.HapticsModule` | type | public | `public sealed class UnityArchitect.Systems.Haptics.HapticsModule : UnityArchitect.Core.Modules.IModule` | `Assets/UnityArchitect/Modules/Haptics/Runtime/Domain/HapticsModule.cs` | `missing` |
| `api:0b1ae982d618d8b028ffe8a12465f0581588aa84b91441ca5e2f8ed7a870d6e6` | `UnityArchitect.Systems.Haptics` | `UnityArchitect.Systems.Haptics.HapticsOptions` | constructor | public | `public ctor(System.Boolean enabledByDefault = true, System.Single minimumIntervalSeconds = 0.05)` | `Assets/UnityArchitect/Modules/Haptics/Runtime/Domain/HapticsOptions.cs` | `missing` |
| `api:020c07931bbb71c873ef05bf192df0dc5c777e7f409d04d710c9808fd31b1c29` | `UnityArchitect.Systems.Haptics` | `UnityArchitect.Systems.Haptics.HapticsOptions` | field | public | `public static const System.Single DefaultMinimumIntervalSeconds = 0.05` | `Assets/UnityArchitect/Modules/Haptics/Runtime/Domain/HapticsOptions.cs` | `missing` |
| `api:22e8ee1d2934d96b003817dd26eed6b1e2cd42d531784db6757895a3af2fdb58` | `UnityArchitect.Systems.Haptics` | `UnityArchitect.Systems.Haptics.HapticsOptions` | field | public | `public static const System.Single MaximumIntervalSeconds = 10` | `Assets/UnityArchitect/Modules/Haptics/Runtime/Domain/HapticsOptions.cs` | `missing` |
| `api:392799ffd962e9f10d6c54c7d58b4c590b98da4ddedc20d1f783313a4fc9d256` | `UnityArchitect.Systems.Haptics` | `UnityArchitect.Systems.Haptics.HapticsOptions` | property | public | `System.Boolean EnabledByDefault { public get; }` | `Assets/UnityArchitect/Modules/Haptics/Runtime/Domain/HapticsOptions.cs` | `missing` |
| `api:d69e7b33198506c83e97c965afd5764931caf4d16342abebecc04a23815e234e` | `UnityArchitect.Systems.Haptics` | `UnityArchitect.Systems.Haptics.HapticsOptions` | property | public | `System.Single MinimumIntervalSeconds { public get; }` | `Assets/UnityArchitect/Modules/Haptics/Runtime/Domain/HapticsOptions.cs` | `missing` |
| `api:b5a0d82245297b0ac58cb1d676e982e1da0d32e068f2d240482d4d06ac536960` | `UnityArchitect.Systems.Haptics` | `UnityArchitect.Systems.Haptics.HapticsOptions` | type | public | `public sealed class UnityArchitect.Systems.Haptics.HapticsOptions` | `Assets/UnityArchitect/Modules/Haptics/Runtime/Domain/HapticsOptions.cs` | `missing` |
| `api:eed54606c97cf74158d699896064792e0f1fe67157e3fa0c40913c11ceace3ca` | `UnityArchitect.Systems.Haptics` | `UnityArchitect.Systems.Haptics.IHapticsProvider` | method | public | `public abstract UnityArchitect.Systems.Haptics.HapticPlayResult TryPlay(UnityArchitect.Systems.Haptics.HapticPattern pattern)` | `Assets/UnityArchitect/Modules/Haptics/Runtime/Domain/IHapticsProvider.cs` | `missing` |
| `api:06d9c22058915779297c166a1adc32d6f6819f8b9400dfa4917a958e16f5009a` | `UnityArchitect.Systems.Haptics` | `UnityArchitect.Systems.Haptics.IHapticsProvider` | property | public | ` abstractUnityArchitect.Systems.Haptics.HapticCapabilities Capabilities { public get; }` | `Assets/UnityArchitect/Modules/Haptics/Runtime/Domain/IHapticsProvider.cs` | `missing` |
| `api:14b7258fb5309d402d40ade87abe3b21a13cb93fb6f75e39f1f254c154379579` | `UnityArchitect.Systems.Haptics` | `UnityArchitect.Systems.Haptics.IHapticsProvider` | type | public | `public abstract interface UnityArchitect.Systems.Haptics.IHapticsProvider` | `Assets/UnityArchitect/Modules/Haptics/Runtime/Domain/IHapticsProvider.cs` | `missing` |
| `api:8892279a391ec3cad80b6c2152829f1ea02d0051fbd601b7b5eab220ab17d67c` | `UnityArchitect.Systems.Haptics` | `UnityArchitect.Systems.Haptics.IHapticsService` | method | public | `public abstract System.Void SetEnabled(System.Boolean enabled)` | `Assets/UnityArchitect/Modules/Haptics/Runtime/Domain/IHapticsService.cs` | `fresh-reference-candidate` |
| `api:4ded9cd307064033f67704bee07343a7e58cf0eae5642aefb2db96921611ffad` | `UnityArchitect.Systems.Haptics` | `UnityArchitect.Systems.Haptics.IHapticsService` | method | public | `public abstract UnityArchitect.Systems.Haptics.HapticPlayResult TryPlay(UnityArchitect.Systems.Haptics.HapticPattern pattern)` | `Assets/UnityArchitect/Modules/Haptics/Runtime/Domain/IHapticsService.cs` | `stale-reference-candidate` |
| `api:432a8cfa6ec637209eb031c67610655c736fd178bc7b81bce7cfc611553b2613` | `UnityArchitect.Systems.Haptics` | `UnityArchitect.Systems.Haptics.IHapticsService` | property | public | ` abstractSystem.Boolean IsEnabled { public get; }` | `Assets/UnityArchitect/Modules/Haptics/Runtime/Domain/IHapticsService.cs` | `stale-reference-candidate` |
| `api:80850e42cdf4014711e545f5063d1ee79ead3a795eb3442c415bc0826061d1d7` | `UnityArchitect.Systems.Haptics` | `UnityArchitect.Systems.Haptics.IHapticsService` | property | public | ` abstractUnityArchitect.Systems.Haptics.HapticCapabilities Capabilities { public get; }` | `Assets/UnityArchitect/Modules/Haptics/Runtime/Domain/IHapticsService.cs` | `stale-reference-candidate` |
| `api:524e5fffa94784cc72ddeaced396ded1ae6f828e8d376e6d393f7c08037efbfc` | `UnityArchitect.Systems.Haptics` | `UnityArchitect.Systems.Haptics.IHapticsService` | type | public | `public abstract interface UnityArchitect.Systems.Haptics.IHapticsService` | `Assets/UnityArchitect/Modules/Haptics/Runtime/Domain/IHapticsService.cs` | `fresh-reference-candidate` |

## Deferred work

Promote individual APIs or this module only after the canonical coverage ledger records the owning contract and current evidence. Provider/device boundaries and missing candidates remain explicit; this generated file never changes those semantic decisions.
