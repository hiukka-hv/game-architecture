# Unity Architect Remote Config

Provider-neutral typed Remote Config for Unity Architect projects. The active
snapshot uses local defaults first, then an optional valid persisted cache, then a
successfully fetched provider payload.

## Setup

1. Open `Tools > Unity Architect > Remote Config > Remote Config Manager`.
2. Create or select a Remote Config Config asset.
3. Add logical keys and typed fallbacks. String, Boolean, Integer, Number, and
   JSON values use type-specific editors.
4. Optionally override the provider key for Android or iOS and enable a
   standard Scriptable Variable output.
5. Choose whether to save the last valid snapshot. A cache key uses the shared
   `[SaveKey]` field; Save is not a runtime module dependency when caching is
   disabled.
6. Add `UnityRemoteConfigModule` during persistent composition after Unity
   Threading and, when caching is enabled, Save.
7. Refresh `IRemoteConfigService` from the owning GameFlow step.

The package works without a remote provider. Missing keys and type mismatches
fail with actionable errors, JSON is validated before commit, provider payloads
are mapped back to logical keys and reconciled against the declared schema,
and cancellation before commit leaves the current snapshot unchanged. The
Manager caches project/provider discovery and does not scan on repaint. It owns
entry creation, editing, confirmed removal, and drag reorder while the asset
Inspector provides clickable navigation into that workflow.

Provider adapters are separate packages. Installing this package does not add
Firebase or another SDK.
