# Changelog

## 0.1.0-beta.20

- MAX consent synchronization uses the game's `AdvertisingConfiguration` under `Assets/` when a template package
  supplies one too, instead of failing on two configurations.

## Foundation distribution correction

- Declare the shared Editor UI dependency required by exported authoring assemblies.

## 0.1.0-beta.17

- Installs EDM4U from its official clean Git UPM URL instead of OpenUPM.
- Raises the validated EDM4U minimum to `1.2.188` and relies on Core's shared
  unpinned-Git minimum-version resolution.

## 0.1.0-beta.16

- Restores EDM4U as a direct Package Setup requirement instead of depending on
  a Unity Architect wrapper package.
- Package Setup writes the selected EDM4U version directly to the consumer
  manifest and keeps only the highest shared registry requirement.

## 0.1.0-beta.15

- Depends on `com.unityarchitect.dependency.edm4u@0.1.0-beta.1` for the single
  project-wide EDM4U requirement.
- Removes the repeated OpenUPM scope and EDM4U row from MAX Package Setup.
- Keeps MAX-specific UniTask and AppLovin SDK requirements unchanged.

## 0.1.0-beta.14

- Keeps EDM4U as a separate UPM package and installs the validated `1.2.186`
  requirement before AppLovin MAX instead of bundling its files.
- Narrows the OpenUPM scope to `com.google.external-dependency-manager`, so it
  does not claim unrelated Google packages.
- Validates `com.applovin.mediation.ads@8.6.4`; Unity may still resolve a higher
  compatible EDM4U version shared by another SDK.

## 0.1.0-beta.13

- Depends on `com.unityarchitect.advertising@0.1.0-beta.25`.
- Clarifies that EDM4U `1.2.182` is the minimum validated requirement and that
  a higher compatible installed version satisfies Package Setup.
- Describes MAX as the advertising provider and advertising-consent owner,
  without the obsolete standalone Privacy-provider wording.

## 0.1.0-beta.12

- Depends on `com.unityarchitect.advertising@0.1.0-beta.24`, which adds the
  distinct Rewarded Interstitial simulator presentation.

## 0.1.0-beta.11

- Depends on `com.unityarchitect.advertising@0.1.0-beta.23` for data-driven
  simulator prefab discovery and shared format metadata resolution.

## 0.1.0-beta.10

- Depends on `com.unityarchitect.advertising@0.1.0-beta.22` for the updated
  placement selector and complete Editor simulator format coverage.

## 0.1.0-beta.9

- Replaces the opaque UniTask commit SHA with the immutable, human-readable
  `2.5.11` release tag.

## 0.1.0-beta.8

- Uses MAX consent as an initialization gate only while MAX is the selected
  Primary Consent Provider. MAX can remain a secondary ad provider without
  owning or duplicating consent UI.
- Depends on `com.unityarchitect.advertising@0.1.0-beta.21` for centralized
  provider consent ownership.

## 0.1.0-beta.7

- Reports MAX consent SDK synchronization directly below the Catalog-backed
  Primary Consent Provider selection in Advertising Manager and the
  Advertising Configuration Inspector.
- Offers inline repair only while MAX is the selected consent owner; disabled
  consent or another provider does not run or display the MAX check.
- Depends on `com.unityarchitect.advertising@0.1.0-beta.20` for the
  provider-neutral consent Editor integration.

## 0.1.0-beta.6

- Uses one MAX consent-state resolver for both SDK initialization and the
  Advertising consent service, preventing the two paths from interpreting the
  same SDK state differently.
- Keeps missing or incomplete GDPR decisions fail-closed while treating an
  explicit denial as a resolved limited-serving state.
- Adds focused EditMode coverage for every normalized MAX consent state.

## 0.1.0-beta.5

- Moves MAX advertising-consent settings onto the existing MAX advertising
  provider asset and removes the separate Privacy provider adapter.
- Synchronizes provider-owned consent settings into the MAX SDK settings before
  build and validates the generated mirror.
- Self-heals a stale MAX SDK settings mirror once after Editor reload/import,
  avoids unchanged writes, and exposes synchronized/out-of-sync status with a
  repair action in the provider Inspector.
- Disables MAX Consent Flow when Advertising consent is off or another
  advertising provider owns consent presentation.

## 0.1.0-beta.4

- Depends on `com.unityarchitect.privacy@0.1.0-beta.3`, which adds the shared
  Privacy Manager used to create, select, and validate the MAX CMP adapter.
- Keeps Advertising configuration separate from the one project-wide Privacy
  configuration.

## 0.1.0-beta.3

- Declares the MAX Privacy adapter as an interactive consent provider so a
  composite configuration cannot activate two consent UIs.
- Limits MAX Privacy build validation and settings guidance to projects that
  actually reference the provider from a scene.
- Depends on `com.unityarchitect.privacy@0.1.0-beta.2` for the provider
  interaction-mode contract.

## 0.1.0-beta.2

- Adds the OpenUPM `com.google` scope and installs EDM4U `1.2.182` before MAX
  so the official MAX package dependency resolves on first setup.

## 0.1.0-beta.1

- Adds production AppLovin MAX placement assets and gateway routing.
- Bundles process-wide MAX SDK initialization and the MAX Privacy/CMP adapter
  in the provider package; no separate Unity Architect integration package is
  required.
- Preserves distinct MAX callback names and immutable provider event data.
- Adds exact SDK setup requirements with optional assembly gating.
