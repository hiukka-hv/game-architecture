# {{DISPLAY_NAME}}

{{DESCRIPTION}}

## Requirements

- Unity {{UNITY_VERSION}} or a compatible release.
- `com.unityarchitect.core@0.1.0-beta.7`.

Logging has no external package requirement. A `LogConfig` asset is optional;
without one, `UnityLoggingModule` enables every known log level with stable
default prefixes.

## Adoption

Add `UnityLoggingModule` to the application's module composition. Use the
parameterless constructor for the zero-configuration path, or create a config
through `Assets > Create > Unity Architect > Logging > Log Config` and pass it
to `UnityLoggingModule(LogConfig)`.

Resolve `ILogger` from the service provider and guard expensive message
construction with `ILogger.IsEnabled`. Logging is synchronous and does not
marshal Unity object access from worker threads.

The `LogConfig` Inspector provides Development, Release, Errors Only, and
Disabled presets. Preset changes are Undo-aware and disabled during Play Mode.
A non-development build warns, without blocking the build, when a config still
emits levels below Information.

## Validation boundary

Compilation validates API and assembly compatibility. Validate log volume,
worst-frame time, allocation behavior, and device log readability in a
Development Build on the target device.

## Version

`{{VERSION}}` targets Unity {{UNITY_VERSION}}.
