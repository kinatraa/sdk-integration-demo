using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Scripting;

// Nothing references this assembly, so without this the managed code stripper removes it and no ad ever loads.
[assembly: AlwaysLinkAssembly]

namespace kinatraa.AppLovinMax.Sdk
{
    /// <summary>
    /// AppLovin MAX Unity plugin, following AppLovin's Unity integration guide: subscribe to the callbacks, then
    /// MaxSdk.InitializeSdk (SDK key from the Integration Manager), load after OnSdkInitializedEvent, reload after
    /// OnAdHidden and OnAdDisplayFailed, banners created with an AdViewConfiguration. Events are raised on the Unity main
    /// thread (MaxSdkBase.InvokeEventsOnUnityMainThread).
    /// </summary>
    internal sealed class MaxSdkBackend : IMaxBackend
    {
        private readonly Dictionary<MaxFormat, string> _units = new Dictionary<MaxFormat, string>();
        private readonly Dictionary<MaxFormat, Action<bool, string>> _loads = new Dictionary<MaxFormat, Action<bool, string>>();
        private readonly Dictionary<MaxFormat, AdEvents> _shows = new Dictionary<MaxFormat, AdEvents>();
        private Action<bool, string> _bannerLoad;
        private string _bannerUnit;
        private BannerPosition _bannerPosition;
        private bool _bannerLoaded;
        private bool _subscribed;

        [Preserve]
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void Register() => MaxAds.RegisterBackend(new MaxSdkBackend());

        public bool CanLoad => true;

        public event Action<bool> AppStateChanged;

        public event Action<MaxAdRevenue> Paid;

        public void Initialize(Action onDone)
        {
            MaxSdkBase.InvokeEventsOnUnityMainThread = true;
            Subscribe();

            if (MaxSdk.IsInitialized())
            {
                onDone();
                return;
            }

            Action<MaxSdkBase.SdkConfiguration> initialized = null;
            initialized = _ =>
            {
                MaxSdkCallbacks.OnSdkInitializedEvent -= initialized;
                onDone();
            };
            MaxSdkCallbacks.OnSdkInitializedEvent += initialized;
            MaxSdk.InitializeSdk();
        }

        public void Load(MaxFormat format, string adUnitId, Action<bool, string> onLoaded)
        {
            _units[format] = adUnitId;
            _loads[format] = onLoaded;

            switch (format)
            {
                case MaxFormat.Interstitial:
                    MaxSdk.LoadInterstitial(adUnitId);
                    break;
                case MaxFormat.Rewarded:
                    MaxSdk.LoadRewardedAd(adUnitId);
                    break;
                case MaxFormat.AppOpen:
                    MaxSdk.LoadAppOpenAd(adUnitId);
                    break;
                default:
                    _loads.Remove(format);
                    onLoaded(false, "not a full-screen format");
                    break;
            }
        }

        public bool CanShow(MaxFormat format)
        {
            if (!_units.TryGetValue(format, out string unit))
            {
                return false;
            }

            switch (format)
            {
                case MaxFormat.Interstitial:
                    return MaxSdk.IsInterstitialReady(unit);
                case MaxFormat.Rewarded:
                    return MaxSdk.IsRewardedAdReady(unit);
                case MaxFormat.AppOpen:
                    return MaxSdk.IsAppOpenAdReady(unit);
                default:
                    return false;
            }
        }

        public void Show(MaxFormat format, AdEvents events)
        {
            string unit = _units[format];
            _shows[format] = events;

            switch (format)
            {
                case MaxFormat.Interstitial:
                    MaxSdk.ShowInterstitial(unit);
                    break;
                case MaxFormat.Rewarded:
                    MaxSdk.ShowRewardedAd(unit);
                    break;
                case MaxFormat.AppOpen:
                    MaxSdk.ShowAppOpenAd(unit);
                    break;
            }
        }

        // MAX full-screen ads have no destroy call; loading again replaces them.
        public void Destroy(MaxFormat format)
        {
        }

        public void ShowBanner(string adUnitId, BannerPosition position, Action<bool, string> onLoaded)
        {
            if (_bannerUnit != adUnitId)
            {
                if (_bannerUnit != null)
                {
                    MaxSdk.DestroyBanner(_bannerUnit);
                }

                _bannerUnit = adUnitId;
                _bannerPosition = position;
                _bannerLoaded = false;
                _bannerLoad = onLoaded;
                MaxSdk.CreateBanner(adUnitId, new MaxSdkBase.AdViewConfiguration(ToAdViewPosition(position)));
                MaxSdk.SetBannerBackgroundColor(adUnitId, MaxAds.BannerBackgroundColor);
                MaxSdk.ShowBanner(adUnitId);
                return;
            }

            if (_bannerPosition != position)
            {
                MaxSdk.UpdateBannerPosition(adUnitId, ToAdViewPosition(position));
                _bannerPosition = position;
            }

            MaxSdk.ShowBanner(adUnitId);

            // MAX refreshes the banner by itself; report the next load, or at once when one is already there.
            if (_bannerLoaded)
            {
                onLoaded(true, null);
            }
            else
            {
                _bannerLoad = onLoaded;
            }
        }

        public void HideBanner()
        {
            if (_bannerUnit != null)
            {
                MaxSdk.HideBanner(_bannerUnit);
            }
        }

