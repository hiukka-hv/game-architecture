# Changelog

## 0.1.0-beta.6

- Declares the Core dependency required by the Firebase Integration assembly.

## 0.1.0-beta.5

- Installs EDM4U from its official clean Git UPM URL at minimum `1.2.188`.
- Removes the EDM4U OpenUPM scoped-registry requirement.

## 0.1.0-beta.4

- Restores EDM4U as a direct Firebase Integration Package Setup requirement.
- Removes the requirements-only Unity Architect wrapper package dependency.

## 0.1.0-beta.3

- Depends on `com.unityarchitect.dependency.edm4u@0.1.0-beta.1`.
- Removes duplicate EDM4U registry and requirement ownership from Firebase
  Integration while preserving Firebase App and UniTask setup.

## 0.1.0-beta.2

- Uses the shared OpenUPM registry for EDM4U so Package Setup can retain a
  higher compatible version selected by another provider.
- Uses Core's provider-neutral local SDK archive importer for the Firebase App
  tarball instead of requiring a manual project-folder copy.

## 0.1.0-beta.1

- Added process-wide Firebase App dependency validation and initialization.
- Added shared Firebase App, EDM4U, and UniTask package requirements.
- Added SDK-gated assembly activation so missing external packages do not cause
  compiler errors during first import.
