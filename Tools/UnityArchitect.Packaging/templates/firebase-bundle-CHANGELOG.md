# Changelog

## [{{VERSION}}]

- **Fix:** a Remote Config key that cannot be read as its type keeps its default and is named in the log; the other
  keys take their new values. Needs the core bundle after 1.0.0-beta.84.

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
