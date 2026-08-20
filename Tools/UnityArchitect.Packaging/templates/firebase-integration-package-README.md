# Unity Architect Firebase Integration

Shared process-wide Firebase App initialization used by optional Unity
Architect Firebase provider packages.

The package checks and fixes Firebase dependencies, initializes the default
`FirebaseApp` exactly once, and shares the result between Analytics and Remote
Config adapters. It owns common Firebase App, EDM4U, and UniTask requirements
but does not enable product data collection.

Open Package Setup after importing a Firebase-backed provider. EDM4U is a
shared Git requirement: installing it writes the official clean Git URL
directly to the consumer manifest, and the highest compatible shared minimum
version wins. For Firebase App, use
`Import SDK Archives…`, select the downloaded Firebase SDK folder, review the
validated archive, then run the normal explicit install action.

Import a feature adapter such as `com.unityarchitect.analytics.firebase` or
`com.unityarchitect.remote-config.firebase`; consumers normally do not call the
integration runtime directly.
