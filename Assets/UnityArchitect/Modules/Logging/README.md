# Logging

Logging provides an engine-independent `ILogger` contract and a Unity adapter
that writes to `UnityEngine.Debug`. `UnityLoggingModule` owns its registration.
It accepts an optional `LogConfig`; without one, every known log level is
enabled.

## Filtering

`LogConfig` contains a `Logging Enabled` master switch and a data-driven entry
for each `LogLevel`. Each entry owns its enabled state, output tag, and Editor
color. A message is emitted only when both the master switch and its entry are
enabled. The Inspector provides these presets:

- `Development`: every level;
- `Release`: Information, Warning, Error, and Critical;
- `Errors Only`: Error and Critical;
- `Disabled`: no output.

Presets mutate the asset through Unity Undo and are unavailable during Play
Mode. A non-development build reports an Editor warning when any `LogConfig`
asset still emits a level below Information. The warning is intentionally
non-blocking because some projects require that output operationally.

When `LogLevel` gains a new enum value, `LogConfig` synchronizes the serialized
entries automatically. A new level added to an existing config starts disabled,
uses the uppercase enum name as its fallback tag, and uses white as its default
Editor color. New configs start with every currently defined level enabled.

Guard expensive message construction at the call site:

```csharp
if (logger.IsEnabled(LogLevel.Debug))
{
    logger.LogDebug($"Loaded {items.Count} items for {playerId}.");
}
```

Filtering inside `Log` cannot recover allocations that already occurred while
building a message. Simple constant messages do not normally need a guard.

## Prefixes and Editor colors

Every emitted message starts with a plain-text prefix composed from the
configurable source tag and level tag:

```text
[UA][TRACE]
[UA][DEBUG]
[UA][INFO]
[UA][WARNING]
[UA][ERROR]
[UA][CRITICAL]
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

The current project `LogConfig` asset uses the Development preset. Apply the
Release preset before a production build unless Trace or Debug output has an
operational purpose. The build validator warns but never changes an asset or
blocks a build.

This module intentionally has no history buffer, runtime debug page, custom
sink pipeline, or structured logging layer. Use the existing `LogConfig`
Inspector for authoring and Service Health for registration diagnostics.

Unity console and device logging can be expensive even when caller-side
allocations are avoided. Validate log volume, worst-frame time, and managed
allocations in a Development Build on the target device before treating a
configuration as production-ready.
