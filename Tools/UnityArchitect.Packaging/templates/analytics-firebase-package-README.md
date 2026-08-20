# Unity Architect Analytics Firebase

Google Analytics for Firebase adapter for
`com.unityarchitect.analytics`. It uses the shared
`com.unityarchitect.integration.firebase` package and keeps Firebase SDK types
outside gameplay and provider-neutral Analytics contracts.

## Setup

1. Open Package Setup and install Firebase Analytics plus shared Firebase
   requirements.
2. Create `Unity Architect/Analytics/Providers/Firebase`.
3. Assign the provider factory and Analytics Config in project composition.
4. Add `Assets/google-services.json` for Android or
   `Assets/GoogleService-Info.plist` for iOS.

The adapter validates Firebase event and User Property limits before delivery,
applies User Properties through `FirebaseAnalytics.SetUserProperty`, applies
runtime collection changes, and does not call Firebase `SetConsent`.
Application consent policy remains separate and must be applied before
collection is enabled when required. Register reportable User Properties under
Analytics > Custom Definitions in the Firebase console.
