# Remote Config

Remote Config provides an engine-independent, immutable configuration snapshot
with this startup precedence:

1. local defaults;
2. a valid persisted cache;
3. a successfully fetched remote payload.

The domain module depends on Save for cache persistence. Unity composition uses
`RemoteConfigConfig`, may select a `RemoteConfigSourceAsset`, and can bind
declared values to Scriptable Variables. The domain service does not depend on
Unity, Events, or a provider SDK.

## Reading values

`IRemoteConfigService.Current` exposes the active immutable snapshot. Typed
getters reject missing keys and type mismatches with actionable errors:

```csharp
bool eventEnabled = remoteConfig.GetBoolean("holiday_event_enabled");
long lives = remoteConfig.GetInteger("starting_lives");
```

Use `[RemoteConfigKey]` or
`[RemoteConfigKey(RemoteConfigValueType.Boolean)]` on serialized string fields
to select a declared key instead of typing it manually. This remains a string
at runtime and does not introduce generated constants or static registries.

For gameplay-facing state, assign a Bool, Int, Float, or String Variable as an
entry's optional output. Defaults are applied during Unity composition; cache
or remote commits marshal changes through `IMainThreadDispatcher`. Variable
notifications only fire when the effective value changes. Remote Config entry
defaults remain the source of truth, and the Manager initializes newly created
Variable assets to the same value for clear authoring previews.

## Refresh transaction

Concurrent refresh requests are serialized. Cache loading and provider fetches
produce candidates; `Current` and `LastError` are published at one commit
boundary. Payloads are reconciled against the declared defaults schema: unknown
keys are ignored, missing keys retain defaults, invalid remote types fail the
refresh, and stale cache types fall back to current defaults.

- Caller cancellation before commit leaves the observable snapshot unchanged.
- Disposal cancels queued and active refreshes and prevents later state writes.
- A normal provider failure commits the best available fallback, then reports
  the failure so GameFlow can apply its configured failure policy.
- A cache write failure does not discard a valid remote payload; the remote
  snapshot is committed with an actionable `LastError`.
- Once cache persistence completes successfully, the operation has crossed its
  point of no return. The snapshot is committed even if caller cancellation is
  requested immediately afterward, keeping persisted and in-memory state
  consistent.
- `Changed` is raised only when effective values change. It is a provider-
  neutral service notification and is not guaranteed to run on Unity's main
  thread; use Variable outputs for Unity object and presentation consumers.

## Runtime and allocation notes

Snapshots and payloads own normalized read-only dictionaries. A remote snapshot
reuses its payload's immutable values instead of copying them again. Refresh is
an infrequent loading operation and may allocate for payload normalization,
cache serialization, linked cancellation, and provider work; no work is added
to the per-frame update path.

## Authoring

Open `Tools > Unity Architect > Remote Config Manager` to create or select a
config, edit typed defaults, create or assign an optional installed provider,
and create Variable outputs beside entries. Provider types and config assets
are discovered on window open, explicit refresh, and project changes; repaint
never performs a project scan. New provider and Variable assets start their
save dialog beside the selected config. Mutation is disabled while Unity is
playing, compiling, or updating.

Game composition owns the config asset and the GameFlow refresh step. Add
`UnityRemoteConfigModule` from the persistent installer after Save and Unity
Threading are available. The package does not require a Runtime Debug page.

## Firebase provider

`UnityArchitect.Platforms.Unity.RemoteConfig.Firebase` initializes through the
shared Firebase runtime, registers project defaults, fetches and activates the
Firebase snapshot, and returns values only for keys declared in the defaults
asset. The declared default type is the schema used to convert every Firebase
value. Unknown backend keys are ignored.

The provider offers three fetch policies:

- Production uses Firebase's 12-hour minimum fetch interval.
- Development uses zero so each launch may contact the backend.
- Custom accepts an interval from 0 to 168 hours.

The fetch timeout is bounded between 1 and 60 seconds. GameFlow should use a
slightly larger step timeout and continue with cache/defaults on failure. Do
not retry immediately during startup; an offline retry only extends the loading
screen without improving the fallback result.

Install the official Firebase App and Remote Config UPM archives through
`Tools > Unity Architect > Package Setup`, then add the platform config file:

- Android: `Assets/google-services.json`.
- iOS: `Assets/GoogleService-Info.plist`.

Build validation rejects a configured Firebase provider when the target
platform file is missing. An unused Firebase provider asset does not activate
build validation. Firebase SDK-gated assemblies remain disabled until Firebase
App, Firebase Remote Config, and UniTask meet their declared minimum versions,
so importing the adapter before its SDK requirements does not break unrelated
assemblies. Firebase Console parameters and credentials remain explicit
project setup.

The first beta owns explicit startup or gameplay refreshes only. Firebase
real-time Remote Config is intentionally deferred because it requires a
separate foreground listener lifecycle, activation policy, and device testing;
it is not silently enabled by creating the provider asset.
