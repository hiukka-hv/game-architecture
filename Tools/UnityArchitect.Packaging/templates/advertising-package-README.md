# {{DISPLAY_NAME}}

{{DESCRIPTION}}

## Requirements

- Unity {{UNITY_VERSION}} or a compatible release.
- `com.unityarchitect.core@0.1.0-beta.8`.

The base package installs no vendor SDK and has no App Privacy dependency.
Advertising consent is owned by `AdvertisingConfiguration`; a selected vendor
adapter supplies its consent implementation before any configured ad gateway
initializes.

## Shortest setup

1. Open `Tools > Unity Architect > Advertising > Manager`.
2. Create or select an `AdvertisingConfiguration` and its
   `AdvertisingCatalog`.
3. Use **Create Provider** for a new asset, or drag an existing provider asset
   into **Add Existing Provider**. Existing provider adoption registers the
   provider and all placement assets already referenced by its bindings in one
   validated operation.
4. If advertising consent is enabled, select exactly one catalog provider as
   **Primary Consent Provider** from the Catalog-backed dropdown and configure
   consent on that provider asset. Consent stays disabled until the Catalog
   contains a consent-capable provider. Provider packages may surface their
   SDK synchronization status and repair action directly below this selection.
5. Select a provider, then create one of its discovered concrete Ad Types.
   Provider, Format, and runtime Behavior come from the concrete asset type and
   cannot drift through normal Inspector editing.
6. Register `UnityAdvertisingModule` in the project composition root and
   initialize `IAdvertisingService` through GameFlow.
7. Add `UnityAdvertisingScope` to a scene lifecycle root, then place
   `UnityAdvertisingView`, `UnityAdvertisingFullscreen`, or
   `UnityAdvertisingRewarded` beneath it. Native placements use
   `UnityAdvertisingNativeView` on a UI `RectTransform` slot.

In the Unity Editor, production placements are routed automatically through
the package's visual simulator. Do not create separate Simulation placements or
change gameplay placement references for testing. Banner and MREC render at
their configured size/anchor; Interstitial, Rewarded, Rewarded Interstitial,
and App Open expose click, close, reward, and failure controls. Player builds
use the configured production provider and its Android/Apple Ad Unit IDs.

Each simulator prefab references a format-specific UI Toolkit UXML layout under
`Editor/Simulation/Views`. Select the prefab and use **Open Layout in UI
Builder** to edit its hierarchy visually. `AdvertisingSimulationViews.uss`
owns shared styling and explicit Button alignment; the same UXML/USS assets are
used by Live Preview and Editor Play Mode. Preview Label and Accent Color remain
prefab-level cosmetic overrides, while Format Key stays read-only.

Advertising Manager discovers installed provider factory types and shows only
their compiled concrete Ad Types with current project placement counts. New
placements require no code. A new SDK format requires a provider-specific ad
class and runtime implementation; after domain reload the class appears
automatically under its provider.

Assets created before `0.1.0-beta.4` remain runtime-compatible legacy
placements, but Manager creates only concrete provider-specific ad types.

## Runtime API

Placement assets are provider-neutral and use stable Placement Keys. Normal
scene usage calls `Show()` or `Hide()` on the typed Unity component. Advanced
callers can use `IAdvertisingService` directly.

Display placements (Banner and MREC) use `ShowDisplayAsync` and
`SetDisplayVisibleAsync`. A request that starts a provider load returns
`NotReady`; `UnityAdvertisingView` retries when the provider reports `Ready`
instead of holding a gameplay task open indefinitely. Cooldown and session
limits apply only to Fullscreen and Rewarded placements. A session limit of
`0` means unlimited.

`DestroyDisplayAsync` releases a Display provider view and returns it to
`Unknown`; the next Show follows the normal create/load path. Hide only changes
visibility and preserves the loaded view.

Native is a distinct Display format. `UnityAdvertisingNativeView` sends its
normalized screen rectangle through the optional Native-overlay provider
capability before showing the view. Put the component below a
`UnityAdvertisingScope`; dynamically loaded UI Navigation popups should include
that scope in their `UnityUINavigationScopeLifecycleBridge`. The component
observes its owning CanvasGroup: when another popup pauses the owner it hides
the platform-native view, which also removes its click surface, and it only
shows again after the owner becomes visible, interactable, and raycast-enabled.
Layout and orientation changes update the provider only when the rectangle
changes. Scope disposal invokes the component's idempotent destroy path.

The base package supplies Native contracts and Editor simulation but installs
no vendor Native implementation. A provider appears to support Native only
after a concrete provider-specific `NativeAdAsset` and
`IAdvertisingNativeOverlayGateway` implementation are installed. Do not select
MAX or AdMob Native until that provider adapter exists and passes device tests.

