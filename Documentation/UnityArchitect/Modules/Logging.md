---
document_id: "UA-MODULE-LOGGING"
title: "Logging"
document_type: "module"
status: "generated-current"
verification_level: "mixed-curated-and-inventory"
implementation_state: "Runtime Verified"
last_verified_at: "2026-11-30T15:31:35.8769130Z"
project_fingerprint: "a540e37557cc688d1ad21f3eb5877c13f4833c5212f7a8746d87349e4642ebf0"
source_scope:
  - ".agents/knowledge/foundation-public-api-inventory.json"
  - ".agents/knowledge/foundation-public-api-evidence-candidates.json"
  - ".agents/knowledge/module-public-api-coverage-ledger.md"
  - "Library/UnityArchitect/Architecture/manifest.json"
  - "Assets/UnityArchitect/Modules/Logging/README.md"
---
# Logging

Engine-independent logging contracts, Unity console output, optional data-driven filtering, and focused Editor validation for Unity Architect projects.

## Evidence classification

- Curated ledger status: **Runtime Verified**.
- Inventory campaign: `1`.
- Public types: **5**.
- Public API entries: **41**.
- API inventory proves surface identity only. Candidate references below are navigation evidence, not behavioral verification.
- Canonical operational guide: [Assets/UnityArchitect/Modules/Logging/README.md](../../../Assets/UnityArchitect/Modules/Logging/README.md).
- Coverage ledger: [module-public-api-coverage-ledger.md](../../../.agents/knowledge/module-public-api-coverage-ledger.md).

## Runtime composition records

| Module type | Assembly | Layer | Declared module dependencies | Status |
|---|---|---|---|---|
| `UnityArchitect.Platforms.Unity.Logging.UnityLoggingModule` | `UnityArchitect.Platforms.Unity.Logging` | Unity Adapter | — | Captured |

## Assemblies and dependency boundary

| Assembly | Owner kind | Source mode | Types | APIs |
|---|---|---|---:|---:|
| `UnityArchitect.Platforms.Unity.Logging` | module | compiled-metadata | 2 | 18 |
| `UnityArchitect.Platforms.Unity.Logging.Editor` | module | compiled-metadata | 0 | 0 |
| `UnityArchitect.Systems.Logging` | module | compiled-metadata | 3 | 23 |

Internal assembly references outside this owner:

- `UnityArchitect.Core`
- `UnityArchitect.Platforms.Unity.EditorUi`

## Source and package adoption

Project-authored source boundaries observed in the inventory:

- `Assets/UnityArchitect/Modules/Logging/Runtime`

Package specifications that include this owner's source:

| Package | Version | Description | Dependencies |
|---|---|---|---|
| `com.unityarchitect.logging` | `0.1.0-beta.2` | Engine-independent logging contracts, Unity console output, optional data-driven filtering, and focused Editor validation for Unity Architect projects. | com.unityarchitect.core, com.unityarchitect.editor-ui |

## Validation and lifecycle review boundary

| Candidate class | Count | Meaning |
|---|---:|---|
| `fresh-reference-candidate` | 28 | Fresh reference candidate |
| `missing` | 2 | No compiled-reference candidate |
| `passive-owning-contract-review` | 11 | Owning-contract review candidate |
| `provider-pending` | 0 | Provider/device review pending |
| `stale-reference-candidate` | 0 | Stale reference candidate |

Lifecycle-related types found by name (review candidates, not proof):

- `UnityArchitect.Platforms.Unity.Logging.LogConfig`

## Public API inventory

Each `api:<sha256>` value is a stable inventory identifier. Readiness is only a pointer to possible evidence.

