# Unity Architect Firebase Integration

Shared process-wide Firebase App initialization used by optional Unity
Architect Firebase provider packages.

The package checks and fixes Firebase dependencies, initializes the default
`FirebaseApp` exactly once, and shares the result between Analytics and Remote
Config adapters. It owns common Firebase App, EDM4U, and UniTask requirements
but does not enable product data collection.

Import a feature adapter such as `com.unityarchitect.analytics.firebase` or
`com.unityarchitect.remote-config.firebase`; consumers normally do not call the
integration runtime directly.
