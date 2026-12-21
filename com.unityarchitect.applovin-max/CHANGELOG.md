# Changelog

## [1.0.0-beta.7]

- **Fix (Android):** a player who left a rewarded ad for the store or the home screen and came back to it lost the
  reward, and rewarded ads did not load again until the app was reopened. The lost-close check counted the time the ad
  still covered the game; now it only ends a show after the game itself has run for 2 seconds.

## [1.0.0-beta.6]

- **Fix:** when MAX first reports an unsuccessful start (such as an offline launch) and succeeds later, ads now load
  instead of staying off until the app is reopened.

## [1.0.0-beta.5]

- **Fix:** a placement whose loads kept failing stopped loading after about a minute, until the app was reopened or
  the connection came back. After `Maximum Retry Attempts` it now keeps retrying every `Maximum Retry Delay Seconds`.

## [1.0.0-beta.4]

- Android: a full-screen ad whose close MAX never reports (the app left and reopened from its launcher icon while
  the ad showed) no longer keeps the game paused with input locked. When the app resumes and the show still waits
  for its close, the show ends 2 seconds later as if closed, a reward already earned kept, and the next ad loads.

## [1.0.0-beta.3]

- MAX consent sync reads the AdvertisingConfiguration the game's feature sets resolve to
  (`AdvertisingConfigurationInUse`), so a template's config moved into the game no longer counts as a second game
  config. Needs core 1.0.0-beta.45.

## [1.0.0-beta.2]

- The consent snapshot reports whether the player needs privacy options (GDPR), for the Settings Privacy entry.
  Needs core 1.0.0-beta.6.

## [1.0.0-beta.1]

- First bundled release: one git package instead of one registry package per module.
