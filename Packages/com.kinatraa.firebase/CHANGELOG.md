# Changelog

All notable changes to this package are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the package uses [Semantic Versioning](https://semver.org/).

## [0.1.1] - 2026-11-28

### Fixed
- The define sync no longer reorders scripting defines. With two or more of the kinatraa Firebase, AdMob and
  AppLovin MAX packages in one project, each reload requested another compilation, endlessly.

## [0.1.0] - 2026-11-28

### Added
- `FirebaseServices.Init`: Firebase's dependency check and default app, with calls made before it queued.
- `Analytics`: `LogEvent` (value conversion, naming rule warnings), `SetUserProperty`, `SetUserId`,
  `SetCollectionEnabled`.
- `Crashlytics`: `Log`, `SetCustomKey`, `SetUserId`, `RecordException`, `SetCollectionEnabled`,
  `ReportUncaughtExceptionsAsFatal`.
- `RemoteConfig`: defaults, `Fetch` with `MinimumFetchInterval`, typed getters with fallbacks, real-time updates.
- One backend assembly per Firebase product, compiled only when its SDK is installed; an Editor script keeps the
  matching scripting defines in sync (tarball and .unitypackage installs).
- Edit Mode tests and a Basic Usage sample.

[0.1.1]: https://github.com/kinatraa/com.kinatraa.firebase/releases/tag/0.1.1
[0.1.0]: https://github.com/kinatraa/com.kinatraa.firebase/releases/tag/0.1.0
