# Changelog

## Foundation distribution correction

- Declare the shared Editor UI dependency required by exported authoring assemblies.

## [{{VERSION}}]

- Adds `PrivacyPurposeReference` and its Catalog-backed Inspector picker so
  consumers no longer serialize unchecked purpose strings.
- Preserves missing purpose IDs in the Inspector for explicit repair and keeps
  the empty reference valid for optional policy composition.
- Clarifies that app-owned Analytics purposes and Advertising-provider consent
  have separate owners and must not infer policy from each other.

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
