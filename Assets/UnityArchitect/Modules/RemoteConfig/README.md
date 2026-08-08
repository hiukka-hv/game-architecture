# Remote Config

Remote Config provides an engine-independent, immutable configuration snapshot
with this startup precedence:

1. local defaults;
2. a valid persisted cache;
3. a successfully fetched remote payload.

The module depends on Save for cache persistence. A Unity project may provide a
`RemoteConfigSourceAsset`, but the domain service does not depend on Unity.

## Refresh transaction

Concurrent refresh requests are serialized. Cache loading and provider fetches
produce candidates; `Current` and `LastError` are published together at one
commit boundary.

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

The GameFlow refresh step synchronizes Feature Flags after every completed
Remote Config commit. A refresh that throws caller or shutdown cancellation
does not reach that synchronization point.

## Runtime and allocation notes

Snapshots and payloads own normalized read-only dictionaries. A remote snapshot
reuses its payload's immutable values instead of copying them again. Refresh is
an infrequent loading operation and may allocate for payload normalization,
cache serialization, linked cancellation, and provider work; no work is added
to the per-frame update path.

## Authoring

Project defaults, cache key, feature-flag prefix, and the optional provider are
owned by Game composition. Existing Inspector validation is sufficient; the
module does not require a dedicated Editor window or Runtime Debug page.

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
platform file is missing. Firebase Console parameters and credentials remain
explicit project setup.
