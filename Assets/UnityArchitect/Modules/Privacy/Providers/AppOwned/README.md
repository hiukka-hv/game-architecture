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
