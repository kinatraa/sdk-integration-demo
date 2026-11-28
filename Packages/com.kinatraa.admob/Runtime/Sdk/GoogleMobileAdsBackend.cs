using System;
using GoogleMobileAds.Api;
using GoogleMobileAds.Common;
using UnityEngine;
using UnityEngine.Scripting;

// Nothing references this assembly, so without this the managed code stripper removes it and no ad ever loads.
[assembly: AlwaysLinkAssembly]

namespace kinatraa.AdMob.Sdk
{
    /// <summary>
    /// Google Mobile Ads Unity SDK, following Google's Unity guides: Initialize once, Load per format, Show after
    /// CanShowAd, Destroy before dropping an ad, anchored adaptive banners, AppStateEventNotifier for app open ads.
    /// The SDK raises its events on a background thread; every callback is moved to the main thread with
    /// MobileAdsEventExecutor.ExecuteInUpdate, as Google recommends.
    /// </summary>
    internal sealed class GoogleMobileAdsBackend : IAdMobBackend
    {
        private InterstitialAd _interstitial;
        private RewardedAd _rewarded;
        private AppOpenAd _appOpen;
        private BannerView _banner;
        private string _bannerUnit;
        private BannerPosition _bannerPosition;
        private bool _subscribedToAppState;

        [Preserve]
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void Register() => AdMobAds.RegisterBackend(new GoogleMobileAdsBackend());

        public bool CanLoad => true;

        public event Action<bool> AppStateChanged;

        public event Action<AdRevenue> Paid;

        public void Initialize(Action onDone)
        {
            if (!_subscribedToAppState)
            {
                _subscribedToAppState = true;
                AppStateEventNotifier.AppStateChanged += state =>
                    Main(() => AppStateChanged?.Invoke(state == AppState.Foreground));
            }

            MobileAds.Initialize(_ => Main(onDone));
        }

        public void Load(AdMobFormat format, string adUnitId, Action<bool, string> onLoaded)
        {
            Destroy(format);
            var request = new AdRequest();

            switch (format)
            {
                case AdMobFormat.Interstitial:
                    InterstitialAd.Load(adUnitId, request, (ad, error) => Main(() =>
                    {
                        _interstitial = ad;
                        Watch(ad, format, adUnitId);
                        onLoaded(ad != null && error == null, error?.GetMessage());
                    }));
                    break;
                case AdMobFormat.Rewarded:
                    RewardedAd.Load(adUnitId, request, (ad, error) => Main(() =>
                    {
                        _rewarded = ad;
                        Watch(ad, format, adUnitId);
                        onLoaded(ad != null && error == null, error?.GetMessage());
                    }));
                    break;
                case AdMobFormat.AppOpen:
                    AppOpenAd.Load(adUnitId, request, (ad, error) => Main(() =>
                    {
                        _appOpen = ad;
                        Watch(ad, format, adUnitId);
                        onLoaded(ad != null && error == null, error?.GetMessage());
                    }));
                    break;
                default:
                    onLoaded(false, "not a full-screen format");
                    break;
            }
        }

        public bool CanShow(AdMobFormat format)
        {
            switch (format)
            {
                case AdMobFormat.Interstitial:
                    return _interstitial != null && _interstitial.CanShowAd();
                case AdMobFormat.Rewarded:
                    return _rewarded != null && _rewarded.CanShowAd();
                case AdMobFormat.AppOpen:
                    return _appOpen != null && _appOpen.CanShowAd();
                default:
                    return false;
            }
        }

        public void Show(AdMobFormat format, AdEvents events)
        {
            switch (format)
            {
                case AdMobFormat.Interstitial:
                    Bind(_interstitial, events);
                    _interstitial.Show();
                    break;
                case AdMobFormat.Rewarded:
                    Bind(_rewarded, events);
                    _rewarded.Show(_ => Main(() => events.Rewarded()));
                    break;
                case AdMobFormat.AppOpen:
                    Bind(_appOpen, events);
                    _appOpen.Show();
                    break;
            }
        }

        public void Destroy(AdMobFormat format)
        {
            switch (format)
            {
                case AdMobFormat.Interstitial:
                    _interstitial?.Destroy();
                    _interstitial = null;
                    break;
                case AdMobFormat.Rewarded:
                    _rewarded?.Destroy();
                    _rewarded = null;
                    break;
                case AdMobFormat.AppOpen:
                    _appOpen?.Destroy();
                    _appOpen = null;
                    break;
            }
        }