        private void Subscribe()
        {
            if (_subscribed)
            {
                return;
            }

            _subscribed = true;
            MaxSdkCallbacks.OnApplicationStateChangedEvent += paused => AppStateChanged?.Invoke(!paused);

            MaxSdkCallbacks.Interstitial.OnAdLoadedEvent += (unit, _) => Loaded(MaxFormat.Interstitial, unit, true, null);
            MaxSdkCallbacks.Interstitial.OnAdLoadFailedEvent += (unit, error) => Loaded(MaxFormat.Interstitial, unit, false, error?.Message);
            MaxSdkCallbacks.Interstitial.OnAdDisplayedEvent += (unit, _) => On(MaxFormat.Interstitial, unit, e => e.Opened());
            MaxSdkCallbacks.Interstitial.OnAdDisplayFailedEvent += (unit, error, _) => On(MaxFormat.Interstitial, unit, e => e.Failed(error?.Message));
            MaxSdkCallbacks.Interstitial.OnAdClickedEvent += (unit, _) => On(MaxFormat.Interstitial, unit, e => e.Clicked());
            MaxSdkCallbacks.Interstitial.OnAdHiddenEvent += (unit, _) => On(MaxFormat.Interstitial, unit, e => e.Closed());
            MaxSdkCallbacks.Interstitial.OnAdRevenuePaidEvent += (unit, info) => Revenue(MaxFormat.Interstitial, unit, info);

            MaxSdkCallbacks.Rewarded.OnAdLoadedEvent += (unit, _) => Loaded(MaxFormat.Rewarded, unit, true, null);
            MaxSdkCallbacks.Rewarded.OnAdLoadFailedEvent += (unit, error) => Loaded(MaxFormat.Rewarded, unit, false, error?.Message);
            MaxSdkCallbacks.Rewarded.OnAdDisplayedEvent += (unit, _) => On(MaxFormat.Rewarded, unit, e => e.Opened());
            MaxSdkCallbacks.Rewarded.OnAdDisplayFailedEvent += (unit, error, _) => On(MaxFormat.Rewarded, unit, e => e.Failed(error?.Message));
            MaxSdkCallbacks.Rewarded.OnAdClickedEvent += (unit, _) => On(MaxFormat.Rewarded, unit, e => e.Clicked());
            MaxSdkCallbacks.Rewarded.OnAdReceivedRewardEvent += (unit, _, __) => On(MaxFormat.Rewarded, unit, e => e.Rewarded());
            MaxSdkCallbacks.Rewarded.OnAdHiddenEvent += (unit, _) => On(MaxFormat.Rewarded, unit, e => e.Closed());
            MaxSdkCallbacks.Rewarded.OnAdRevenuePaidEvent += (unit, info) => Revenue(MaxFormat.Rewarded, unit, info);

            MaxSdkCallbacks.AppOpen.OnAdLoadedEvent += (unit, _) => Loaded(MaxFormat.AppOpen, unit, true, null);
            MaxSdkCallbacks.AppOpen.OnAdLoadFailedEvent += (unit, error) => Loaded(MaxFormat.AppOpen, unit, false, error?.Message);
            MaxSdkCallbacks.AppOpen.OnAdDisplayedEvent += (unit, _) => On(MaxFormat.AppOpen, unit, e => e.Opened());
            MaxSdkCallbacks.AppOpen.OnAdDisplayFailedEvent += (unit, error, _) => On(MaxFormat.AppOpen, unit, e => e.Failed(error?.Message));
            MaxSdkCallbacks.AppOpen.OnAdClickedEvent += (unit, _) => On(MaxFormat.AppOpen, unit, e => e.Clicked());
            MaxSdkCallbacks.AppOpen.OnAdHiddenEvent += (unit, _) => On(MaxFormat.AppOpen, unit, e => e.Closed());
            MaxSdkCallbacks.AppOpen.OnAdRevenuePaidEvent += (unit, info) => Revenue(MaxFormat.AppOpen, unit, info);

            MaxSdkCallbacks.Banner.OnAdLoadedEvent += (unit, _) => BannerLoaded(unit, true, null);
            MaxSdkCallbacks.Banner.OnAdLoadFailedEvent += (unit, error) => BannerLoaded(unit, false, error?.Message);
            MaxSdkCallbacks.Banner.OnAdRevenuePaidEvent += (unit, info) => Revenue(MaxFormat.Banner, unit, info);
        }

        private void Loaded(MaxFormat format, string unit, bool ok, string error)
        {
            if (_units.TryGetValue(format, out string expected) && expected == unit &&
                _loads.TryGetValue(format, out Action<bool, string> callback))
            {
                _loads.Remove(format);
                callback(ok, error);
            }
        }

        private void On(MaxFormat format, string unit, Action<AdEvents> raise)
        {
            if (!_units.TryGetValue(format, out string expected) || expected != unit ||
                !_shows.TryGetValue(format, out AdEvents events))
            {
                return;
            }

            // Kept after the ad is hidden: a reward can arrive after OnAdHiddenEvent, and MaxAds ignores repeats.
            raise(events);
        }

        private void BannerLoaded(string unit, bool ok, string error)
        {
            if (unit != _bannerUnit)
            {
                return;
            }

            _bannerLoaded = _bannerLoaded || ok;
            Action<bool, string> callback = _bannerLoad;
            _bannerLoad = null;
            callback?.Invoke(ok, error);
        }

        private void Revenue(MaxFormat format, string unit, MaxSdkBase.AdInfo info)
        {
            Paid?.Invoke(new MaxAdRevenue(format, unit, info?.Revenue ?? -1, info?.NetworkName, info?.RevenuePrecision,
                info?.Placement));
        }

        private static MaxSdkBase.AdViewPosition ToAdViewPosition(BannerPosition position) =>
            position == BannerPosition.Top ? MaxSdkBase.AdViewPosition.TopCenter : MaxSdkBase.AdViewPosition.BottomCenter;
    }
}
