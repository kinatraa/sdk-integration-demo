using UnityEngine;

namespace kinatraa.AppLovinMax
{
    /// <summary>MAX ad unit ids of one platform. Leave a format empty to not use it.</summary>
    public sealed class MaxAdUnits
    {
        public string Interstitial = string.Empty;
        public string Rewarded = string.Empty;
        public string AppOpen = string.Empty;
        public string Banner = string.Empty;
    }

    /// <summary>Configuration passed to <see cref="MaxAds.Init"/>. The SDK key is set in AppLovin &gt; Integration
    /// Manager, not here.</summary>
    public sealed class MaxConfig
    {
        public MaxAdUnits Android = new MaxAdUnits();
        public MaxAdUnits IOS = new MaxAdUnits();

        /// <summary>
        /// Show the app open ad when the app returns to the foreground (when one is loaded and no other ad is on
        /// screen). Default: true. Turn it off to call <see cref="MaxAds.ShowAppOpen"/> yourself, for example from your
        /// loading screen.
        /// </summary>
        public bool ShowAppOpenOnForeground = true;

        /// <summary>Banner background color (AppLovin asks to set one). Default: black.</summary>
        public Color BannerBackgroundColor = Color.black;

        /// <summary>The ad units of the platform being built (Android, or iOS; Android in other Editors).</summary>
        internal MaxAdUnits Current
        {
            get
            {
#if UNITY_IOS
                return IOS ?? new MaxAdUnits();
#else
                return Android ?? new MaxAdUnits();
#endif
            }
        }
    }

    /// <summary>Ad formats.</summary>
    public enum MaxFormat
    {
        Interstitial,
        Rewarded,
        AppOpen,
        Banner,
    }

    /// <summary>Where the banner is anchored.</summary>
    public enum BannerPosition
    {
        Bottom,
        Top,
    }

    /// <summary>Revenue of one ad impression, from MAX's OnAdRevenuePaidEvent.</summary>
    public readonly struct MaxAdRevenue
    {
        public MaxAdRevenue(MaxFormat format, string adUnitId, double revenue, string networkName, string precision,
            string placement)
        {
            Format = format;
            AdUnitId = adUnitId ?? string.Empty;
            Revenue = revenue;
            NetworkName = networkName ?? string.Empty;
            Precision = precision ?? string.Empty;
            Placement = placement ?? string.Empty;
        }

        public MaxFormat Format { get; }
        public string AdUnitId { get; }

        /// <summary>MAX's AdInfo.Revenue for this impression; -1 means MAX reported an error.</summary>
        public double Revenue { get; }

        /// <summary>The network that showed the ad.</summary>
        public string NetworkName { get; }

        /// <summary>MAX's precision: "exact", "publisher_defined", "estimated", "undefined" or empty.</summary>
        public string Precision { get; }

        public string Placement { get; }
    }
}
