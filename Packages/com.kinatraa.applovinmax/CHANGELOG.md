# Changelog

All notable changes to this package are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the package uses [Semantic Versioning](https://semver.org/).

## [0.1.1] - 2026-11-28

### Fixed
- The define sync no longer reorders scripting defines. With two or more of the kinatraa Firebase, AdMob and
  AppLovin MAX packages in one project, each reload requested another compilation, endlessly.

## [0.1.0] - 2026-11-28

### Added
- `MaxAds`: `Init`, `ShowInterstitial`, `ShowRewarded`, `ShowAppOpen`, `ShowBanner` / `HideBanner`, `AdStarted` /
  `AdEnded`, `RevenuePaid`, readiness and state properties.
- Automatic loading after MAX initializes: reload after each show and failed show, and after failures with AppLovin's
  growing delay (2 to 64 s).
- App open ads on return to the foreground, not over another ad and not after an ad click.
- `MaxConfig` with per-platform ad units; `MaxSimulation` for the Editor without the plugin.
- A backend assembly compiled only when the AppLovin MAX plugin is installed; an Editor script keeps the
  `KINATRAA_APPLOVINMAX` define in sync.
- Edit Mode tests and a Basic Usage sample.

[0.1.1]: https://github.com/kinatraa/com.kinatraa.applovinmax/releases/tag/0.1.1
[0.1.0]: https://github.com/kinatraa/com.kinatraa.applovinmax/releases/tag/0.1.0
