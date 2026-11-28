# kinatraa AppLovin MAX

A small, safe API over the [AppLovin MAX Unity plugin](https://support.applovin.com/en/max/unity/overview/integration)
for **interstitial**, **rewarded**, **app open** and **banner** ads.

- Ads are loaded after MAX initializes and kept loaded: reloaded after each show and failed show, and after a failed
  load with AppLovin's recommended growing delay (2 s, 4 s, ... 64 s). MAX replaces expired ads itself.
- One full-screen ad at a time. `AdStarted` / `AdEnded` bracket it: mute and pause the game there.
- Every callback runs once; a rewarded ad reports `true` only when MAX reported the reward.
- MAX is asked to raise every event on the Unity main thread.
- App open ads are shown when the app returns to the foreground (optional), never over another ad and not when the
  player returns from clicking an ad.
- `RevenuePaid` for every impression (MAX's `OnAdRevenuePaidEvent`).
- Works only when the official plugin is installed. **No AppLovin files are bundled.** Without it, ads are simulated
  in the Editor and never shown in builds, so the game code never needs `#if`.

Package: `com.kinatraa.applovinmax`. Namespace: `kinatraa.AppLovinMax`. Unity 2022.3 or newer.

## Requirements and tested versions

| | Version |
|---|---|
| Unity | 2022.3 or newer. Tested on 6000.3.13f1 and 2022.3.62f2. |
| AppLovin MAX Unity plugin | 8.7.0 (Android SDK 13.7.0, iOS SDK 13.7.0), `.unitypackage`. Needs `com.unity.ugui`. |

## Install

1. This package: Package Manager > **+** > *Add package from git URL*:

   ```
   https://github.com/kinatraa/com.kinatraa.applovinmax.git#0.1.1
   ```

2. The AppLovin MAX Unity plugin, as AppLovin describes (`.unitypackage` from its GitHub releases, or its UPM
   registry). The package detects it by itself (its `MaxSdk.Scripts` assembly) and keeps the `KINATRAA_APPLOVINMAX`
   define in sync. The plugin needs uGUI (`com.unity.ugui`).
3. **AppLovin > Integration Manager**: enter your SDK key and add the mediated networks you use.
4. **Android with Unity 6**: enable the custom main Gradle, Gradle properties and Gradle settings templates (Player
   Settings > Android > Publishing Settings), so EDM4U adds the Android libraries to `mainTemplate.gradle`.

The MAX plugin brings its own copy of EDM4U in `Assets/ExternalDependencyManager`. Don't also install EDM4U as a
package (Firebase's tarballs, for example, depend on one): keep a single copy.

## Quick start

```csharp
using kinatraa.AppLovinMax;
using UnityEngine;

public sealed class Ads : MonoBehaviour
{
    private void Awake()
    {
        MaxAds.AdStarted += () => { Time.timeScale = 0f; AudioListener.volume = 0f; };
        MaxAds.AdEnded += () => { Time.timeScale = 1f; AudioListener.volume = 1f; };

        MaxAds.Init(new MaxConfig
        {
            Android = new MaxAdUnits { Interstitial = "abc123", Rewarded = "def456", AppOpen = "ghi789", Banner = "jkl012" },
            IOS = new MaxAdUnits { /* ... */ },
        });
    }

    public void OnLevelEnd() => MaxAds.ShowInterstitial();

    public void OnReviveClicked() => MaxAds.ShowRewarded(rewarded => { if (rewarded) { /* revive */ } });

    private void Start() => MaxAds.ShowBanner(BannerPosition.Bottom);
}
```

Enable test mode for your device in the AppLovin dashboard to receive test ads.

## API

All members are static on `MaxAds`. Main thread only.

| Member | Notes |
|---|---|
| `Init(MaxConfig config, Action onReady = null)` | `MaxSdk.InitializeSdk` (which runs AppLovin's consent flow when enabled), then loads every format with an ad unit for the current platform. |
| `ShowInterstitial(Action<bool> onComplete = null)` | `true` when an ad was shown and closed, `false` at once when none is ready. |
| `ShowRewarded(Action<bool> onComplete)` | `true` only when the reward was received. Show the button only while `IsRewardedReady`. |
| `ShowAppOpen(Action<bool> onComplete = null)` | For example from your loading screen. |
| `ShowBanner(BannerPosition position = Bottom)` / `HideBanner()` | Created once, then shown and hidden; MAX refreshes it. Adaptive by default (MAX). |
| `AdStarted` / `AdEnded` | Mute and pause / unmute and resume. `AdEnded` only follows an `AdStarted`. |
| `RevenuePaid` (`MaxAdRevenue`) | Format, ad unit, `Revenue` (MAX's value; -1 on error), network, precision, placement. |
| `IsInterstitialReady`, `IsRewardedReady`, `IsAppOpenReady`, `IsBannerShown`, `IsShowingAd`, `IsInitialized`, `IsSdkInstalled` | State. |

`MaxConfig`: `Android` / `IOS` ad units (leave a format empty to not use it), `ShowAppOpenOnForeground` (default
`true`), `BannerBackgroundColor` (default black; AppLovin asks to set one).

`MaxSimulation` (without the plugin): `SimulateAds` (Editor only by default), `SimulatedAdSeconds`,
`SimulateRewardGranted`, `SimulateNoFill`.

### App open ads

With `ShowAppOpenOnForeground`, the loaded app open ad is shown when the app returns to the foreground (MAX's
`OnApplicationStateChangedEvent`), unless another ad is on screen or the player is coming back from clicking an ad
(this skip is this package's choice). AppLovin recommends a splash or loading screen before a cold-start app open ad
and waiting until new players used the app a few times: set `ShowAppOpenOnForeground = false` and call `ShowAppOpen`
yourself for that.

## Not included

MRECs, native ads, placements and custom data, segment targeting, the consent flow settings (configured in the
Integration Manager). The plugin can be used directly for them next to this package.

## Tests

Add the package to `testables` in `Packages/manifest.json`:

```json
"testables": [ "com.kinatraa.applovinmax" ]
```

Edit Mode tests cover loading, retries, the show flow, app open on foreground and the banner through a fake backend,
plus the Editor simulation.

## What is not verified

See [Documentation~/Unverified.md](Documentation~/Unverified.md): no ad was shown on a device.

## License

[MIT](LICENSE). The AppLovin MAX plugin keeps its own license.
