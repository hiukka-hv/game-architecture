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
- The Privacy module exclusively owns CMP UI and consent decisions.
- `InitializeAdvertisingGameFlowStep` initializes the SDK through GameFlow
  after Privacy is ready. It does not wait for every ad cache; enabled
  auto-preload placements warm in the background after initialization.

Each placement asset selects one provider factory. The module groups placements
by provider, creates exactly one gateway per provider asset, and combines those
gateways behind `AdvertisingGatewayRouter`. Provider names and SDK types never
leave the Unity adapter. Factory ScriptableObjects must not retain callbacks,
active requests, or other runtime ownership.

## Authoring

Create an `AdvertisingCatalog`, then use **Create Placement...** in its
Inspector. Select a provider and format; the tool creates the provider-specific
placement asset and adds it to the catalog with Undo support. The placement
asset owns the stable ID, format, platform ad-unit IDs, preload, cooldown,
session limit, removal eligibility, and provider-specific presentation/retry
options. The catalog stores references only and remains the explicit runtime
index and validation root.

Gameplay fields can use `[AdvertisingPlacementId]` to select a valid placement.
Keep placement IDs stable; platform ad unit IDs may change independently.

For a real provider, create a factory asset from its optional adapter package
and assign it on each placement that uses that provider. Assign only the
catalog to the Persistent installer, then insert the initialization step in
GameFlow. A practical startup position is after remote
configuration is ready and before the menu transition. Configure a bounded
timeout/failure policy at the GameFlow level so unavailable ads never hold the
player indefinitely.

No scene or pipeline asset is changed by this module automatically.

For entitlement-based removal, mark a placement **Removable**, then use
**Create Remove Ads Package...** on the catalog. Each package has one stable
entitlement ID and references exactly the placement assets it removes. A
placement may belong to multiple packages, while Rewarded placements normally
remain non-removable. Catalog validation rejects missing/out-of-catalog
references, duplicate entitlement IDs, and removable placements that belong to
no package.

When using the Entitlements module, create the project
`EntitlementAdvertisingAccessPolicy` and select the Entitlement Catalog. Every
Remove Ads Package entitlement must exist in that catalog. Product fulfillment
may grant one entitlement that removes several placements; Advertising does
not depend directly on IAP. Initialize Entitlements before Advertising.
Removable ads fail closed while any applicable entitlement is unavailable or
unknown. An entitlement change automatically hides a currently visible Banner
or MREC; an already-presented full-screen ad is not forcibly closed.

## AppLovin MAX adapter

The optional `UnityArchitect.Platforms.Unity.Advertising.MAX` assembly targets
AppLovin MAX Unity plugin `8.6.4`. Configure the application SDK key and install
the mediated network adapters from **AppLovin > Integration Manager**; the SDK
key intentionally does not live in the Unity Architect provider asset.

MAX initialization and its process-wide CMP callback are owned by
`UnityArchitect.Platforms.Unity.AppLovinMAX`. When the Privacy MAX provider is
installed, initialize Privacy first; Advertising then reuses the completed SDK
startup. Open or refresh privacy choices only through
`IPrivacyConsentService`; Advertising exposes consent status but does not own
consent UI. Do not call `MaxSdk.InitializeSdk` or
`MaxSdk.CmpService.ShowCmpForExistingUser` from project code.

Create **Unity Architect > Advertising > Providers > MAX**, then create MAX
placement assets from the catalog. Ad-view position, adaptive-banner behavior,
background color, and bounded retry belong to each MAX placement so two banners
can use different positions. Every enabled placement must have an ad unit ID
for the active build platform, and an ad unit ID cannot be shared by multiple
MAX placement IDs because callbacks identify ads by ad unit ID.

The adapter owns SDK callbacks, main-thread dispatch, manual banner visibility,
full-screen completion, rewarded confirmation, revenue normalization, and
capped retry. It does not add a scene object, alter GameFlow, or show app-open
ads automatically. The Editor's MAX stub is useful for callback plumbing only;
consent, mediated networks, store configuration, and frame behavior still need
validation on Android and iOS devices.

## Runtime rules

- Only one full-screen request may own the screen at a time.
- Ad requests fail closed while provider consent is Required, Unknown, or
  Unavailable. A Denied personalization decision may still allow the provider
  to serve limited or non-personalized ads according to its CMP state.
- A reward is granted only from a matching provider completion for a Rewarded
  placement. Ad-free entitlement must never manufacture a rewarded result.
- Remove Ads packages are evaluated by the project access policy. Rewarded
  placements normally leave **Removable** disabled.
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
