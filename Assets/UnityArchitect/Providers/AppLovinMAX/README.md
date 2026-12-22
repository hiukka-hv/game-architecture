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

## Usage

```csharp
// Advertising or Privacy adapter; the first caller starts the SDK.
MaxSdkBase.SdkConfiguration configuration =
    await AppLovinMaxRuntime.InitializeAsync(adUnitIds, cancellationToken);

// Consent form for an existing user; concurrent callers share one form.
MaxCmpError error = await AppLovinMaxCmpCoordinator.ShowForExistingUserAsync(cancellationToken);
```

A caller's cancellation ends only that caller's wait. A failed start reaches the
caller and the next call retries. After a failed first result (an offline launch) the runtime keeps listening: when
MAX later reports success it raises `InitializationRecovered` once, and the MAX Advertising gateway refreshes its
consent state so ads can load. Tests in `Tests/Editor` replace the SDK calls
through internal seams; nothing public changes.