`SetRemoved(placementKey, true)` hides an active Display and blocks later ad
requests. The value is runtime session state; this beta does not persist it or
include a Remove Ads Package. Future IAP/User Data/debug integrations can drive
the same API.

Only grant gameplay rewards from `AdvertisingShowResult.RewardEarned` or the
`UnityAdvertisingRewarded.rewardGranted` event. Only one fullscreen request
owns presentation at a time.

### Extensible show conditions

Each placement Inspector has an ordered **Show Conditions** asset list. All listed
conditions must allow presentation; an empty list adds no placement-specific
restriction. Conditions do not block preload, so ads may be ready before a
level, Remote Config, player-state, or another custom rule allows presentation.
Advertising Manager shows the condition count for every provider-bound
placement and opens the exact placement asset for editing.

Integrations and Game code add reusable condition asset types by deriving from
`UnityAdvertisingShowCondition` and returning an
`IAdvertisingAccessPolicy`. Implement
`IAdvertisingAccessPolicyChangeSource` for live state. Existing assets can be
selected or dragged into a placement, and **Create Condition Asset...**
discovers installed concrete types. One asset may be reused by multiple
placements while each placement receives an independent runtime policy. The base Advertising
package has no dependency on Game, Save, Remote Config, or a provider SDK.
Global policies remain supported. Policies that need different loading and
presentation behavior may additionally implement
`IAdvertisingOperationAccessPolicy`.

### Advertising consent and multiple providers

Advertising consent is part of the Advertising package, not the reusable App
Privacy module. When consent is enabled, initialization resolves the selected
Primary Consent Provider before the provider router initializes any ad gateway.
`NotRequired`, `Obtained`, and `Denied` are resolved outcomes; `Denied` permits
the vendor's legally available limited/non-personalized serving mode. Unknown
or failed consent blocks Advertising. A failing ad provider remains degraded
without discarding a different provider that initialized successfully.

Consent changes remain authoritative after initialization. Required, unknown,
unavailable, or degraded consent immediately blocks new preload, show,
Display-visibility, and Native-overlay provider operations, and hides visible
Display/Native placements through the provider's normal hide path. This also
stops provider auto-refresh where the SDK supports it. A later resolved outcome
restores request eligibility only when the selected gateway is ready.

Fullscreen consent is checked again after presentation ownership is acquired
and immediately before the SDK call. A presentation already accepted by an SDK
cannot be retracted safely and completes through its normal close/failure path.

There is still only one consent UI owner. For example, MAX and AdMob may both
serve placements, but either MAX Consent Flow or Google UMP is Primary.
Switching the selected provider preserves provider asset settings while build
synchronization disables MAX Consent Flow whenever MAX is not selected. If
consent is disabled globally, Advertising uses a no-op `NotRequired` service.

If a live condition blocks an active Display or Native placement, the service
hides it. When access returns, listening components reevaluate their existing
show intent; Fullscreen and Rewarded ads are never shown automatically.

Projects may provide `IAdvertisingPresentationGuard` at composition to pause
their game clock and suspend input while a Fullscreen or Rewarded ad owns the
screen. The service retains that lease until the provider closes, completes,
fails, or the service shuts down; caller cancellation only stops that caller
from waiting. Advertising has no direct Time or Input package dependency.

Subscribe to `ImpressionRecorded`, `ClickRecorded`, `RevenuePaid`, and
`FailureReported` for provider-neutral analytics and diagnostics. Records carry
stable placement and provider identity; revenue also carries normalized
precision, while failures carry stage, native error code, and retry metadata.
Do not grant rewards or drive gameplay state from telemetry callbacks.

Provider-specific callbacks remain outside `IAdvertisingService`. When an
integration genuinely needs native SDK semantics, cast the service to
`IAdvertisingProviderExtensionResolver` and request the installed provider's
event interface by its documented provider key. MAX and AdMob expose separate
interfaces and callback names; the base package never merges them into a
generic lifecycle enum.

MAX Banner and MREC assets additionally select provider-default refresh, a
custom refresh interval, or disabled automatic refresh. Refresh of a visible
Display is distinct from retrying a failed load. Other SDK packages can expose
their own provider-specific refresh settings without changing the base API.

## Validation boundary

The Editor simulator validates authoring, production-placement routing,
component lifecycle, Display hide/destroy, fullscreen pause ownership, Removed
state, Native slot layout, popup hide/resume, click blocking, and callback flow.
Real consent, SDK initialization, ad loading/show
callbacks, revenue, mediated networks, store configuration, performance, and
cleanup require the selected production provider and target-device testing.

## Version

`{{VERSION}}` targets Unity {{UNITY_VERSION}}.
