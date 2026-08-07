# AppLovin MAX Runtime

This provider boundary owns the process-wide AppLovin MAX SDK initialization
and CMP callback. Vendor-specific modules must use this runtime instead of
calling `MaxSdk.InitializeSdk` or `ShowCmpForExistingUser` directly.

The first initialization caller owns the SDK startup. In the standard game
composition, Privacy initializes MAX first so the initial consent flow finishes
before Advertising or Analytics starts. Later callers reuse the completed SDK
initialization.

Configure the MAX Terms and Privacy Policy Flow, privacy policy URL, platform
tracking descriptions, Google UMP message, and mediated network partners in the
vendor dashboards and AppLovin Integration Manager before a device build.
