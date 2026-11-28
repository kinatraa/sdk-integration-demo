using UnityEngine;

namespace kinatraa.AdMob.Samples
{
    /// <summary>
    /// Buttons for every ad format, on Google's test ad units. Without the Google Mobile Ads SDK the ads are simulated
    /// in the Editor.
    /// </summary>
    public sealed class AdMobExample : MonoBehaviour
    {
        private int _coins;
        private string _status = "Initializing...";

        private void Awake()
        {
            // Mute and pause while a full-screen ad is on screen.
            AdMobAds.AdStarted += OnAdStarted;
            AdMobAds.AdEnded += OnAdEnded;
            AdMobAds.RevenuePaid += revenue => Debug.Log($"Ad revenue: {revenue.Value} {revenue.CurrencyCode} ({revenue.Format})");

            // Replace with your own ad units (AdMob console > Apps > Ad units) before publishing.
            AdMobAds.Init(AdMobConfig.TestAds, () => _status = "AdMob ready.");
        }

        private void OnDestroy()
        {
            AdMobAds.AdStarted -= OnAdStarted;
            AdMobAds.AdEnded -= OnAdEnded;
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
            GUILayout.Label($"SDK installed: {AdMobAds.IsSdkInstalled}   Coins: {_coins}");
            GUILayout.Label($"Ready - interstitial: {AdMobAds.IsInterstitialReady}, rewarded: {AdMobAds.IsRewardedReady}, " +
                            $"app open: {AdMobAds.IsAppOpenReady}");

            if (GUILayout.Button("Interstitial"))
            {
                AdMobAds.ShowInterstitial(shown => _status = shown ? "Interstitial shown." : "No interstitial ready.");
            }

            GUI.enabled = AdMobAds.IsRewardedReady;

            if (GUILayout.Button("Rewarded: +10 coins"))
            {
                AdMobAds.ShowRewarded(rewarded =>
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
                AdMobAds.ShowAppOpen(shown => _status = shown ? "App open shown." : "No app open ad ready.");
            }

            if (GUILayout.Button(AdMobAds.IsBannerShown ? "Hide banner" : "Show banner"))
            {
                if (AdMobAds.IsBannerShown)
                {
                    AdMobAds.HideBanner();
                }
                else
                {
                    AdMobAds.ShowBanner(BannerPosition.Bottom);
                }
            }

            GUILayout.EndArea();
        }
    }
}
