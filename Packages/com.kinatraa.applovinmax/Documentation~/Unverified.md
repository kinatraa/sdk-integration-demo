# What is verified and what is not

Every MAX call was checked against the AppLovin MAX Unity plugin 8.7.0 source and AppLovin's Unity integration
guides. There are no TODO markers in the code.

## Verified

- Edit Mode tests pass (loading, retries, show flow, app open on foreground, banner, simulation) on Unity 6000.3.13f1
  with the plugin installed (Editor, Android and iOS targets) and on 2022.3.62f2 without it.
- With the plugin installed, the define sync sets `KINATRAA_APPLOVINMAX` and the backend compiles; without it, the
  backend is left out and the package still compiles.
- An Android player (IL2CPP) builds with the Basic Usage sample, and an iOS Xcode project is generated (not compiled
  in Xcode: no Mac was used). Without an SDK key, the plugin logs an error about its Quality Service during the build.

## Not verified

| Area | What is not verified | Why |
|---|---|---|
| Devices | Ads loading and showing on Android and iOS, rewards, app open on foreground, banners, revenue events. | No device, SDK key or ad units were used. |
| Reward timing | Whether `OnAdReceivedRewardEvent` can arrive after `OnAdHiddenEvent`. | AppLovin does not say; the package waits 0.5 s after the close for a late reward. |
| App open after a click | Skipping the foreground event after an ad click. | This package's choice; AppLovin's guide does not cover it. |
| Revenue | The currency and unit of `AdInfo.Revenue`. | AppLovin's Unity docs do not state them. |
| Banner | Default refresh interval and adaptive sizing on devices. | Configured by MAX and the ad unit. |
