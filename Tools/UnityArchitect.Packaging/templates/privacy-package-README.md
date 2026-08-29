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
`PrivacyConfiguration`, add stable purpose IDs to its Catalog, and assign the
provider that owns those purposes. The configuration referenced by the
project's Persistent installer is the project source of truth. Every purpose
must have exactly one owner. Advertising SDK consent remains owned by the
Advertising provider and is not inferred from an app-owned Analytics purpose.

Advanced projects can combine disjoint providers with
`CompositePrivacyConsentProviderFactoryAsset`; every purpose must have exactly
one provider owner. A composite may contain at most one interactive provider;
passive providers can synchronize additional consent state but cannot open a
second consent UI.

The Manager discovers concrete providers from installed packages, validates
purpose coverage, and reports project composition. It never edits a project
installer or external provider dashboard automatically.

Register the runtime through the project composition root:

```csharp
new UnityPrivacyModule(configuration).ConfigureServices(builder.Services);
```

The consuming startup flow must call
`IPrivacyConsentService.InitializeAsync` before optional data collection. Call
`RequestConsentAsync` only while the game owns a valid loading or UI visual.
Use `ShowPrivacyOptionsAsync` to reopen provider-owned privacy settings.

`CanCollect(purposeId)` fails closed unless the service is `Ready` and the
purpose is `Granted` or `NotRequired`. Repeated calls to the same interactive
operation share its in-flight task. A different interactive operation is
rejected while one is active, so consent and settings UI cannot be confused.
Provider factories declare whether they are interactive or passive through
`PrivacyConsentInteractionMode`; invalid multi-CMP compositions fail during
validation instead of presenting duplicate consent dialogs.

Serialized consumers should use `PrivacyPurposeReference`. Its Inspector draws
the Catalog and a purpose picker, preserves missing serialized IDs for repair,
and rejects a purpose that is not present in the assigned Catalog.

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
