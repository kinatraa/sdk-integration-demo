# Getting started

## 1. Install

1. Add this package from its git URL: `https://github.com/kinatraa/com.kinatraa.admob.git#0.1.2`.
2. Install the Google Mobile Ads Unity SDK. The package detects it by itself.
3. Assets > Google Mobile Ads > Settings: enter your AdMob app ids.
4. Android with Unity 6: enable the custom main Gradle, Gradle properties and Gradle settings templates.

## 2. Initialize

```csharp
AdMobAds.AdStarted += () => { Time.timeScale = 0f; AudioListener.volume = 0f; };
AdMobAds.AdEnded += () => { Time.timeScale = 1f; AudioListener.volume = 1f; };
AdMobAds.Init(AdMobConfig.TestAds);   // your own AdMobConfig before publishing
```

Every format with an ad unit starts loading and stays loaded.

## 3. Show ads

| When | Call |
|---|---|
| A natural break (level end) | `AdMobAds.ShowInterstitial()` |
| The player chose a reward | `AdMobAds.ShowRewarded(rewarded => ...)` |
| Show the reward button? | `AdMobAds.IsRewardedReady` |
| From your loading screen | `AdMobAds.ShowAppOpen()` |
| Banner | `AdMobAds.ShowBanner()` / `AdMobAds.HideBanner()` |

## 4. Try it

Import the **Basic Usage** sample, add `AdMobExample` to a GameObject and press Play. Without the SDK, ads are
simulated; with it, the SDK's Editor placeholder ads are shown.
