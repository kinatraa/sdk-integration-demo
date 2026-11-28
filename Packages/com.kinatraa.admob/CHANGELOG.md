# Changelog

All notable changes to this package are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the package uses [Semantic Versioning](https://semver.org/).

## [0.1.2] - 2026-11-28

### Fixed
- With the Google Mobile Ads SDK installed, `AdMobAds.Init` never completed and some ad callbacks were dropped.
  Google's `MobileAdsEventExecutor` skips queued delegates without a target, such as static methods; every callback
  is now wrapped before it is queued.

## [0.1.1] - 2026-11-28

### Fixed
- The define sync no longer reorders scripting defines. With two or more of the kinatraa Firebase, AdMob and
  AppLovin MAX packages in one project, each reload requested another compilation, endlessly.

## [0.1.0] - 2026-11-28

### Added
- `AdMobAds`: `Init`, `ShowInterstitial`, `ShowRewarded`, `ShowAppOpen`, `ShowBanner` / `HideBanner` (anchored
  adaptive), `AdStarted` / `AdEnded`, `RevenuePaid`, readiness and state properties.
- Automatic loading: reload after each show, after expiry and after failures with a growing delay (2 to 64 s).
- App open ads on return to the foreground, not over another ad and not after an ad click.
- `AdMobConfig` with per-platform ad units and Google's test ad units; `AdMobSimulation` for the Editor without the SDK.
- A backend assembly compiled only when the Google Mobile Ads SDK is installed; an Editor script keeps the
  `KINATRAA_ADMOB` define in sync.
- Edit Mode tests and a Basic Usage sample.

[0.1.2]: https://github.com/kinatraa/com.kinatraa.admob/releases/tag/0.1.2
[0.1.1]: https://github.com/kinatraa/com.kinatraa.admob/releases/tag/0.1.1
[0.1.0]: https://github.com/kinatraa/com.kinatraa.admob/releases/tag/0.1.0