        public void ShowBanner(string adUnitId, BannerPosition position, Action<bool, string> onLoaded)
        {
            // Google: refresh a banner that failed instead of destroying and recreating it.
            if (_banner == null || _bannerUnit != adUnitId)
            {
                _banner?.Destroy();
                int width = MobileAds.Utils.GetDeviceSafeWidth();
                AdSize size = AdSize.GetCurrentOrientationAnchoredAdaptiveBannerAdSizeWithWidth(width);
                _banner = new BannerView(adUnitId, size, ToAdPosition(position));
                _bannerUnit = adUnitId;
                _bannerPosition = position;
                _banner.OnAdPaid += value => Main(() => Paid?.Invoke(Revenue(AdMobFormat.Banner, adUnitId, value)));
            }
            else if (_bannerPosition != position)
            {
                _banner.SetPosition(ToAdPosition(position));
                _bannerPosition = position;
            }

            BannerView banner = _banner;
            Action loaded = null;
            Action<LoadAdError> failed = null;
            loaded = () => Main(() =>
            {
                banner.OnBannerAdLoaded -= loaded;
                banner.OnBannerAdLoadFailed -= failed;
                onLoaded(true, null);
            });
            failed = error => Main(() =>
            {
                banner.OnBannerAdLoaded -= loaded;
                banner.OnBannerAdLoadFailed -= failed;
                onLoaded(false, error?.GetMessage());
            });
            banner.OnBannerAdLoaded += loaded;
            banner.OnBannerAdLoadFailed += failed;
            banner.Show();
            banner.LoadAd(new AdRequest());
        }

        public void HideBanner() => _banner?.Hide();

        private void Watch(InterstitialAd ad, AdMobFormat format, string unit)
        {
            if (ad != null)
            {
                ad.OnAdPaid += value => Main(() => Paid?.Invoke(Revenue(format, unit, value)));
            }
        }

        private void Watch(RewardedAd ad, AdMobFormat format, string unit)
        {
            if (ad != null)
            {
                ad.OnAdPaid += value => Main(() => Paid?.Invoke(Revenue(format, unit, value)));
            }
        }

        private void Watch(AppOpenAd ad, AdMobFormat format, string unit)
        {
            if (ad != null)
            {
                ad.OnAdPaid += value => Main(() => Paid?.Invoke(Revenue(format, unit, value)));
            }
        }

        private static void Bind(InterstitialAd ad, AdEvents events)
        {
            ad.OnAdFullScreenContentOpened += () => Main(events.Opened);
            ad.OnAdFullScreenContentClosed += () => Main(events.Closed);
            ad.OnAdFullScreenContentFailed += error => Main(() => events.Failed(error?.GetMessage()));
            ad.OnAdClicked += () => Main(events.Clicked);
        }

        private static void Bind(RewardedAd ad, AdEvents events)
        {
            ad.OnAdFullScreenContentOpened += () => Main(events.Opened);
            ad.OnAdFullScreenContentClosed += () => Main(events.Closed);
            ad.OnAdFullScreenContentFailed += error => Main(() => events.Failed(error?.GetMessage()));
            ad.OnAdClicked += () => Main(events.Clicked);
        }

        private static void Bind(AppOpenAd ad, AdEvents events)
        {
            ad.OnAdFullScreenContentOpened += () => Main(events.Opened);
            ad.OnAdFullScreenContentClosed += () => Main(events.Closed);
            ad.OnAdFullScreenContentFailed += error => Main(() => events.Failed(error?.GetMessage()));
            ad.OnAdClicked += () => Main(events.Clicked);
        }

        private static AdRevenue Revenue(AdMobFormat format, string unit, AdValue value) =>
            new AdRevenue(format, unit, value?.Value ?? 0, value?.CurrencyCode, value?.Precision.ToString());

        private static AdPosition ToAdPosition(BannerPosition position) =>
            position == BannerPosition.Top ? AdPosition.Top : AdPosition.Bottom;

        private static void Main(Action action)
        {
            if (action != null)
            {
                // MobileAdsEventExecutor skips queued delegates whose Target is null, which is the case for static
                // methods (AdMobAds' own handlers). Wrapping gives every queued delegate a target.
                MobileAdsEventExecutor.ExecuteInUpdate(() => action());
            }
        }
    }
}
