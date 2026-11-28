---
knowledgeType: decision
topics: advertising, provider sdk, consent, packaging
scope: MAX and AdMob provider integration
claimState: mixed
confidence: medium
verifiedAt: 2026-08-16
evidence: dated project exports, approved provider boundary and vendor references recorded below
freshness: version-bound
invalidatedBy: changed owning source, contracts, versions or contrary observations; reconcile before reuse
---

# Advertising Provider SDK Integration

## Record authority

Metadata reconciled on 2026-10-14 without rerunning the recorded checks.
The body retains its historical source observations and evidence limits;
wording such as current or verified refers to the recorded context, not today's
working tree. Undated evidence remains undated. Reconcile owning source and
versions before treating a historical implementation claim as current.

Vendor versions below are dated observations, not current upgrade advice.
The Puzzle adoption procedure is historical; do not resume that retired
consumer workflow without explicit scope. Current distribution work has its
own [plan](../../Documentation/History/FoundationDistributionPlan.md).

## Status and evidence boundary

This record captures verified project and vendor facts plus the provider design
approved on 2026-08-15. The base, MAX, and AdMob implementations are exported
and consumer-compilable as local beta packages. Device behavior remains
unverified until the corresponding target checkpoints pass. Do not promote
device behavior, mediation compatibility, or callback ordering to a reusable
fact from compilation or Editor simulation alone.

## Project facts

- `com.unityarchitect.advertising` is the provider-neutral package. Gameplay
  uses stable placement assets and `IAdvertisingService`; vendor Ad Unit IDs
  stay inside provider bindings.
- The base service already owns readiness snapshots, show results,
  impressions, clicks, revenue, failures, removal state, conditions, and
  display/fullscreen/rewarded presentation ownership.
- AppLovin MAX source exists under
  `Assets/UnityArchitect/Modules/Advertising/Providers/MAX`, but it must be
  exported separately from the base Advertising package.
- AppLovin initialization and CMP coordination are shared implementation code
  under `Assets/UnityArchitect/Providers/AppLovinMAX`. They are exported inside
  the complete MAX provider package and used directly by its Advertising
  consent service without exposing another package to consumers.
- AdMob provider source exists under
  `Assets/UnityArchitect/Modules/Advertising/Providers/AdMob`; its Google UMP
  advertising-consent service is exported in the same provider package.
- Package Setup schema 2 supports confirmed scoped-registry changes before it
  queues the pinned external SDK installation.
- The verified local outputs on 2026-08-16 are Advertising `0.1.0-beta.25`,
  MAX `0.1.0-beta.13`, and AdMob `0.1.0-beta.7`. All three outputs pass package
  verification, and the Puzzle consumer compiles against MAX and Google Mobile
  Ads with explicit Rewarded, Rewarded Interstitial, and Native test content.

## Approved package boundary

- Keep the base Advertising package free of vendor SDK dependencies.
- Export MAX Advertising, shared SDK initialization, and the MAX CMP consent
  service together as `com.unityarchitect.advertising.applovin-max`.
- Export AdMob Advertising and its Google UMP consent service together as
  `com.unityarchitect.advertising.admob`.
- Provider packages depend on provider-neutral Advertising, not on the App
  Privacy package. Consumers never install a Unity Architect `integration.*`
  package merely to use an advertising provider.
- SDK-dependent assemblies use package version defines plus define constraints
  so importing the provider package before its SDK does not create compiler
  errors. Missing SDK setup remains visible through the always-available Core
  Package Setup Editor assembly.
- During local beta, the consumer explicitly references every local Unity
  Architect package. Future registry releases can resolve semantic package
  dependencies transitively.

## Advertising consent ownership boundary

- Installing a provider makes its Advertising consent implementation available;
  it does not grant that provider permission to present consent automatically.
- `AdvertisingConfiguration` enables consent and selects exactly one catalog
  provider as Primary Consent Provider. Advertising gateways never present
  consent UI and initialize only after that service resolves consent.
- The selected advertising provider asset is the authoring source of truth.
  Editor/build coordination enables only that provider's interactive flow and
  fails safe when the selection is missing or unsupported.
- MAX treats `ProjectSettings/AppLovinInternalSettings.json` as a generated
  SDK mirror. Synchronize it once after domain reload/package import, on
  provider or Advertising configuration save, and before build. Compare first
  and avoid unchanged writes so Editor reload recovery does not create import
  churn. Preserve unrelated ATT/localization fields, show explicit sync health
  in the provider Inspector, and keep a manual repair action for recovery.
