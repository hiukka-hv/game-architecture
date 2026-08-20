# Firebase Runtime

This shared runtime is packaged as
`com.unityarchitect.integration.firebase`. It owns the process-wide
`FirebaseApp` dependency check and default-app initialization. Optional
Firebase-backed modules call it rather than initializing Firebase independently.

The package owns common Firebase App, EDM4U, and UniTask requirements. Package
Setup installs EDM4U from its official clean Git URL, deduplicates identical
shared requirements by package name, and selects the highest stable minimum
requested by installed modules. Firebase App remains an explicit local
archive: use Package Setup's provider-neutral `Import SDK Archives…` action to
select the downloaded Firebase SDK folder, then install the reviewed
requirements. The package does not enable product data collection or provide
gameplay APIs. Each product adapter owns only its product SDK, collection
state, and platform validation.
