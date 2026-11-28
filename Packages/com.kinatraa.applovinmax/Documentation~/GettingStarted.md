# Getting started

## 1. Install

1. Add this package from its git URL: `https://github.com/kinatraa/com.kinatraa.applovinmax.git#0.1.1`.
2. Import the AppLovin MAX Unity plugin (and `com.unity.ugui` if the project lacks it). The package detects it by
   itself.
3. AppLovin > Integration Manager: enter your SDK key, add your mediated networks.
4. Android with Unity 6: enable the custom main Gradle, Gradle properties and Gradle settings templates.

## 2. Initialize

```csharp
MaxAds.AdStarted += () => { Time.timeScale = 0f; AudioListener.volume = 0f; };
MaxAds.AdEnded += () => { Time.timeScale = 1f; AudioListener.volume = 1f; };
MaxAds.Init(new MaxConfig { Android = new MaxAdUnits { Interstitial = "...", Rewarded = "..." } });
```

Every format with an ad unit starts loading once MAX has initialized, and stays loaded.

## 3. Show ads

| When | Call |
|---|---|
| A natural break (level end) | `MaxAds.ShowInterstitial()` |
| The player chose a reward | `MaxAds.ShowRewarded(rewarded => ...)` |
| Show the reward button? | `MaxAds.IsRewardedReady` |
| From your loading screen | `MaxAds.ShowAppOpen()` |
| Banner | `MaxAds.ShowBanner()` / `MaxAds.HideBanner()` |

## 4. Try it

Import the **Basic Usage** sample, put your ad unit ids in `MaxExample`, add it to a GameObject and press Play. Without
the plugin, ads are simulated; with it, the plugin's Editor stand-in ads are shown.
