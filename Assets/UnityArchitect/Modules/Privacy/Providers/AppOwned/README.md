# App-Owned Privacy Provider

This provider persists one explicit application-owned consent decision in
`PlayerPrefs`. A policy-version change invalidates the stored decision and
returns the purpose to `Unknown`, so dependent modules remain fail-closed.

The provider deliberately owns no UI. Product UI resolves
`IPrivacyConsentDecisionService` and submits `Granted` or `Denied` after it has
shown the project's approved notice and captured the player's choice.

Use it as a child of `CompositePrivacyConsentProviderFactoryAsset` when another
provider, such as AppLovin MAX, owns a different purpose. Do not use it to store
personal data or consent evidence that requires server-side audit retention.

## Purpose authoring

In Privacy Manager, the provider Inspector uses the selected Privacy
Configuration's catalog for Purpose ID choices. When inspecting the provider
asset directly, choose **Catalog Context** first. That context is Editor-only;
runtime still receives the catalog from Privacy Configuration. The stored ID is
preserved when missing or duplicated, and an outdated menu cannot overwrite it.
New provider string fields may opt into the base provider Inspector with
`PrivacyPurposeIdAttribute`; providers with custom Inspectors own their equivalent
catalog-aware workflow.
