# Firebase Analytics Provider

This optional adapter maps `UnityArchitect.Systems.Analytics` events to Google
Analytics for Firebase. The shared Firebase runtime owns `FirebaseApp`
initialization; this provider owns Analytics collection and Consent Mode only.

The provider follows `AnalyticsConfig.CollectionEnabled`, which is enabled by
default and can be disabled per project. Platform configuration must still
prevent Firebase from collecting before the Unity Architect service applies
the configured state. Advertising consent is owned by the selected Advertising
provider and is not reused as Analytics consent.

Firebase accepts at most 25 parameters per event, 40-character event and
parameter names, and 100-character standard string values. Provider validation
rejects invalid events before they enter the queue.

Fresh-project setup requires the official Firebase App and Analytics UPM
packages plus `google-services.json` for Android and
`GoogleService-Info.plist` for iOS. Do not mix Firebase UPM and `.unitypackage`
installation methods.