| Stable API ID | Assembly | Declaring type | Kind | Visibility | Signature | Source | Readiness |
|---|---|---|---|---|---|---|---|
| `api:227bc8433ddfdbf020abca13cca1e4d433ba15755ff7633bc0ade54230624f93` | `UnityArchitect.Platforms.Unity.Logging` | `UnityArchitect.Platforms.Unity.Logging.LogConfig` | constructor | public | `public ctor()` | `Assets/UnityArchitect/Modules/Logging/Runtime/Unity/LogConfig.cs` | `missing` |
| `api:40fedf469891d71c87ce7d9cbf0e310e1aed03951da27139b47675f79a22e277` | `UnityArchitect.Platforms.Unity.Logging` | `UnityArchitect.Platforms.Unity.Logging.LogConfig` | method | public | `public System.Boolean HasEnabledLevelBelow(UnityArchitect.Systems.Logging.LogLevel minimumLevel)` | `Assets/UnityArchitect/Modules/Logging/Runtime/Unity/LogConfig.cs` | `fresh-reference-candidate` |
| `api:a8c5297192ac08c889ff4b0dc0799c2f64cb8472f91f67becf3d5cf1ca578d5f` | `UnityArchitect.Platforms.Unity.Logging` | `UnityArchitect.Platforms.Unity.Logging.LogConfig` | method | public | `public System.Boolean IsEnabled(UnityArchitect.Systems.Logging.LogLevel level)` | `Assets/UnityArchitect/Modules/Logging/Runtime/Unity/LogConfig.cs` | `fresh-reference-candidate` |
| `api:eea2d69160297078eea3bb6caf4fa75c03a01a6ab0cf17048081bc6a792d39d6` | `UnityArchitect.Platforms.Unity.Logging` | `UnityArchitect.Platforms.Unity.Logging.LogConfig` | method | public | `public System.Boolean IsEnabled(UnityArchitect.Systems.Logging.LogLevel level, System.Boolean isDevelopmentPlayer)` | `Assets/UnityArchitect/Modules/Logging/Runtime/Unity/LogConfig.cs` | `fresh-reference-candidate` |
| `api:1225c73c6cc09462b8da1eb6e62491b8f1f728ae9b1c44b813182ceb8397fcae` | `UnityArchitect.Platforms.Unity.Logging` | `UnityArchitect.Platforms.Unity.Logging.LogConfig` | method | public | `public System.String GetLevelTag(UnityArchitect.Systems.Logging.LogLevel level)` | `Assets/UnityArchitect/Modules/Logging/Runtime/Unity/LogConfig.cs` | `fresh-reference-candidate` |
| `api:dceafb88ab998508fbd86c7a357252f626c3fe3008802c26cc7a8b4284b8362a` | `UnityArchitect.Platforms.Unity.Logging` | `UnityArchitect.Platforms.Unity.Logging.LogConfig` | method | public | `public System.String GetPlainPrefix(UnityArchitect.Systems.Logging.LogLevel level)` | `Assets/UnityArchitect/Modules/Logging/Runtime/Unity/LogConfig.cs` | `fresh-reference-candidate` |
| `api:d250b6480ea45e96a05eec92876effb53fe844e7de7b7cb41b0a24c501cf232f` | `UnityArchitect.Platforms.Unity.Logging` | `UnityArchitect.Platforms.Unity.Logging.LogConfig` | method | public | `public UnityEngine.Color GetEditorColor(UnityArchitect.Systems.Logging.LogLevel level)` | `Assets/UnityArchitect/Modules/Logging/Runtime/Unity/LogConfig.cs` | `fresh-reference-candidate` |
| `api:e4c438be4552ea2792d2ab5b7d7bd562afc655d5fbae6f5b391e80916d00bd0e` | `UnityArchitect.Platforms.Unity.Logging` | `UnityArchitect.Platforms.Unity.Logging.LogConfig` | property | public | `System.Boolean EnableAllLogs { public get; }` | `Assets/UnityArchitect/Modules/Logging/Runtime/Unity/LogConfig.cs` | `passive-owning-contract-review` |
| `api:e951ae945ee8da9513e70a4f092d057cbf2818e2bd892391ba4d9bc9fcb9d2ff` | `UnityArchitect.Platforms.Unity.Logging` | `UnityArchitect.Platforms.Unity.Logging.LogConfig` | property | public | `System.Boolean EnableEditorColors { public get; }` | `Assets/UnityArchitect/Modules/Logging/Runtime/Unity/LogConfig.cs` | `passive-owning-contract-review` |
| `api:03c689f3864c3f438e4b7a51cf9efaf671e5228ce9ff979139822a1301de46c3` | `UnityArchitect.Platforms.Unity.Logging` | `UnityArchitect.Platforms.Unity.Logging.LogConfig` | property | public | `System.Boolean LoggingEnabled { public get; }` | `Assets/UnityArchitect/Modules/Logging/Runtime/Unity/LogConfig.cs` | `passive-owning-contract-review` |
| `api:3ca7774c9bd1b59319914589f6b0cefda18cd2ae75b4097fe380e5f17d4e9f96` | `UnityArchitect.Platforms.Unity.Logging` | `UnityArchitect.Platforms.Unity.Logging.LogConfig` | property | public | `System.String SourceTag { public get; }` | `Assets/UnityArchitect/Modules/Logging/Runtime/Unity/LogConfig.cs` | `passive-owning-contract-review` |
| `api:ce0a491ef5aca51fc9bfd208612aa883fe1f2a3a09996ce415a1913d3c37598f` | `UnityArchitect.Platforms.Unity.Logging` | `UnityArchitect.Platforms.Unity.Logging.LogConfig` | property | public | `UnityArchitect.Systems.Logging.LogLevel ReleaseMinimumLevel { public get; }` | `Assets/UnityArchitect/Modules/Logging/Runtime/Unity/LogConfig.cs` | `fresh-reference-candidate` |
| `api:833895fcb468be4f076cf92db1d335356ffcf8895111156cea6624b79d653307` | `UnityArchitect.Platforms.Unity.Logging` | `UnityArchitect.Platforms.Unity.Logging.LogConfig` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Logging.LogConfig : UnityEngine.ScriptableObject` | `Assets/UnityArchitect/Modules/Logging/Runtime/Unity/LogConfig.cs` | `fresh-reference-candidate` |
| `api:ab9ccd94dfc5932f9acb08322b1948fc701281f827e8097c9c6161be3ce178f3` | `UnityArchitect.Platforms.Unity.Logging` | `UnityArchitect.Platforms.Unity.Logging.UnityLoggingModule` | constructor | public | `public ctor()` | `Assets/UnityArchitect/Modules/Logging/Runtime/Unity/UnityLoggingModule.cs` | `fresh-reference-candidate` |
| `api:43b041986f1c079c70527456c435f164eb22f3fdfe8da37c1279715cf1eef6a5` | `UnityArchitect.Platforms.Unity.Logging` | `UnityArchitect.Platforms.Unity.Logging.UnityLoggingModule` | constructor | public | `public ctor(UnityArchitect.Platforms.Unity.Logging.LogConfig config)` | `Assets/UnityArchitect/Modules/Logging/Runtime/Unity/UnityLoggingModule.cs` | `fresh-reference-candidate` |
| `api:0fc523e7c50f61a5baf5dd83742d1fd15378a371ebf952c7cb5447be0bdc6804` | `UnityArchitect.Platforms.Unity.Logging` | `UnityArchitect.Platforms.Unity.Logging.UnityLoggingModule` | method | public | `public sealed override System.Void ConfigureServices(UnityArchitect.Core.DependencyInjection.ServiceCollection services)` | `Assets/UnityArchitect/Modules/Logging/Runtime/Unity/UnityLoggingModule.cs` | `missing` |
| `api:844def749ca46a21e8082f2a8657a359b6e2ca6f75b269e22723486362cfc26e` | `UnityArchitect.Platforms.Unity.Logging` | `UnityArchitect.Platforms.Unity.Logging.UnityLoggingModule` | property | public | ` sealed overrideSystem.Collections.Generic.IReadOnlyList&lt;System.Type&gt; Dependencies { public get; }` | `Assets/UnityArchitect/Modules/Logging/Runtime/Unity/UnityLoggingModule.cs` | `passive-owning-contract-review` |
| `api:0a576e89a37227afbbf25851d9bbef85716218833b5f50cafa0958e6d784ef3c` | `UnityArchitect.Platforms.Unity.Logging` | `UnityArchitect.Platforms.Unity.Logging.UnityLoggingModule` | type | public | `public sealed class UnityArchitect.Platforms.Unity.Logging.UnityLoggingModule : UnityArchitect.Core.Modules.IModule` | `Assets/UnityArchitect/Modules/Logging/Runtime/Unity/UnityLoggingModule.cs` | `fresh-reference-candidate` |
| `api:829434f83542f70e44fd18df828c540eb6d5559a3ad2d26a5abe367b78c33bf7` | `UnityArchitect.Systems.Logging` | `UnityArchitect.Systems.Logging.ILogService` | method | public | `public abstract System.Boolean IsEnabled(UnityArchitect.Systems.Logging.LogLevel level)` | `Assets/UnityArchitect/Modules/Logging/Runtime/Domain/ILogService.cs` | `fresh-reference-candidate` |
| `api:b96e114ab7a9184bb3a4217712ea84864e538769184084584a4df24721637f24` | `UnityArchitect.Systems.Logging` | `UnityArchitect.Systems.Logging.ILogService` | method | public | `public abstract System.Void Log(UnityArchitect.Systems.Logging.LogLevel level, System.String message)` | `Assets/UnityArchitect/Modules/Logging/Runtime/Domain/ILogService.cs` | `fresh-reference-candidate` |
| `api:b5fa95587df0a9d656dc30746c2efa4edc91ab9aa868ce358793f319c5c7d6be` | `UnityArchitect.Systems.Logging` | `UnityArchitect.Systems.Logging.ILogService` | method | public | `public abstract System.Void Log(UnityArchitect.Systems.Logging.LogLevel level, System.String message, System.Exception exception)` | `Assets/UnityArchitect/Modules/Logging/Runtime/Domain/ILogService.cs` | `fresh-reference-candidate` |
| `api:789bfa88bab53c8e3964c995a57db1ef96939e1cff9e20031d9608c31b2b261c` | `UnityArchitect.Systems.Logging` | `UnityArchitect.Systems.Logging.ILogService` | method | public | `public abstract UnityArchitect.Systems.Logging.ILogService ForSource(System.String source)` | `Assets/UnityArchitect/Modules/Logging/Runtime/Domain/ILogService.cs` | `fresh-reference-candidate` |
| `api:02483675444c6041e66e19441f521c1a379165863a4a2dda28bdff2120931f90` | `UnityArchitect.Systems.Logging` | `UnityArchitect.Systems.Logging.ILogService` | type | public | `public abstract interface UnityArchitect.Systems.Logging.ILogService` | `Assets/UnityArchitect/Modules/Logging/Runtime/Domain/ILogService.cs` | `fresh-reference-candidate` |
| `api:b21234e2f844b1ec51a7a26c2c39be7cd9207ec6dc7efeb2a1cada0597635de2` | `UnityArchitect.Systems.Logging` | `UnityArchitect.Systems.Logging.LogLevel` | enum-value | public | `public static const UnityArchitect.Systems.Logging.LogLevel Critical = 5` | `` | `passive-owning-contract-review` |
| `api:50855d85cdd1be9f10b8fd8f98407c69fe7e795d37d0e41c7596351dc84aee2a` | `UnityArchitect.Systems.Logging` | `UnityArchitect.Systems.Logging.LogLevel` | enum-value | public | `public static const UnityArchitect.Systems.Logging.LogLevel Debug = 1` | `` | `passive-owning-contract-review` |
| `api:14bfbf4508a15dcb15dc37cb5a285d2b0dd464fc8a1ce9fb93abac8545d73557` | `UnityArchitect.Systems.Logging` | `UnityArchitect.Systems.Logging.LogLevel` | enum-value | public | `public static const UnityArchitect.Systems.Logging.LogLevel Error = 4` | `` | `passive-owning-contract-review` |
| `api:e7badacda507e111a79911c9d80a219e4bd2ea997ee963cb548054864c599386` | `UnityArchitect.Systems.Logging` | `UnityArchitect.Systems.Logging.LogLevel` | enum-value | public | `public static const UnityArchitect.Systems.Logging.LogLevel Information = 2` | `` | `passive-owning-contract-review` |
| `api:a22a971840c670556dabbf3d2f22ed56f9d2d36facbc3fd4f2e2cba2fd6fd77e` | `UnityArchitect.Systems.Logging` | `UnityArchitect.Systems.Logging.LogLevel` | enum-value | public | `public static const UnityArchitect.Systems.Logging.LogLevel Trace = 0` | `` | `passive-owning-contract-review` |
| `api:b1164e9f9b48d37399183dcaff6a49220acff482e488d603de2156d98c8176fd` | `UnityArchitect.Systems.Logging` | `UnityArchitect.Systems.Logging.LogLevel` | enum-value | public | `public static const UnityArchitect.Systems.Logging.LogLevel Warning = 3` | `` | `passive-owning-contract-review` |
| `api:fa809ef7e756daaa173beeb3d14dd5cad78432cc702ba6698cb078d93d4f1bd6` | `UnityArchitect.Systems.Logging` | `UnityArchitect.Systems.Logging.LogLevel` | type | public | `public sealed enum UnityArchitect.Systems.Logging.LogLevel` | `` | `fresh-reference-candidate` |
| `api:802add816892d29f354a7af094e2bc0e9e7eb8b75a3c49ca699abb484a497d0d` | `UnityArchitect.Systems.Logging` | `UnityArchitect.Systems.Logging.LogServiceExtensions` | method | public | `public static System.Void Critical(UnityArchitect.Systems.Logging.ILogService logging, System.String message)` | `Assets/UnityArchitect/Modules/Logging/Runtime/Domain/LogServiceExtensions.cs` | `fresh-reference-candidate` |
| `api:451b47cd887caaa7dcb822cf49fc7e5accf15c5c168626d2fb9550bbc8a2205a` | `UnityArchitect.Systems.Logging` | `UnityArchitect.Systems.Logging.LogServiceExtensions` | method | public | `public static System.Void Critical(UnityArchitect.Systems.Logging.ILogService logging, System.String message, System.Exception exception)` | `Assets/UnityArchitect/Modules/Logging/Runtime/Domain/LogServiceExtensions.cs` | `fresh-reference-candidate` |
| `api:933d1a6ba693d8df9f5c6f68cf9796ec92c3a2cd638f6c7254aab69fb53b457c` | `UnityArchitect.Systems.Logging` | `UnityArchitect.Systems.Logging.LogServiceExtensions` | method | public | `public static System.Void Debug(UnityArchitect.Systems.Logging.ILogService logging, System.String message)` | `Assets/UnityArchitect/Modules/Logging/Runtime/Domain/LogServiceExtensions.cs` | `fresh-reference-candidate` |
| `api:5834adb66dfe41bf93977d156906a7248185cfae7d66bc6d93187259b610ad15` | `UnityArchitect.Systems.Logging` | `UnityArchitect.Systems.Logging.LogServiceExtensions` | method | public | `public static System.Void Error(UnityArchitect.Systems.Logging.ILogService logging, System.String message)` | `Assets/UnityArchitect/Modules/Logging/Runtime/Domain/LogServiceExtensions.cs` | `fresh-reference-candidate` |
| `api:6e1187b5733a64399dd6010f459d3a0d9ff29e9537b831b4c122bbdc8e94c413` | `UnityArchitect.Systems.Logging` | `UnityArchitect.Systems.Logging.LogServiceExtensions` | method | public | `public static System.Void Error(UnityArchitect.Systems.Logging.ILogService logging, System.String message, System.Exception exception)` | `Assets/UnityArchitect/Modules/Logging/Runtime/Domain/LogServiceExtensions.cs` | `fresh-reference-candidate` |
| `api:541ebb94d669d5014410c2bfaee808035bba389e3ac6a6b883b9985164403588` | `UnityArchitect.Systems.Logging` | `UnityArchitect.Systems.Logging.LogServiceExtensions` | method | public | `public static System.Void Information(UnityArchitect.Systems.Logging.ILogService logging, System.String message)` | `Assets/UnityArchitect/Modules/Logging/Runtime/Domain/LogServiceExtensions.cs` | `fresh-reference-candidate` |
| `api:57bcc3e59968e76c8682ffec20e91caeb1fa5e455ded9bb88724439cbc020db1` | `UnityArchitect.Systems.Logging` | `UnityArchitect.Systems.Logging.LogServiceExtensions` | method | public | `public static System.Void Trace(UnityArchitect.Systems.Logging.ILogService logging, System.String message)` | `Assets/UnityArchitect/Modules/Logging/Runtime/Domain/LogServiceExtensions.cs` | `fresh-reference-candidate` |
| `api:5fc0bc2da43ea2c44aa277ab28570d09de9cef6084e6eaceb906cecd4ce57de5` | `UnityArchitect.Systems.Logging` | `UnityArchitect.Systems.Logging.LogServiceExtensions` | method | public | `public static System.Void Warning(UnityArchitect.Systems.Logging.ILogService logging, System.String message)` | `Assets/UnityArchitect/Modules/Logging/Runtime/Domain/LogServiceExtensions.cs` | `fresh-reference-candidate` |
| `api:55c03552378f67a91439d5b0a767b42b7c1a34722a6ce2a2f57bca3f613e1312` | `UnityArchitect.Systems.Logging` | `UnityArchitect.Systems.Logging.LogServiceExtensions` | method | public | `public static System.Void Warning(UnityArchitect.Systems.Logging.ILogService logging, System.String message, System.Exception exception)` | `Assets/UnityArchitect/Modules/Logging/Runtime/Domain/LogServiceExtensions.cs` | `fresh-reference-candidate` |
| `api:c93dc1fa65db1edce80adebc0762f94434bdd4cbf04e1775d66ccb966955a2dc` | `UnityArchitect.Systems.Logging` | `UnityArchitect.Systems.Logging.LogServiceExtensions` | method | public | `public static UnityArchitect.Systems.Logging.ILogService For&lt;TSource&gt;(UnityArchitect.Systems.Logging.ILogService logging)` | `Assets/UnityArchitect/Modules/Logging/Runtime/Domain/LogServiceExtensions.cs` | `fresh-reference-candidate` |
| `api:5fbb7f8bef92f633cee4ff691518228c0670ea524fc3a39a1045fd37318b6faf` | `UnityArchitect.Systems.Logging` | `UnityArchitect.Systems.Logging.LogServiceExtensions` | type | public | `public static class UnityArchitect.Systems.Logging.LogServiceExtensions` | `Assets/UnityArchitect/Modules/Logging/Runtime/Domain/LogServiceExtensions.cs` | `fresh-reference-candidate` |

## Deferred work

Promote individual APIs or this module only after the canonical coverage ledger records the owning contract and current evidence. Provider/device boundaries and missing candidates remain explicit; this generated file never changes those semantic decisions.
