namespace kinatraa.AdMob
{
    /// <summary>Ad unit ids of one platform. Leave a format empty to not use it.</summary>
    public sealed class AdMobAdUnits
    {
        public string Interstitial = string.Empty;
        public string Rewarded = string.Empty;
        public string AppOpen = string.Empty;

        /// <summary>An anchored adaptive banner ad unit.</summary>
        public string Banner = string.Empty;
    }

    /// <summary>Configuration passed to <see cref="AdMobAds.Init"/>.</summary>
    public sealed class AdMobConfig
    {
        public AdMobAdUnits Android = new AdMobAdUnits();
        public AdMobAdUnits IOS = new AdMobAdUnits();

        /// <summary>
        /// Show the app open ad when the app returns to the foreground (when one is loaded and no other ad is on
        /// screen). Default: true. Turn it off to call <see cref="AdMobAds.ShowAppOpen"/> yourself, for example from
        /// your loading screen.
        /// </summary>
        public bool ShowAppOpenOnForeground = true;

        /// <summary>
        /// Google's sample ad units, which always return test ads
        /// (https://developers.google.com/admob/unity/test-ads). Use them during development only.
        /// </summary>
        public static AdMobConfig TestAds => new AdMobConfig
        {
            Android = new AdMobAdUnits
            {
                Interstitial = "ca-app-pub-3940256099942544/1033173712",
                Rewarded = "ca-app-pub-3940256099942544/5224354917",
                AppOpen = "ca-app-pub-3940256099942544/9257395921",
                Banner = "ca-app-pub-3940256099942544/9214589741",
            },
            IOS = new AdMobAdUnits
            {
                Interstitial = "ca-app-pub-3940256099942544/4411468910",
                Rewarded = "ca-app-pub-3940256099942544/1712485313",
                AppOpen = "ca-app-pub-3940256099942544/5575463023",
                Banner = "ca-app-pub-3940256099942544/2435281174",
            },
        };

        /// <summary>The ad units of the platform being built (Android, or iOS; Android in other Editors).</summary>
        internal AdMobAdUnits Current
        {
            get
            {
#if UNITY_IOS
                return IOS ?? new AdMobAdUnits();
#else
                return Android ?? new AdMobAdUnits();
#endif
            }
        }
    }

    /// <summary>Full-screen ad formats.</summary>
    public enum AdMobFormat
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

    /// <summary>Revenue of one ad impression, from AdMob's paid event.</summary>
    public readonly struct AdRevenue
    {
        public AdRevenue(AdMobFormat format, string adUnitId, long valueMicros, string currencyCode, string precision)
        {
            Format = format;
            AdUnitId = adUnitId ?? string.Empty;
            ValueMicros = valueMicros;
            CurrencyCode = currencyCode ?? string.Empty;
            Precision = precision ?? string.Empty;
        }

        public AdMobFormat Format { get; }
        public string AdUnitId { get; }

        /// <summary>Value in micros of <see cref="CurrencyCode"/> (1 000 000 = 1 unit).</summary>
        public long ValueMicros { get; }

        /// <summary>Value in units of <see cref="CurrencyCode"/>.</summary>
        public double Value => ValueMicros / 1_000_000d;

        public string CurrencyCode { get; }

        /// <summary>AdMob's precision: Unknown, Estimated, PublisherProvided or Precise.</summary>
        public string Precision { get; }
    }
}
