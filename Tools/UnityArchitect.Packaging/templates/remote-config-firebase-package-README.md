# Unity Architect Remote Config Firebase

Firebase Remote Config adapter for `com.unityarchitect.remote-config`. It uses
`com.unityarchitect.integration.firebase` for shared Firebase App
initialization and keeps Firebase SDK types outside provider-neutral contracts.

## Setup

1. Import Remote Config base, Firebase Integration, and this adapter.
2. Open Package Setup and install Firebase Remote Config. Shared Firebase App,
   EDM4U, and UniTask requirements are owned by Firebase Integration.
3. In Remote Config Manager, choose `Create > Firebase Remote Config`, select
   the save folder, and assign the created provider to the config.
4. Add `Assets/google-services.json` for Android or
   `Assets/GoogleService-Info.plist` for iOS.
5. Create matching parameter keys in Firebase Console. Use the configured
   Android or iOS provider-key override where present; Integer maps to Firebase
   Number and JSON remains validated JSON.
6. Test a startup fetch on the target device.

Production uses a 12-hour minimum fetch interval. Development uses zero, and
Custom accepts 0–168 hours. Build validation runs only when a Remote Config
Config actually selects the Firebase provider. SDK-gated assemblies remain
disabled until Firebase App, Firebase Remote Config, and UniTask meet their
declared minimum versions.

The initial beta performs explicit refreshes only. It does not silently open a
real-time listener.
