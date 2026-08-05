# Logging

Logging provides an engine-independent `ILogger` contract and a Unity adapter
that writes to `UnityEngine.Debug`. `UnityLoggingModule` owns its registration.
It accepts an optional `LogConfig`; without one, every known log level is
enabled.

## Filtering

`LogConfig` contains a master switch and a switch for each level. The master
switch enables every level without changing the individual switches. When it
is disabled, the individual switches control filtering.

Guard expensive message construction at the call site:

```csharp
if (logger.IsEnabled(LogLevel.Debug))
{
    logger.LogDebug($"Loaded {items.Count} items for {playerId}.");
}
```

Filtering inside `Log` cannot recover allocations that already occurred while
building a message. Simple constant messages do not normally need a guard.

## Exceptions and thread boundary

The exception overload appends `Exception.ToString()` to a non-empty message,
so the exception type, message, inner exceptions, and stack trace remain
available. Logging is synchronous and does not marshal work between threads.
Callers must not access Unity objects from a worker thread while constructing
log context; marshal that Unity work to the main thread first.

## Project and release configuration

The current project `LogConfig` asset enables all levels. Keep development and
release profiles explicit: noisy Trace and Debug output should only remain in a
release build when it has an operational purpose. Changing an asset value is a
project decision and is not performed automatically by this module.

This module intentionally has no history buffer, runtime debug page, custom
sink pipeline, or structured logging layer. Use the existing `LogConfig`
Inspector for authoring and Service Health for registration diagnostics.

Unity console and device logging can be expensive even when caller-side
allocations are avoided. Validate log volume, worst-frame time, and managed
allocations in a Development Build on the target device before treating a
configuration as production-ready.
