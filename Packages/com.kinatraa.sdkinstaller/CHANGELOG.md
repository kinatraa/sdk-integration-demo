# Changelog

All notable changes to this package are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the package uses [Semantic Versioning](https://semver.org/).

## [0.1.2] - 2026-11-28

### Fixed
- Install / Repair asks before installing SDKs while a kinatraa Firebase, AdMob or AppLovin MAX package older than
  0.1.1 is installed next to another one: the new SDKs would start an endless recompilation. Batch mode logs a warning.
- `google-services-desktop.json`, which Firebase writes to StreamingAssets, is no longer reported as a misnamed config
  file.

## [0.1.1] - 2026-11-28

### Added
- An Outdated row for each kinatraa Firebase, AdMob or AppLovin MAX package older than 0.1.1 when two or more of them
  are installed: their 0.1.0 define syncs made the project recompile on every reload.

## [0.1.0] - 2026-11-28

### Added
- SDK Installer window (Tools > kinatraa > SDK Installer): the kinatraa packages in the project, their SDKs and
  configuration, Install / Repair and Fix actions. It opens once per session when an SDK is missing.
- Install / Repair for Firebase 14.2.0 (Analytics, Crashlytics, Remote Config), Unity IAP 5.6.0 (5.5.0 on Unity 2022.3),
  Google Mobile Ads 11.7.0, AppLovin MAX 8.7.0, EDM4U 1.2.190 and uGUI, from their official sources, in one manifest
  write. Compatible versions are reused and repeated runs change nothing.
- Checksums for the downloaded Firebase tarballs; a manifest backup before every write.
- One EDM4U: a copy under Assets is reported, and moved to the trash only after you confirm.
- Configuration checks: Firebase config files, Android Gradle templates, Android minimum API level, AdMob app IDs,
  AppLovin SDK key.
- Command-line install and check, and Edit Mode tests.

[0.1.2]: https://github.com/kinatraa/com.kinatraa.sdkinstaller/releases/tag/0.1.2
[0.1.1]: https://github.com/kinatraa/com.kinatraa.sdkinstaller/releases/tag/0.1.1
[0.1.0]: https://github.com/kinatraa/com.kinatraa.sdkinstaller/releases/tag/0.1.0
