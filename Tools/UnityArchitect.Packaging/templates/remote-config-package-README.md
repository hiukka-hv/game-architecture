# Unity Architect Remote Config

Provider-neutral typed Remote Config for Unity Architect projects. The active
snapshot uses local defaults first, then a valid persisted cache, then a
successfully fetched provider payload.

## Setup

1. Open `Tools > Unity Architect > Remote Config Manager`.
2. Create or select a Remote Config Config asset.
3. Add typed keys and defaults. Optionally create Scriptable Variable outputs.
4. Add `UnityRemoteConfigModule` during persistent composition after Save and
   Unity Threading.
5. Refresh `IRemoteConfigService` from the owning GameFlow step.

The package works without a remote provider. Missing keys and type mismatches
fail with actionable errors, provider payloads are reconciled against the
declared schema, and cancellation before commit leaves the current snapshot
unchanged. The Manager caches project/provider discovery and does not scan on
repaint.

Provider adapters are separate packages. Installing this package does not add
Firebase or another SDK.
