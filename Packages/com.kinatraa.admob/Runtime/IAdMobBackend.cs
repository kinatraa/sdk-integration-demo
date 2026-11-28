using System;

namespace kinatraa.AdMob
{
    /// <summary>
    /// The ads SDK behind <see cref="AdMobAds"/>: Google Mobile Ads when installed, otherwise the simulation. Every
    /// callback must arrive on the main thread. The facade owns retries, expiry and "one ad at a time".
    /// </summary>
    internal interface IAdMobBackend
    {
        /// <summary>False for the simulation in player builds: loading never succeeds, so nothing is retried.</summary>
        bool CanLoad { get; }

        void Initialize(Action onDone);

        /// <summary>Loads one ad of a full-screen format, replacing (and destroying) any loaded one.</summary>
        void Load(AdMobFormat format, string adUnitId, Action<bool, string> onLoaded);

        /// <summary>True when the loaded ad of <paramref name="format"/> can be shown now.</summary>
        bool CanShow(AdMobFormat format);

        /// <summary>Shows the loaded ad. <see cref="AdEvents"/> receives what happens.</summary>
        void Show(AdMobFormat format, AdEvents events);

        void Destroy(AdMobFormat format);

        /// <summary>Creates (or moves) the banner and loads it.</summary>
        void ShowBanner(string adUnitId, BannerPosition position, Action<bool, string> onLoaded);

        void HideBanner();

        /// <summary>Raised with true when the app returns to the foreground, false when it leaves it.</summary>
        event Action<bool> AppStateChanged;

        event Action<AdRevenue> Paid;
    }

    /// <summary>What happens to an ad being shown.</summary>
    internal sealed class AdEvents
    {
        public Action Opened;
        public Action Closed;
        public Action<string> Failed;
        public Action Rewarded;
        public Action Clicked;
    }
}
