# Unity Architect Advertising AppLovin MAX

Adds AppLovin MAX Banner, MREC, Interstitial, Rewarded, and App Open placement
assets to `com.unityarchitect.advertising`. The same package also contains the
shared MAX SDK initialization boundary and MAX advertising-consent service;
consumers do not install a separate integration or Privacy adapter package.

Use `Tools > Unity Architect > Advertising > Manager`, enable consent in the
project's `AdvertisingConfiguration`, and select the existing MAX advertising
provider as **Primary Consent Provider** only when MAX owns consent
presentation. Configure Privacy URL, Terms URL, GDPR alert, and debug geography
on that same provider asset; no second MAX Consent Provider asset is created.

The MAX SDK settings asset is a generated mirror, not a second authoring
surface. Unity Architect repairs that mirror once after an Editor reload or
package import, when the provider/configuration asset is saved, and immediately
before build. It writes only when values differ, validates the result, and
preserves MAX ATT/localization settings. The provider Inspector reports
`Synchronized` or `Out of sync` and offers an explicit repair action. MAX
Consent Flow is disabled when Advertising consent is off or another provider
is selected, preventing duplicate consent UI in multi-provider projects while
preserving the MAX provider asset's saved values.

Only the provider selected as Primary Consent Provider gates advertising SDK
startup on consent. MAX can still initialize and serve through the centralized
Advertising consent result when AdMob or another installed provider owns the
single consent UI.

Gameplay continues to use `IAdvertisingService`. Advanced provider observers
may cast that service to `IAdvertisingProviderExtensionResolver` and request
`IMaxAdvertisingEventSource` with provider key `applovin_max`. MAX callbacks
remain separate and SDK-shaped: loaded/load failed, displayed/display failed,
hidden, clicked, revenue paid, reward received, expanded, and collapsed.

The package intentionally does not claim MAX Native support because the
official MAX Unity API does not provide the Native adapter used by the base
overlay contract.

Open `Tools > Unity Architect > Package Setup`, review the official AppLovin
scoped registry and the OpenUPM `com.google` scope. Package Setup requires at
least External Dependency Manager for Unity `1.2.182` before the validated MAX
`8.6.4`; a higher compatible installed EDM4U version satisfies the requirement.
It also installs the pinned UniTask requirement. Provider credentials, privacy
URLs, consent messages, mediated network adapters, and store-console work
remain explicit dashboard/device setup.
