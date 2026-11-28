# kinatraa AdMob

A small, safe API over the [Google Mobile Ads Unity SDK](https://developers.google.com/admob/unity/quick-start) for
**interstitial**, **rewarded**, **app open** and **anchored adaptive banner** ads.

- Ads are loaded ahead and kept loaded: reloaded after each show, after expiry (one hour for interstitial and rewarded,
  four hours for app open, as Google documents) and after a failed load with a growing delay (2 s, 4 s, ... 64 s).
- One full-screen ad at a time. `AdStarted` / `AdEnded` bracket it: mute and pause the game there.
- Every callback runs once; a rewarded ad reports `true` only when the player earned the reward.
- SDK events arrive on a background thread; they are moved to the main thread with `MobileAdsEventExecutor`, as
  Google recommends.
- App open ads are shown when the app returns to the foreground (optional), never over another ad and not when the
  player returns from clicking an ad.
- `RevenuePaid` for every impression (AdMob's paid event).
- Works only when the official SDK is installed. **No Google files are bundled.** Without it, ads are simulated in the
  Editor and never shown in builds, so the game code never needs `#if`.

Package: `com.kinatraa.admob`. Namespace: `kinatraa.AdMob`. Unity 2022.3 or newer.

## Requirements and tested versions

| | Version |
|---|---|
| Unity | 2022.3 or newer. Tested on 6000.3.13f1 and 2022.3.62f2. |
| Google Mobile Ads Unity SDK | 11.7.0 (`com.google.ads.mobile`). Needs `com.unity.ugui` for its Editor placeholder ads. |

## Install

1. This package: Package Manager > **+** > *Add package from git URL*:

   ```
   https://github.com/kinatraa/com.kinatraa.admob.git#0.1.2
   ```

2. The Google Mobile Ads Unity SDK, as Google describes (`.unitypackage`, OpenUPM, or the
   `com.google.ads.mobile-<version>.tgz` from its GitHub releases). The package detects it by itself (`GoogleMobileAds.dll`)
   and keeps the `KINATRAA_ADMOB` define in sync.
3. **Assets > Google Mobile Ads > Settings**: enter your Android and iOS AdMob app ids. The SDK fails Android builds
   without one ("Android Google Mobile Ads app ID is empty"). Google's sample app ids for testing are
   `ca-app-pub-3940256099942544~3347511713` (Android) and `ca-app-pub-3940256099942544~1458002511` (iOS), from its
   HelloWorld sample.
4. **Android with Unity 6**: enable the custom main Gradle, Gradle properties and Gradle settings templates (Player
   Settings > Android > Publishing Settings), so EDM4U adds the Android libraries to `mainTemplate.gradle`.

## Quick start

```csharp
using kinatraa.AdMob;
using UnityEngine;

public sealed class Ads : MonoBehaviour
{
    private void Awake()
    {
        AdMobAds.AdStarted += () => { Time.timeScale = 0f; AudioListener.volume = 0f; };
        AdMobAds.AdEnded += () => { Time.timeScale = 1f; AudioListener.volume = 1f; };

        AdMobAds.Init(new AdMobConfig
        {
            Android = new AdMobAdUnits { Interstitial = "ca-app-pub-xxx/111", Rewarded = "ca-app-pub-xxx/222",
                                         AppOpen = "ca-app-pub-xxx/333", Banner = "ca-app-pub-xxx/444" },
            IOS = new AdMobAdUnits { /* ... */ },
        });
        // During development: AdMobAds.Init(AdMobConfig.TestAds);
    }

    public void OnLevelEnd() => AdMobAds.ShowInterstitial();

    public void OnReviveClicked() => AdMobAds.ShowRewarded(rewarded => { if (rewarded) { /* revive */ } });

    private void Start() => AdMobAds.ShowBanner(BannerPosition.Bottom);
}
```

## API

All members are static on `AdMobAds`. Main thread only.

| Member | Notes |
|---|---|
| `Init(AdMobConfig config, Action onReady = null)` | `MobileAds.Initialize`, then loads every format with an ad unit for the current platform. |
| `ShowInterstitial(Action<bool> onComplete = null)` | `true` when an ad was shown and closed, `false` at once when none is ready. |
| `ShowRewarded(Action<bool> onComplete)` | `true` only when the reward was earned. Show the button only while `IsRewardedReady`. |
| `ShowAppOpen(Action<bool> onComplete = null)` | For example from your loading screen. |
| `ShowBanner(BannerPosition position = Bottom)` / `HideBanner()` | Anchored adaptive banner, full safe-area width. |
| `AdStarted` / `AdEnded` | Mute and pause / unmute and resume. `AdEnded` only follows an `AdStarted`. |
| `RevenuePaid` (`AdRevenue`) | Format, ad unit, value in micros and in units, currency, precision. |
| `IsInterstitialReady`, `IsRewardedReady`, `IsAppOpenReady`, `IsBannerShown`, `IsShowingAd`, `IsInitialized`, `IsSdkInstalled` | State. |

`AdMobConfig`: `Android` / `IOS` ad units (leave a format empty to not use it), `ShowAppOpenOnForeground` (default
`true`), and `AdMobConfig.TestAds`, Google's always-test ad units.

`AdMobSimulation` (without the SDK): `SimulateAds` (Editor only by default), `SimulatedAdSeconds`,
`SimulateRewardGranted`, `SimulateNoFill`.

### App open ads

With `ShowAppOpenOnForeground`, the loaded app open ad is shown when the app returns to the foreground
(`AppStateEventNotifier`), unless another ad is on screen or the player is coming back from clicking an ad (this skip
is this package's choice). Google recommends showing app open ads on cold starts only from a loading screen, and only
after players used the app a few times: set `ShowAppOpenOnForeground = false` and call `ShowAppOpen` yourself for that.

## Not included

Consent (Google UMP), native, rewarded interstitial and collapsible banner ads, mediation setup. The SDK can be used
directly for them next to this package.

## Tests

Add the package to `testables` in `Packages/manifest.json`:

```json
"testables": [ "com.kinatraa.admob" ]
```

Edit Mode tests cover loading, retries, expiry, the show flow, app open on foreground and the banner through a fake
backend, plus the Editor simulation.

## What is not verified

See [Documentation~/Unverified.md](Documentation~/Unverified.md): no ad was shown on a device.

## License

[MIT](LICENSE). The Google Mobile Ads SDK keeps its own license.
