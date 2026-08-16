# Changelog

## [{{VERSION}}]

- Adds one project-wide Primary CMP coordinator based on the provider asset
  referenced by project scenes.
- Preserves inactive provider settings while disabling their interactive
  consent flow, including MAX's global Consent Flow switch.
- Adds provider-neutral validation for missing or duplicate Primary CMPs and
  exposes the coordination contract to provider packages.
- Keeps Composite provider authoring under Advanced while retaining its
  single-interactive-provider invariant.

- Exports provider-neutral consent contracts, immutable snapshots, stable
  purpose IDs, and fail-closed collection decisions.
- Exports `PrivacyConsentCatalog`, Unity provider factory boundaries,
  `CompositePrivacyConsentProviderFactoryAsset`, and `UnityPrivacyModule`.
- Serializes provider lifecycle and UI operations with deterministic
  cancellation and disposal ownership.
- Shares repeated calls to the same interactive operation and rejects a
  conflicting consent/settings operation instead of reporting false success.
- Distinguishes interactive and passive provider factories and rejects a
  composite containing more than one consent-UI owner.
- Routes consent requests only to the interactive child while refreshing
  passive providers without allowing duplicate consent presentation.
- Adds Privacy Manager for Catalog and primary-provider creation, installed
  provider discovery, provider settings, scene-composition status, and
  actionable validation.
- Keeps scenes, installers, GameFlow assets, concrete provider adapters, and
  legal/backend policy outside the base package.
- Declares only the Unity Architect Core dependency and adds no external
  consumer package requirement.
