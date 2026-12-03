# Firebase Runtime

This shared runtime is packaged as
`com.unityarchitect.integration.firebase`. It owns the process-wide
`FirebaseApp` dependency check and default-app initialization. Optional
Firebase-backed modules call it rather than initializing Firebase independently.

The package owns common Firebase App, EDM4U, and UniTask requirements. Package
Setup installs EDM4U from its official clean Git URL, deduplicates identical
shared requirements by package name, and selects the highest stable minimum
requested by installed modules. Firebase App remains an explicit local
archive: use Package Setup's provider-neutral `Import SDK Archives…` action to
select the downloaded Firebase SDK folder, then install the reviewed
requirements. The package does not enable product data collection or provide
gameplay APIs. Each product adapter owns only its product SDK, collection
state, and platform validation.

## Usage

```csharp
// In a provider adapter, before touching any Firebase product SDK:
await FirebaseRuntime.InitializeAsync(cancellationToken);
```

Concurrent callers share one initialization. A caller's cancellation ends only
that caller's wait, never the shared work. A failed attempt reaches every waiting
caller and the next call retries. `IsInitialized` is the runtime's own flag;
unlike MAX, Firebase offers no SDK query for it.

Tests live in `Tests/Editor` and replace the SDK step through an internal seam
(`OwnedInitializer`); nothing public changes.