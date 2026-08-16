# Firebase Analytics Provider

This optional adapter maps `UnityArchitect.Systems.Analytics` events to Google
Analytics for Firebase. The shared Firebase runtime owns `FirebaseApp`
initialization; this provider owns Analytics collection and Consent Mode only.

The provider follows the Analytics service collection state, which starts from
`AnalyticsConfig.CollectionEnabled` and can change at runtime. Platform
configuration keeps collection disabled before managed startup. The adapter
changes only Firebase `AnalyticsStorage`; Advertising consent types are never
overwritten.

Firebase accepts at most 25 parameters per event, 40-character event and
parameter names, and 100-character standard string values. Provider validation
rejects invalid events before they enter the queue.

Fresh-project setup imports `com.unityarchitect.integration.firebase`, then
installs the official Firebase App and Analytics UPM archives through Package
Setup. Add `google-services.json` for Android or `GoogleService-Info.plist` for
iOS. Do not mix Firebase UPM and `.unitypackage` installation methods.
