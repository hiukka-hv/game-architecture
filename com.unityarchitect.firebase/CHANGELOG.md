# Changelog

## [1.0.0-beta.5]

- **Fix:** Firebase Analytics collects from the moment the app opens, so `first_open` and `session_start` are
  recorded. This holds when every `AnalyticsConfig` has collection on and `NeverAsk` (the default); with `AlwaysAsk`
  it still waits for consent. Advertising storage, ad user data, ad personalization and the advertising id start off.
- **Fix:** analytics storage is granted before collection turns on, so `first_open` carries the user id.
- Disposing the provider no longer turns collection off for the next launch.
- An install that already missed `first_open` does not get it later.

## [1.0.0-beta.4]

- **Fix:** a Remote Config key that cannot be read as its type keeps its default and is named in the log; the other
  keys take their new values. Needs core 1.0.0-beta.85.

## [1.0.0-beta.3]

- Android: a custom main manifest made from Unity's template builds as it is. It lists both Unity activities as
  launchers; the generated manifest keeps only the one Player Settings > Application Entry picks, then gets the
  Firebase defaults. The file under Assets is not changed.

## [1.0.0-beta.2]

- Android: the build writes the Firebase consent defaults (all off) into Unity's generated manifest and stops when
  the manifest has no single launcher activity. Games keep Unity's own manifest; delete a hand-written
  `Assets/Plugins/Android/AndroidManifest.xml` that only carried Firebase lines.
- iOS: the build writes the same defaults into Info.plist.
- Runtime: Consent Mode v2 follows Analytics collection; ad storage, ad user data and ad personalization stay denied.

## [1.0.0-beta.1]

- First bundled release: one git package instead of one registry package per module.
