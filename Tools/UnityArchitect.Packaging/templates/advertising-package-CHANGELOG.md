# Changelog

## 0.1.0-beta.27

- Declares the Threading dependency required by the Advertising assembly.

## Foundation distribution correction

- Declare the shared Editor UI dependency required by exported authoring assemblies.

## [{{VERSION}}]

- Completes the consumer-facing simulator documentation for Rewarded
  Interstitial and keeps all discovered format coverage explicit.
- Gives Rewarded Interstitial its own Bonus Break UXML presentation, reward
  offer card, styling, and completion controls instead of mirroring Rewarded.
- Discovers simulator prefabs through the
  `AdvertisingSimulation{Format}` naming convention instead of maintaining a
  hard-coded format list in both the presenter and Inspector.
- Resolves preview behavior from cached installed ad-format metadata, keeping
  Rewarded Interstitial and future provider formats aligned automatically.
- Adds a dedicated Rewarded Interstitial Editor simulator prefab while reusing
  the established Rewarded UI Toolkit presentation and callbacks.
- Displays placement selectors as `Placement ID — Ad Type — Provider` using
  human-readable format metadata instead of internal snake-case format keys.
- Suggests stable snake-case Placement IDs from authoring names, including
  camel-case, acronym, separator, and letter-number boundaries.
- Assigns advertising-consent ownership to exactly one configured provider
  gateway. Secondary SDK providers initialize without presenting or gating on
  their own consent UI.
- Labels the optional project access-policy override clearly in Advertising
  Manager and the configuration Inspector.
- Separates provider creation from existing-provider adoption. Dragging an
  existing provider registers both the provider and every valid placement in
  its bindings without leaving a partial Catalog on validation failure.
- Replaces the free-form Primary Consent Provider object field with a
  Catalog-backed dropdown and keeps consent disabled until a consent-capable
  provider is available.
- Adds a provider-neutral Editor integration surface so the selected consent
  provider can show cached SDK synchronization status and an inline repair
  action without coupling the base package to a vendor SDK.
- Owns advertising consent inside `AdvertisingConfiguration` and removes the
  base package dependency on Unity Architect Privacy.
- Gates vendor SDK initialization on the one selected Primary Consent Provider
  when consent is enabled; unresolved or failed consent remains fail-closed.
- Treats denied consent as a resolved limited-serving outcome rather than
  blocking all ads.
- Applies live consent changes to every new preload, show, Display, and Native
  operation and unsubscribes consent observation during service disposal.
- Hides visible Display and Native placements when consent becomes unresolved,
  stopping provider refresh, and rechecks consent immediately before a
  fullscreen SDK presentation call.
- Adds Advertising Manager visibility for consent enablement, selected provider,
  and access policy configuration.
- Preserves provider-router partial success so one failed ad provider does not
  discard another provider that initialized successfully.

## 0.1.0-beta.17

- Adds provider extension discovery without coupling base contracts to an SDK.
- Adds an SDK Setup shortcut in Advertising Manager.

- Converts placement Show Conditions from embedded managed references into
  reusable `ScriptableObject` assets with drag/select assignment, type-aware
  asset creation, duplicate-reference validation, and independent runtime
  policy instances per placement.
- Keeps configured Display simulator `UIDocument` instances active and changes
  visibility through the UI Toolkit root, preventing a re-enabled document from
  showing an empty replacement visual tree while the service reports Visible.
- Initializes inactive-staged simulator instances before building their UI
  Toolkit document, while registering Display instances first so Native layout
  callbacks cannot create a duplicate view during configuration.
- Rolls back partially configured Display and Fullscreen simulator views and
  reports an actionable invariant when a `UIDocument` root is unavailable.
- Deduplicates failed Native layout attempts so a persistent provider or
  simulator failure cannot emit the same exception every frame; explicit
  lifecycle, provider, and layout changes can still retry.
- Adds provider-neutral, per-placement Show Conditions with ordered AND
  composition, automatic custom-type discovery, validation, and Manager
  visibility without adding Game or Remote Config dependencies.
- Separates `Preload` and `Present` access evaluation while preserving legacy
  `IAdvertisingAccessPolicy` implementations; placement Show Conditions gate
  presentation only.
- Propagates live condition changes so blocked Display and Native placements
  hide immediately and can recover when access returns without auto-presenting
  Fullscreen ads.
- Prevents the active Native simulator prefab from re-entering its own layout
  creation by constructing all simulator views under an inactive staging root.
