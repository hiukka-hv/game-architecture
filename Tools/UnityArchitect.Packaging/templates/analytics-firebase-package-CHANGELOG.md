# Changelog

## Foundation distribution correction

- Declare the shared Editor UI dependency required by exported authoring assemblies.

## 0.1.0-beta.7

- Keeps Firebase collection state separate from application consent state and
  no longer calls `FirebaseAnalytics.SetConsent`.
- Depends on `com.unityarchitect.analytics@0.1.0-beta.3`.

## 0.1.0-beta.6

- Depends on `com.unityarchitect.integration.firebase@0.1.0-beta.5`, which
  installs EDM4U through its official clean Git UPM URL.

## 0.1.0-beta.5

- Depends on `com.unityarchitect.integration.firebase@0.1.0-beta.4`, which
  installs EDM4U directly through Package Setup without a wrapper package.

## 0.1.0-beta.4

- Depends on `com.unityarchitect.integration.firebase@0.1.0-beta.3`, which
  delegates the project-wide EDM4U requirement to
  `com.unityarchitect.dependency.edm4u@0.1.0-beta.1`.

## 0.1.0-beta.3

- Uses Firebase Integration beta.2 and Core's provider-neutral local SDK
  archive workflow for Firebase product tarballs.

## 0.1.0-beta.2

- Added Firebase User Property synchronization, removal, cross-platform-safe
  name/value validation, reserved-name validation, and the 25-property limit.
- Synchronizes pending User Properties before queued events are flushed.

## 0.1.0-beta.1

- Added Firebase Analytics provider, validation, and provider factory.
- Added Android/iOS fail-closed startup build validation.
- Added shared Firebase Integration dependency and Firebase Analytics package
  requirement.
- Added SDK-gated Runtime and Editor assemblies.
- Limited consent synchronization to Firebase `AnalyticsStorage` so Analytics
  cannot overwrite Advertising consent.
