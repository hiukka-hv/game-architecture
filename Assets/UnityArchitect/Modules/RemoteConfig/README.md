# Remote Config

Remote Config provides an engine-independent, immutable configuration snapshot
with this startup precedence:

1. local defaults;
2. an optional valid persisted cache;
3. a successfully fetched remote payload.

Cache persistence is configurable per module instance. When disabled, Remote
Config neither resolves `ISaveService` nor declares `SaveModule` as a runtime
module dependency. Unity composition uses `RemoteConfigConfig`, may select a
`RemoteConfigSourceAsset`, and can bind declared values to Scriptable Variables.
The domain service does not depend on Unity, Events, or a provider SDK.

## Reading values

`IRemoteConfigService.Current` exposes the active immutable snapshot. Typed
getters reject missing keys and type mismatches with actionable errors:

```csharp
bool eventEnabled = remoteConfig.GetBoolean("holiday_event_enabled");
long lives = remoteConfig.GetInteger("starting_lives");
string layout = remoteConfig.GetJson("home_layout");
```

Supported schema types are String, Boolean, Integer, Number, and JSON. JSON is
parsed and normalized before it enters a snapshot or cache. Integer remains a
separate client contract even though Firebase represents both integer and
floating-point parameters as Number.

Use `[RemoteConfigKey]` or
`[RemoteConfigKey(RemoteConfigValueType.Boolean)]` on serialized string fields
to select a declared key instead of typing it manually. This remains a string
at runtime and does not introduce generated constants or static registries.

For gameplay-facing state, enable **Write To Variable** and assign a Bool, Int,
Float, or String Variable as an entry's optional output. JSON uses a
StringVariable containing normalized JSON. Disabling output preserves the
assigned Variable but stops writes. Defaults are applied during Unity
composition; cache or remote commits marshal changes through
`IMainThreadDispatcher`. Existing entries that already assigned an output
migrate to enabled output behavior.

Each entry owns one stable logical key. Optional Android and iOS provider-key
overrides are resolved only at the provider boundary; snapshots, key pickers,
Game code, and persisted cache continue to use the logical key. Empty overrides
use the logical key, and validation rejects duplicate resolved keys per
platform.

## Refresh transaction

Concurrent refresh requests are serialized. Cache loading and provider fetches
produce candidates; `Current` and `LastError` are published at one commit
boundary. Payloads are reconciled against the declared defaults schema: unknown
keys are ignored, missing keys retain defaults, and a remote or cached value of
the wrong type keeps that key's default while the other keys take their new
values. `LastError` then names the key; a provider lists the keys it could not
read in `RemoteConfigPayload.Issues`. The startup step and the resume refresh log it.

- Caller cancellation before commit leaves the observable snapshot unchanged,
  except that a cache loaded while the service still ran on defaults is
  committed, with `LastError` set, before the cancellation is reported.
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

Open `Tools > Unity Architect > Remote Config > Remote Config Manager` to
create or select a config. The Manager presents a setup summary, searchable
compact value list, selected-value details, type-specific fallback editors,
platform provider-key overrides, optional persisted cache, and explicit
Variable output state. The shared `[SaveKey]` drawer from Save owns cache-key
entry and generation. Values can be dragged into authoring order when search is
clear; search disables reordering so a filtered subset cannot be moved by
mistake. The config Inspector provides a compact clickable overview and routes
creation or editing to the Manager instead of duplicating mutation controls.
JSON has dedicated validation and normalization actions. Provider types and
config assets are discovered on window open, explicit refresh, and project
changes; repaint never performs a project scan. Mutation is disabled while
Unity is playing, compiling, or updating.

Game composition owns the config asset and the GameFlow refresh step. Add
`UnityRemoteConfigModule` from the persistent installer after Unity Threading.
Add Save first only when **Save Last Valid Values** is enabled. The package does
not require a Runtime Debug page.

## Firebase provider

`UnityArchitect.Platforms.Unity.RemoteConfig.Firebase` initializes through the
shared Firebase runtime, registers project defaults, fetches and activates the
Firebase snapshot, and returns values only for keys declared in the defaults
asset. The declared default type is the schema used to convert every Firebase
value. Integer uses Firebase Number with integral client validation, and JSON
uses the Firebase string value with JSON validation before commit. Unknown
backend keys are ignored.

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

## Key reference authoring

A field marked with `RemoteConfigKey` exposes **Config Context** above its key
picker. Choose the configuration that owns the consumer's runtime defaults. This
is temporary Editor context, not an assignment to runtime composition. When the
project has exactly one Remote Config asset, the context starts on it, so the
picker lists the keys declared in the Remote Config Manager without any setup;
with several assets, choose one. The picker preserves the stored key when
context is absent or the key is missing.

Choices belong only to the selected config. Duplicate keys are counted before
type filtering, so two entries with the same key and different types cannot look
unique. Reopen the picker if the config, key or serialized target changed while
it was open. Successful selections support Undo. Creating a new logical key or
a provider override in the Manager remains a separate authoring workflow.
