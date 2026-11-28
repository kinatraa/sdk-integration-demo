# What is verified and what is not

Every Google Mobile Ads call was checked against the SDK's source (v11.7.0 on GitHub) and Google's Unity guides. There
are no TODO markers in the code.

## Verified

- Edit Mode tests pass (loading, retries, expiry, show flow, app open on foreground, banner, simulation) on Unity
  6000.3.13f1 with the SDK installed (Editor, Android and iOS targets) and on 2022.3.62f2 without it.
- With the SDK installed, the define sync sets `KINATRAA_ADMOB` and the backend compiles; without it, the backend is
  left out and the package still compiles.
- An Android player (IL2CPP) builds with the Basic Usage sample and contains the Google Mobile Ads libraries, with
  Google's sample app id set; an iOS Xcode project is generated too (not compiled in Xcode: no Mac was used).

## Not verified

| Area | What is not verified | Why |
|---|---|---|
| Devices | Ads loading and showing on Android and iOS, rewards, app open on foreground, banners, paid events. | No device was used. |
| Reward timing | Whether the reward callback can arrive after `OnAdFullScreenContentClosed`. | Google does not say; the package waits 0.5 s after the close for a late reward. |
| App open after a click | Skipping the foreground event after an ad click. | This package's choice; Google's guide does not cover it. |
| Retries | The growing delay. | Google only says to limit retries; the 2 to 64 s delay follows AppLovin's documented pattern. |
| Mediation | Waiting for mediation adapters. | Loads start after `MobileAds.Initialize` completes, as Google asks for mediation; mediation itself was not tested. |
