# AppLovin MAX Provider Runtime

This internal boundary owns process-wide AppLovin MAX SDK initialization and
CMP callbacks for the single `com.unityarchitect.advertising.applovin-max`
package. Its Advertising and Privacy adapters must use this runtime instead of
calling `MaxSdk.InitializeSdk` or `ShowCmpForExistingUser` directly.

The first initialization caller owns SDK startup. When MAX is the selected
Privacy provider, Privacy initializes MAX first so consent finishes before
Advertising starts. Later callers reuse the completed initialization. When a
different CMP is selected, that Privacy flow completes before MAX Advertising
initialization and MAX must not present a second consent UI.

Configure the MAX Terms and Privacy Policy Flow, privacy policy URL, platform
tracking descriptions, Google UMP message, and mediated network partners in the
vendor dashboards and AppLovin Integration Manager before a device build.
