# Basic Usage sample

`MaxExample`: IMGUI buttons for every ad format.

| Button / moment | Shows |
|---|---|
| Awake | `MaxAds.Init`, `AdStarted` / `AdEnded` pausing and muting the game, `RevenuePaid` logged |
| Interstitial | `MaxAds.ShowInterstitial` |
| Rewarded: +10 coins | `MaxAds.ShowRewarded`, enabled only while `IsRewardedReady` |
| App open | `MaxAds.ShowAppOpen` (it is also shown when the app returns to the foreground) |
| Show / Hide banner | `MaxAds.ShowBanner` / `HideBanner` |

## Run it

Add `MaxExample` to an empty GameObject and press Play. Without the AppLovin MAX plugin, ads are simulated in the
Editor. With it, the plugin shows its Editor stand-in ads.

On a device, put your MAX ad unit ids in the script, your SDK key in AppLovin > Integration Manager, and enable test
mode for your device in the AppLovin dashboard to receive test ads.
