# Firebase Runtime

This shared runtime is packaged as
`com.unityarchitect.integration.firebase`. It owns the process-wide
`FirebaseApp` dependency check and default-app initialization. Optional
Firebase-backed modules call it rather than initializing Firebase independently.

The package also owns common Firebase App, EDM4U, and UniTask requirements. It
does not enable product data collection or provide gameplay APIs. Each product
adapter owns only its product SDK, collection state, and platform validation.
