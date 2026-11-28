using UnityEngine;

namespace kinatraa.AppLovinMax.Samples
{
    /// <summary>
    /// Buttons for every ad format. Without the AppLovin MAX plugin the ads are simulated in the Editor.
    /// </summary>
    public sealed class MaxExample : MonoBehaviour
    {
        private int _coins;
        private string _status = "Initializing...";

        private void Awake()
        {
            // Mute and pause while a full-screen ad is on screen.
            MaxAds.AdStarted += OnAdStarted;
            MaxAds.AdEnded += OnAdEnded;
            MaxAds.RevenuePaid += revenue => Debug.Log($"Ad revenue: {revenue.Revenue} from {revenue.NetworkName} ({revenue.Format})");

            // Your MAX ad units (AppLovin dashboard > MAX > Ad Units). Turn on test mode for your device in the
            // dashboard to receive test ads. The SDK key is set in AppLovin > Integration Manager.
            var config = new MaxConfig
            {
                Android = new MaxAdUnits
                {
                    Interstitial = "YOUR_ANDROID_INTERSTITIAL", Rewarded = "YOUR_ANDROID_REWARDED",
                    AppOpen = "YOUR_ANDROID_APP_OPEN", Banner = "YOUR_ANDROID_BANNER",
                },
                IOS = new MaxAdUnits
                {
                    Interstitial = "YOUR_IOS_INTERSTITIAL", Rewarded = "YOUR_IOS_REWARDED",
                    AppOpen = "YOUR_IOS_APP_OPEN", Banner = "YOUR_IOS_BANNER",
                },
            };
            MaxAds.Init(config, () => _status = "MAX ready.");
        }

        private void OnDestroy()
        {
            MaxAds.AdStarted -= OnAdStarted;
            MaxAds.AdEnded -= OnAdEnded;
        }

        private static void OnAdStarted()
        {
            Time.timeScale = 0f;
            AudioListener.volume = 0f;
        }

        private static void OnAdEnded()
        {
            Time.timeScale = 1f;
            AudioListener.volume = 1f;
        }

        private void OnGUI()
        {
            GUILayout.BeginArea(new Rect(10, 10, 420, Screen.height - 20));
            GUILayout.Label(_status);
            GUILayout.Label($"SDK installed: {MaxAds.IsSdkInstalled}   Coins: {_coins}");
            GUILayout.Label($"Ready - interstitial: {MaxAds.IsInterstitialReady}, rewarded: {MaxAds.IsRewardedReady}, " +
                            $"app open: {MaxAds.IsAppOpenReady}");

            if (GUILayout.Button("Interstitial"))
            {
                MaxAds.ShowInterstitial(shown => _status = shown ? "Interstitial shown." : "No interstitial ready.");
            }

            GUI.enabled = MaxAds.IsRewardedReady;

            if (GUILayout.Button("Rewarded: +10 coins"))
            {
                MaxAds.ShowRewarded(rewarded =>
                {
                    if (rewarded)
                    {
                        _coins += 10;
                    }

                    _status = rewarded ? "Reward granted." : "No reward.";
                });
            }

            GUI.enabled = true;

            if (GUILayout.Button("App open"))
            {
                MaxAds.ShowAppOpen(shown => _status = shown ? "App open shown." : "No app open ad ready.");
            }

            if (GUILayout.Button(MaxAds.IsBannerShown ? "Hide banner" : "Show banner"))
            {
                if (MaxAds.IsBannerShown)
                {
                    MaxAds.HideBanner();
                }
                else
                {
                    MaxAds.ShowBanner(BannerPosition.Bottom);
                }
            }

            GUILayout.EndArea();
        }
    }
}