- With MAX and AdMob together, either MAX CMP or direct Google UMP may be the
  Primary Consent Provider. MAX selection enables MAX's global Consent Flow;
  Google UMP
  selection disables that MAX flow before UMP owns consent presentation.
- Importing a second provider preserves the current primary selection. Changing
  the primary is explicit and does not reset stored consent automatically.
- Live consent snapshots remain authoritative after initialization. Unresolved
  or degraded consent blocks new provider operations immediately and hides
  visible Display/Native placements through the gateway's normal hide path so
  provider auto-refresh stops. `Denied` is a resolved limited-serving outcome
  and does not mean personalized consent.
- Recheck consent after acquiring fullscreen presentation ownership and before
  calling the provider SDK. A request already accepted by the SDK cannot be
  retracted safely; let it complete through its close/failure callback and
  block every later request.
- Google UMP uses `ConsentInformation.Update`,
  `ConsentForm.LoadAndShowConsentFormIfRequired`, and
  `ConsentForm.ShowPrivacyOptionsForm`. `ConsentInformation.CanRequestAds`
  gates Google ad requests, but `ConsentStatus.Obtained` does not prove a
  personalized-advertising grant. Keep the normalized personalization purpose
  fail-closed unless a provider can prove that decision.

## Callback boundary

Do not combine unrelated SDK callbacks into one lifecycle callback plus an
enum. This makes call sites branch on a generic event and hides real vendor
semantics.

The provider-neutral service exposes only semantics that are stable across
providers:

- `Changed` for immutable readiness and availability snapshots;
- `ShowCompleted` for the gameplay-facing show result;
- `ImpressionRecorded`;
- `ClickRecorded`;
- `RevenuePaid`;
- `FailureReported`.

MAX exposes a separate `IMaxAdvertisingEventSource` with one event per MAX
callback family. Public names stay close to the SDK while following project
naming conventions:

- `AdLoaded` and `AdLoadFailed`;
- `AdDisplayed`, `AdDisplayFailed`, and `AdHidden`;
- `AdClicked` and `AdRevenuePaid`;
- `AdReceivedReward`;
- `AdExpanded` and `AdCollapsed` for Banner and MREC only.

AdMob exposes a separate `IAdMobAdvertisingEventSource`:

- `AdLoaded` and `AdLoadFailed`;
- `AdPaid`, `AdImpressionRecorded`, and `AdClicked`;
- `AdFullScreenContentOpened`, `AdFullScreenContentClosed`, and
  `AdFullScreenContentFailed`;
- `UserEarnedReward`.

Provider event payloads are provider-owned immutable records with the stable
placement identity, format, mediated network, and relevant error/reward data.
Do not expose `MaxSdk.AdInfo`, Google Mobile Ads ad objects, or other vendor
objects through public Unity Architect APIs; an SDK update must not force game
code to change.

Provider callbacks also feed the existing normalized service events where the
meaning is exact. They do not replace the provider-specific event:

- MAX displayed callbacks may record the MAX impression point; AdMob uses its
  explicit impression callback.
- Paid/revenue callbacks feed `RevenuePaid`.
- Load and presentation failures feed `FailureReported` with the correct
  stage.
- Rewards are granted only from MAX `AdReceivedReward` or AdMob
  `UserEarnedReward`, never from close/dismiss callbacks.

## Verified vendor facts (2026-08-16)

### AppLovin MAX

- The latest verified official Unity release is `8.6.4`:
  <https://github.com/AppLovin/AppLovin-MAX-Unity-Plugin/releases>.
- The official UPM registry is
  `https://unity.packages.applovin.com/` and uses the
  `com.applovin.mediation.*` scopes.
- Registry metadata for MAX `8.6.4` declares an exact dependency on
  `com.google.external-dependency-manager@1.2.182`. The AppLovin registry does
  not supply that package; OpenUPM publishes the required version under the
  `com.google` scope. Package Setup must therefore configure both registries
  and install EDM4U before adding MAX.
- MAX Unity APIs must be called on the Unity main thread:
  <https://developers.applovin.com/en/max/unity/overview/integration/>.
- Banner and MREC expose loaded, load-failed, clicked, revenue-paid,
  expanded, and collapsed callbacks:
  <https://developers.applovin.com/en/max/unity/ad-formats/banner-and-mrec-ads/>.
- The existing Unity adapter supports Banner, MREC, Interstitial, Rewarded,
  and App Open. Do not advertise MAX Native support until an official Unity
  API or a separately validated native bridge exists.

### Google Mobile Ads / AdMob

- The latest verified released Git tag is `v11.3.0`:
  <https://github.com/googleads/googleads-mobile-unity/releases/tag/v11.3.0>.
