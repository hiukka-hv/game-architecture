# Logging

Logging provides an engine-independent `ILogService` contract and a Unity adapter
that writes to `UnityEngine.Debug`. `UnityLoggingModule` owns its registration.
It accepts an optional `LogConfig`; without one, every known log level is
enabled.

## Consumer API

Register `UnityLoggingModule` once in application composition and inject
`ILogService` into runtime consumers. The root service works without a source:

```csharp
logging.Information("Application started.");
```

Create an immutable source scope once when a category helps diagnostics:

```csharp
_log = logging.For<GameSettingsPersistence>();
_log = logging.ForSource("Settings");
```

`For<T>()` uses the type name. `ForSource(string)` explicitly replaces the
current source, and a null, empty, whitespace-only, or bracket-only value
returns to unscoped output. Source scopes share the logger's immutable config
snapshot; creating or replacing a scope never mutates the application
singleton.

Use `Trace`, `Debug`, `Information`, `Warning`, `Error`, and `Critical` for the
common call path. Warning, Error, and Critical accept an optional exception.
The raw `Log` methods remain available when a level is selected dynamically.

## Filtering

`LogConfig` contains a `Logging Enabled` master switch and a data-driven entry
for each `LogLevel`. Each entry owns its enabled state, output tag, and Editor
color. A message is emitted only when both the master switch and its entry are
enabled. `Release Minimum Level` (default Information) additionally drops
lower levels in non-development players, so the Editor and development builds
keep full output from the same asset. `new UnityLoggingModule(config, applyReleaseMinimum: false)`
ignores it in every player; the shell does this for a Sandbox `GameRuntimeConfig`, so test builds on devices log
every enabled level without a development build. The Inspector provides these presets:

- `Development`: every level;
- `Release`: Information, Warning, Error, and Critical;
- `Errors Only`: Error and Critical;
- `Disabled`: no output.

Presets mutate the asset through Unity Undo. Fields and presets are unavailable
during Play Mode, transition into Play Mode, compilation and import. Preset commit
rechecks this state. A non-development build reports an Editor warning when any `LogConfig`
asset would still emit a level below Information in that build. The warning is intentionally
non-blocking because some projects require that output operationally.

When `LogLevel` gains a new enum value, `LogConfig` synchronizes the serialized
entries automatically. A new level added to an existing config starts disabled,
uses the uppercase enum name as its fallback tag, and uses white as its default
Editor color. New configs start with every currently defined level enabled.

Guard expensive message construction at the call site:

```csharp
if (logger.IsEnabled(LogLevel.Debug))
{
    logger.Debug($"Loaded {items.Count} items for {playerId}.");
}
```

Filtering inside `Log` cannot recover allocations that already occurred while
building a message. Simple constant messages do not normally need a guard.

## Where code should log

Runtime code logs through `ILogService` whenever it can receive the service (constructor injection, or
`provider.GetService(typeof(ILogService))` for an optional attachment), so `LogConfig` filtering, source tags and
release levels apply to it. Call `UnityEngine.Debug` directly only where no service can be reached:

- a `MonoBehaviour` or static class that is not built through the container;
- a failure that happens before the Logging module is registered;
- the fallback reporter of `SafeEventInvoker`: Bootstrap points it at `Debug.LogException`, and `UnityLoggingModule`
  replaces it with the log service (source `Events`) once registered, keeping `Debug.LogException` when Error is disabled;
- Editor tools, which report to the Console with their context object.

## Prefixes and Editor colors

Every emitted message starts with a plain-text prefix composed from the
configurable application tag, optional consumer source, and level tag:

```text
[UA][TRACE]
[UA][DEBUG]
[UA][INFO]
[UA][WARNING]
[UA][ERROR]
[UA][CRITICAL]
[UA][Settings][WARNING]
```

The default source tag is `UA`. An empty source tag produces prefixes such as
`[DEBUG]`. Empty level tags fall back to the uppercase enum name. Square
brackets entered in the config are stripped so the output format stays stable.

The Editor can color these prefixes using values stored in each level entry.
Color formatting is compiled only for the Unity Editor. Player logs contain no
Rich Text markup, so Android Logcat, Xcode, CI output, and captured log files
can filter the exact level by its configured prefix. Unity's native severity
uses enum ordering: levels below Warning are normal logs, Warning through the
level before Error are warnings, and Error or higher are errors.

The logger converts the configuration into enabled-state and prefix arrays at
construction. Disabled calls do not sanitize tags, scan entries, or rebuild
prefixes. Inspector edits are intentionally disabled during Play Mode because
an existing logger owns an immutable startup snapshot.

## Exceptions and thread boundary

The exception overload appends `Exception.ToString()` to a non-empty message,
so the exception type, message, inner exceptions, and stack trace remain
available. Logging is synchronous and does not marshal work between threads.
Callers must not access Unity objects from a worker thread while constructing
log context; marshal that Unity work to the main thread first.

## Project and release configuration

The current project `LogConfig` asset uses the Development preset with
`Release Minimum Level` set to Warning, so release players emit Warning, Error
and Critical only. The build validator warns but never changes an asset or
blocks a build.

Non-development players also drop stack traces for Unity `Log` and `Warning`
messages at startup through `Application.SetStackTraceLogType`; Error, Assert
and Exception keep script stack traces. The Player Settings stack trace option
is left unchanged because it is the same setting the Editor Console uses.

This module intentionally has no history buffer, runtime debug page, custom
sink pipeline, or structured logging layer. Use the existing `LogConfig`
Inspector for authoring and Service Health for registration diagnostics.

Unity console and device logging can be expensive even when caller-side
allocations are avoided. Validate log volume, worst-frame time, and managed
allocations in a Development Build on the target device before treating a
configuration as production-ready.
