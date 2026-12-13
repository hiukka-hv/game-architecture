# {{DISPLAY_NAME}}

{{DESCRIPTION}}

## Requirements

- Unity {{UNITY_VERSION}} or a compatible release.
- `com.unityarchitect.privacy`.
- UniTask, added by the consumer project.

## Adoption

The provider owns no UI. The project's own UI shows its approved notice, then submits `Granted` or `Denied` through
`IPrivacyConsentDecisionService`. Combine it with other providers through
`CompositePrivacyConsentProviderFactoryAsset` when another provider owns a different purpose. Do not store personal
data or consent evidence that needs server-side audit retention.
