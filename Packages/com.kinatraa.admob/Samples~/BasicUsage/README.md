# Basic Usage sample

`AdMobExample`: IMGUI buttons for every ad format, on Google's test ad units (`AdMobConfig.TestAds`).

| Button / moment | Shows |
|---|---|
| Awake | `AdMobAds.Init`, `AdStarted` / `AdEnded` pausing and muting the game, `RevenuePaid` logged |
| Interstitial | `AdMobAds.ShowInterstitial` |
| Rewarded: +10 coins | `AdMobAds.ShowRewarded`, enabled only while `IsRewardedReady` |
| App open | `AdMobAds.ShowAppOpen` (it is also shown when the app returns to the foreground) |
| Show / Hide banner | `AdMobAds.ShowBanner` / `HideBanner` (anchored adaptive) |

## Run it

Add `AdMobExample` to an empty GameObject and press Play. Without the Google Mobile Ads SDK, ads are simulated in the
Editor. With it, the SDK shows its Editor placeholder ads.

On a device, set your AdMob app ids in Assets > Google Mobile Ads > Settings. Google's test ad units always serve test
ads; replace them with your own before publishing.