- The UPM package is `com.google.ads.mobile@11.3.0` and requires
  `com.google.external-dependency-manager@1.2.187`:
  <https://github.com/googleads/googleads-mobile-unity/blob/v11.3.0/packages/com.google.ads.mobile/package.json>.
- The supported OpenUPM registry is `https://package.openupm.com` with scope
  `com.google`:
  <https://developers.google.com/admob/unity/quick-start>.
- Android and iOS App IDs remain explicit vendor settings. Consent/request
  restrictions must be applied before `MobileAds.Initialize` when required.
- Google Mobile Ads `11.3.0` requires `MobileAds.Initialize` on the Unity main
  thread for the Android Next-Gen SDK. Keep all Unity SDK entry points and
  callbacks behind an explicit main-thread boundary rather than relying on a
  provider callback's current execution context.
- The official settings asset remains vendor-owned at
  `Assets/GoogleMobileAds/Resources/GoogleMobileAdsSettings.asset`; validate
  its Android/iOS App IDs and link to the vendor settings window instead of
  copying credentials into Unity Architect provider assets.
- The current API supports Banner, Interstitial, Rewarded, Rewarded
  Interstitial, App Open, and Native Overlay. MREC is a BannerView using the
  medium-rectangle size.
- Native Overlay exposes explicit load, show, hide, destroy, impression,
  click, paid, and external-fullscreen-content behavior:
  <https://developers.google.com/admob/unity/reference/class/google-mobile-ads/api/native-overlay-ad>.
- A changelog entry on the repository default branch is not proof that a
  version is released. Pin only a published registry version or official tag,
  then let Package Setup report newer versions separately.

## Package Setup decision

- Extend the requirement manifest with optional scoped-registry declarations
  while preserving schema-1 manifests.
- Installation remains user initiated. Before changing `Packages/manifest.json`,
  show the exact registry name, URL, and scopes for confirmation.
- Merge scopes into an existing registry with the same URL instead of adding a
  duplicate. Reject name/URL conflicts with an actionable message.
- Persist the package queue across domain reload. Configure registries first,
  let Unity resolve, then add exact recommended package identifiers one at a
  time.
- `Check Updates` may query and display a newer compatible registry version.
  It must not install an unvalidated latest SDK automatically. Updating the
  provider requirement and provider beta version is the approval point for a
  new recommended SDK.

## Validation sequence

1. Import the provider package without the vendor SDK and verify that no
   provider runtime assembly compiles and no missing-reference error appears.
2. Use Package Setup to inspect the exact registry mutation and install the
   pinned SDK.
3. Compile Core Package Management, base Advertising, and every
   Advertising/shared-runtime assembly bundled by the provider.
4. Run focused callback-mapping tests for load, failure, display/open, close,
   impression, click, revenue, reward, retry, and disposal/unsubscription.
   Also verify that live unresolved/degraded consent blocks preload, show,
   Display, and Native operations, hides visible provider views, and stops
   refresh while Denied permits limited serving.
5. Verify Advertising Manager discovery, provider asset creation, platform Ad
   Unit ID validation, and vendor App ID/SDK-key validation.
6. Export local beta packages atomically and import them into Puzzle without
   editing package source in Puzzle.
7. Run Editor simulation, then Development Builds on Android and iOS. Validate
   callback order, main-thread marshaling, close/failure cleanup, reward
   exactly once, background/foreground App Open behavior, Native overlay
   visibility, and shutdown.

## Known failure modes

- Adding a package before its scoped registry exists can make the entire UPM
  dependency graph invalid.
- Adding MAX before EDM4U is available produces an invalid-dependency failure
  even when the AppLovin registry itself is configured. Treat external SDK
  dependencies declared by vendor package metadata as explicit ordered setup
  requirements when their source is outside the vendor registry.
- Starting `Client.Add`, search, list, or resolve operations concurrently can
  corrupt the setup flow; serialize mutations.
- A provider callback may arrive off the Unity main thread. Copy vendor values
  immediately and dispatch Unity/state work to the main thread.
- Revenue callbacks are not reward callbacks and close callbacks are not proof
  that a reward was earned.
- Display ads can produce multiple refresh revenue/impression cycles. Deduplicate
  only where the vendor contract identifies the same impression; do not
  suppress legitimate refreshes.
- Editor simulation validates Unity ownership and UI behavior, not real SDK,
  mediation, store configuration, or device callback order.

## Hypotheses

Current applicability outside the recorded source/version/host is unverified.
Compare the owning implementation and repeat only affected contract or workflow
checks before promoting that applicability. The recorded narrower evidence is
retained; this section does not assert a new cause, fix or runtime result.
