# {{DISPLAY_NAME}}

{{DESCRIPTION}}

## Requirements

- Unity {{UNITY_VERSION}} or a compatible release.
- `com.unityarchitect.core@0.1.0-beta.7`.

The base package has no external consumer dependency. Concrete CMP, platform,
or app-owned provider adapters are separate adoption choices and are not
included in this package.

## Adoption

Open `Tools > Unity Architect > Privacy > Manager`. Create or select a
`PrivacyConsentCatalog`, add stable purpose IDs, and create or select the one
primary `UnityPrivacyConsentProviderFactoryAsset`. A new Catalog starts with
`ads_personalization`. The provider assigned to the Persistent-scene Privacy
installer is the project source of truth. Privacy Manager detects that scene
reference, enables only the matching interactive CMP flow, and reports an
error when no Primary CMP or more than one Primary CMP is referenced.

Provider settings are preserved when the Primary CMP changes, but the inactive
provider cannot present consent. Selecting AppLovin MAX enables its global MAX
Consent Flow; selecting Google UMP disables that MAX flow and lets UMP own
`ConsentInformation.Update`, the required form, and Privacy Options. This
prevents two installed ad SDKs from presenting two consent experiences.

Advanced projects can combine disjoint providers with
`CompositePrivacyConsentProviderFactoryAsset`; every purpose must have exactly
one provider owner. A composite may contain at most one interactive provider;
passive providers can synchronize additional consent state but cannot open a
second consent UI.

The Manager discovers concrete providers from installed packages, embeds their
custom settings Inspector, validates purpose coverage, and reports whether the
Catalog and provider are referenced by the same project scene. It never edits a
project installer or external CMP dashboard automatically.

Register the runtime through the project composition root:

```csharp
builder.Modules.Add(new UnityPrivacyModule(catalog, providerFactory));
```

The consuming startup flow must call
`IPrivacyConsentService.InitializeAsync` before optional data collection. Call
`RequestConsentAsync` only while the game owns a valid loading or UI visual.
Use `ShowPrivacyOptionsAsync` to reopen provider-owned privacy settings.

Google UMP's `CanRequestAds` permits the Google SDK to serve in its legally
selected mode, but UMP does not expose whether personalized advertising was
granted. The normalized `ads_personalization` purpose therefore remains
fail-closed unless the selected provider can prove that grant.

`CanCollect(purposeId)` fails closed unless the service is `Ready` and the
purpose is `Granted` or `NotRequired`. Repeated calls to the same interactive
operation share its in-flight task. A different interactive operation is
rejected while one is active, so consent and settings UI cannot be confused.
Provider factories declare whether they are interactive or passive through
`PrivacyConsentInteractionMode`; invalid multi-CMP compositions fail during
validation instead of presenting duplicate consent dialogs.

The package deliberately owns no scene, installer, GameFlow asset, legal copy,
backend enforcement, or concrete provider SDK. Those remain explicit project
composition responsibilities.

## Validation boundary

Compilation validates the base contracts and assembly direction. Validate
region and age rules, native UI presentation, persistence, policy changes,
revocation, offline behavior, store requirements, and shutdown with the
selected provider in Play Mode and on target devices.

## Version

`{{VERSION}}` targets Unity {{UNITY_VERSION}}.