- Removes the recursive Native reconcile restart that could turn a synchronous
  simulator/provider failure into a `StackOverflowException` and Editor crash.
- Adds Native as a provider-discovered Display format with an exact
  RectTransform-to-normalized-viewport layout contract.
- Adds `UnityAdvertisingNativeView` and a CanvasGroup lifecycle relay that hide
  the platform-native click surface while its owning popup is paused and show
  it again only after popup resume completes.
- Adds the optional provider-side Native overlay capability without claiming
  Native support for MAX, AdMob, or another SDK before its adapter implements
  the real device API.
- Adds a UI Toolkit Native simulator prefab, UXML layout, live preview, and
  screen-rectangle positioning for popup lifecycle validation.
- Moves Banner, MREC, Interstitial, Rewarded, and App Open simulator hierarchy
  into format-specific UI Toolkit UXML assets with a shared editable USS, so UI
  Builder, Live Preview, and Play Mode use one visual source.
- Defines Button vertical alignment and symmetric padding explicitly instead of
  inheriting different Editor and transient runtime theme defaults.
- Adds **Open Layout in UI Builder** to simulator prefab inspectors and validates
  every required named binding before showing an ad.
- Adds a non-destructive live Inspector preview for all five simulator prefabs,
  including device aspect ratios, safe areas, Display layout options, and
  interactive click/completion controls without entering Play Mode.
- Renames the cosmetic Format Label field to Preview Label while preserving
  existing prefab serialization and keeping Format Key read-only.
- Scales Editor simulator panels from a shared reference resolution, converts
  device safe areas into panel space, and keeps layouts readable across Game
  View zoom levels and target aspect ratios.
- Gives Banner and MREC distinct responsive creatives and gives Interstitial,
  Rewarded, and App Open format-specific fullscreen presentation while
  preserving the same provider-neutral callbacks.
- Supplies transient Runtime UI Toolkit themes, built-in font ownership, and
  explicit overlay ordering for code-created simulator panels.
- Replaces the temporary IMGUI simulator with responsive Runtime UI Toolkit
  views for Banner, MREC, Interstitial, Rewarded, and App Open testing.
- Moves the Editor simulator prefab component into the runtime-capable assembly
  behind `UNITY_EDITOR`, so Unity can instantiate simulator prefabs during Play
  Mode without shipping simulator behavior in Player builds.
- Routes production placements through a visual Editor-only simulator without
  requiring Simulation providers or duplicate test placement IDs.
- Adds Banner, MREC, Interstitial, Rewarded, and App Open simulator prefabs with
  click, close, reward, failure, visibility, and destroy behavior.
- Adds explicit Display destruction and provider cleanup while keeping Hide as
  a reusable visibility operation.
- Adds an optional fullscreen presentation guard so project composition can own
  game-clock pause and input suspension until the real provider completion.
- Replaces editable provider-format capability lists with discoverable concrete
  provider ad types: provider metadata is declared on the concrete class and
  Format metadata is inherited from shared Banner, MREC, Interstitial,
  Rewarded, or App Open bases.
- Reworks Advertising Manager around **Add Provider**, provider selection,
  compact Ad Type rows, existing placement counts, and exact-type creation.
- Keeps beta.3 generic placement assets readable as legacy content while
  preventing new legacy creation.
- Makes provider capabilities the only normal authoring source for Ad Format,
  derives Behavior from the selected descriptor, and adds repair guidance for
  stale or unsupported placement mappings.
- Shows each provider's supported Format Key to Behavior mapping read-only in
  Advertising Manager.
- Replaces provider-specific placement assets with one provider-neutral
  placement model using provider-registered format keys and stable Display,
  Fullscreen, and Rewarded behaviors.
- Moves Android and Apple Ad Unit IDs into provider bindings and validates
  one provider owner per catalog placement.
- Removes Enabled, Removable, and the premature Remove Ads Package authoring
  surface; adds runtime `IsRemoved`/`SetRemoved` state instead.
- Adds `UnityAdvertisingScope`, Display, Fullscreen, and Rewarded components so
  scene objects can own their ad lifecycle without string-based gameplay calls.
- Adds Advertising Manager provider discovery and vendor-free Editor simulation
  for production placement assets.
- Keeps vendor SDKs, production provider adapters, concrete Privacy providers,
  scenes, GameFlow assets, persistence, IAP, and Remove Ads policy outside the
  base package.
