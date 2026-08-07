# Advertising

Advertising is a provider-neutral runtime module for production game projects.
Gameplay depends on stable placement IDs and never calls a vendor SDK directly.
MAX, AdMob, or another provider belongs in a separate optional adapter assembly.

## Ownership

- `UnityArchitect.Systems.Advertising` owns placement policy, frequency limits,
  full-screen serialization, lifecycle state, immutable snapshots, and results.
- `UnityArchitect.Platforms.Unity.Advertising` owns Unity catalog authoring and
  the provider factory boundary.
- `Game.Persistent.AdvertisingServiceInstaller` composes the shared service.
- `InitializeAdvertisingGameFlowStep` initializes consent and the SDK through
  GameFlow. It does not wait for every ad cache; enabled auto-preload placements
  warm in the background after initialization.

The provider factory asset must create a new runtime gateway. It must not retain
callbacks, active requests, or other runtime ownership in the ScriptableObject.
The selected factory owns the complete catalog for one service instance. Use a
mediation provider such as MAX for normal projects. If a title genuinely needs
different providers per placement, implement a composite gateway in the Unity
adapter layer; never expose provider names to gameplay.

## Authoring

Create an `AdvertisingCatalog`, then use **Add Placement** in its Inspector.
Gameplay fields can use `[AdvertisingPlacementId]` to select a valid placement.
Keep placement IDs stable; platform ad unit IDs may change independently.

For a real provider, create a factory asset from its optional adapter package,
assign the catalog and factory to the Persistent installer, then insert the
initialization step in GameFlow. A practical startup position is after remote
configuration is ready and before the menu transition. Configure a bounded
timeout/failure policy at the GameFlow level so unavailable ads never hold the
player indefinitely.

No scene or pipeline asset is changed by this module automatically.

If an enabled placement uses `SuppressWhenAdFree`, assign an access-policy
factory to the Persistent installer. The factory creates a runtime policy from
the service provider so a project can read verified entitlement state from its
Save, IAP, or backend services. Load that entitlement state before any ad show
opportunity. The installer fails validation instead of silently ignoring the
suppression flag when the factory is missing.

When using the Entitlements module, create the project
`EntitlementAdvertisingAccessPolicy`, select the same Entitlement Catalog and
ad-free ID, then initialize Entitlements before Advertising. Suppressible ads
fail closed while entitlement state is unavailable or degraded.

## AppLovin MAX adapter

The optional `UnityArchitect.Platforms.Unity.Advertising.MAX` assembly targets
AppLovin MAX Unity plugin `8.6.4`. Configure the application SDK key and install
the mediated network adapters from **AppLovin > Integration Manager**; the SDK
key intentionally does not live in the Unity Architect provider asset.

MAX initialization and its process-wide CMP callback are owned by
`UnityArchitect.Platforms.Unity.AppLovinMAX`. When the Privacy MAX provider is
installed, initialize Privacy first; Advertising then reuses the completed SDK
startup. Do not call `MaxSdk.InitializeSdk` or
`MaxSdk.CmpService.ShowCmpForExistingUser` from project code.

Create **Unity Architect > Advertising > Providers > MAX**, configure banner
positions and bounded retry, then assign that factory asset to the Persistent
advertising installer. Every enabled catalog placement must have an ad unit ID
for the active build platform, and an ad unit ID cannot be shared by multiple
stable placement IDs because MAX callbacks identify ads by ad unit ID.

The adapter owns SDK callbacks, main-thread dispatch, manual banner visibility,
full-screen completion, rewarded confirmation, revenue normalization, and
capped retry. It does not add a scene object, alter GameFlow, or show app-open
ads automatically. The Editor's MAX stub is useful for callback plumbing only;
consent, mediated networks, store configuration, and frame behavior still need
validation on Android and iOS devices.

## Runtime rules

- Only one full-screen request may own the screen at a time.
- A reward is granted only from a matching provider completion for a Rewarded
  placement. Ad-free entitlement must never manufacture a rewarded result.
- `SuppressWhenAdFree` is evaluated by the project access policy. Rewarded
  placements normally leave it disabled.
- App-open ads are never automatic. A project lifecycle coordinator must apply
  foreground eligibility, cooldown, and visual-owner checks before showing.
- Banner adapters must respect safe areas and the app must reserve layout space
  before making a banner visible to avoid UI jumps.
- `ShowBannerAsync` requests preload, waits for the provider's Ready snapshot,
  then makes the ad view visible. Always pass the owning screen's cancellation
  token so a banner cannot appear after that screen closes. Hide it with
  `SetBannerVisibleAsync(placementId, false, token)` during screen cleanup.
- Full-screen callers grant gameplay rewards only when `RewardEarned` is true;
  `Succeeded` only means the advertising presentation completed successfully.
- Caller cancellation stops waiting; it does not pretend that a native
  full-screen presentation was cancelled. Service shutdown owns final cleanup.

## Provider adapter checklist

A production adapter must:

- marshal every Unity/vendor API call to the main thread;
- finish initialization only after consent state is refreshed and the SDK can
  determine whether ads may be requested;
- filter global SDK callbacks by ad unit and active request ID;
- complete each show request exactly once and dispose/destroy handles exactly
  once;
- preload again after close or load/show failure when appropriate;
- use capped exponential retry without infinite tight loops;
- normalize impression and paid-revenue events into the domain contracts;
- remove all callbacks and release every native ad object during disposal.

Compilation validates architecture compatibility only. Smoothness, frame time,
allocation behavior, consent UI, store policy, and SDK behavior must be profiled
in a Development Build on target devices after a provider adapter is installed.
