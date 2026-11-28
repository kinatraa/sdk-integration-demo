using System;
using System.Collections.Generic;
using UnityEngine;

namespace kinatraa.AdMob
{
    /// <summary>
    /// Google AdMob through the Google Mobile Ads Unity SDK: interstitial, rewarded, app open and anchored adaptive
    /// banner ads, loaded ahead and reloaded automatically.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item><description>After <see cref="Init"/>, every configured format is loaded and kept loaded: reloaded after
    /// each show, after expiry (1 hour for interstitial and rewarded, 4 hours for app open, as Google documents),
    /// and after a failed load with a growing delay (2 s, 4 s, ... up to <see cref="MaxRetryDelaySeconds"/>).
    /// </description></item>
    /// <item><description>One full-screen ad at a time. <see cref="AdStarted"/> / <see cref="AdEnded"/> bracket it:
    /// mute and pause there. Every callback is invoked once; exceptions in callbacks and handlers are logged.
    /// </description></item>
    /// <item><description>SDK events arrive on a background thread; they are moved to the main thread.</description></item>
    /// <item><description>Without the Google Mobile Ads SDK, ads are simulated in the Editor
    /// (<see cref="AdMobSimulation"/>) and never shown in player builds.</description></item>
    /// <item><description>Main thread only. Static state is reset at the start of every play session.</description></item>
    /// </list>
    /// </remarks>
    public static class AdMobAds
    {
        internal const string LogPrefix = "[kinatraa.AdMob] ";

        /// <summary>Longest delay between two attempts to load a format after failures.</summary>
        public const float MaxRetryDelaySeconds = 64f;

        // Google: interstitial and rewarded ads expire after an hour, app open ads after four hours.
        internal static readonly Dictionary<AdMobFormat, float> ExpirySeconds = new Dictionary<AdMobFormat, float>
        {
            { AdMobFormat.Interstitial, 3600f },
            { AdMobFormat.Rewarded, 3600f },
            { AdMobFormat.AppOpen, 4 * 3600f },
        };

        // A rewarded ad's reward can arrive just after its close event: wait this long before reporting "no reward".
        internal const float LateRewardSeconds = 0.5f;

        private static readonly Dictionary<AdMobFormat, Slot> _sSlots = new Dictionary<AdMobFormat, Slot>();
        private static IAdMobBackend _sBackend;
        private static AdMobConfig _sConfig;
        private static AdMobRunner _sRunner;
        private static Action _sPendingReady;
        private static bool _sStarted;
        private static bool _sInitialized;
        private static bool _sShowing;
        private static bool _sSkipNextForeground;
        private static BannerPosition? _sBannerPosition;
        private static bool _sBannerLoaded;

        /// <summary>Real-time clock, replaced by tests.</summary>
        internal static Func<float> Clock = () => Time.realtimeSinceStartup;

        /// <summary>Delayed call, replaced by tests.</summary>
        internal static Action<float, Action> Scheduler;

        /// <summary>Raised when a full-screen ad opens: mute audio and pause the game here.</summary>
        public static event Action AdStarted;

        /// <summary>Raised when a full-screen ad that opened is gone: unmute and resume here.</summary>
        public static event Action AdEnded;

        /// <summary>Revenue of each impression (AdMob's paid event), for your analytics.</summary>
        public static event Action<AdRevenue> RevenuePaid;

        public static bool IsInitialized => _sInitialized;

        /// <summary>True while a full-screen ad is on screen.</summary>
        public static bool IsShowingAd => _sShowing;

        /// <summary>True when the Google Mobile Ads SDK is installed (otherwise ads are simulated or absent).</summary>
        public static bool IsSdkInstalled => _sBackend != null && !(_sBackend is NullAdMobBackend);

        public static bool IsInterstitialReady => IsReady(AdMobFormat.Interstitial);
        public static bool IsRewardedReady => IsReady(AdMobFormat.Rewarded);
        public static bool IsAppOpenReady => IsReady(AdMobFormat.AppOpen);

        /// <summary>True while the banner is requested and loaded.</summary>
        public static bool IsBannerShown => _sBannerPosition.HasValue && _sBannerLoaded;

        /// <summary>
        /// Initializes the Google Mobile Ads SDK and starts loading the configured formats. Set your AdMob app ids in
        /// Assets &gt; Google Mobile Ads &gt; Settings first. Calling it again only waits for the same start.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="config"/> is null.</exception>
        public static void Init(AdMobConfig config, Action onReady = null)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            if (_sInitialized)
            {
                SafeInvoke(onReady);
                return;
            }

            _sPendingReady += onReady;

            if (_sStarted)
            {
                return;
            }

            _sStarted = true;
            _sConfig = config;
            _sBackend ??= new NullAdMobBackend();

            if (Application.isPlaying && Scheduler == null)
            {
                _sRunner = AdMobRunner.Create();
            }

            _sBackend.Paid += OnPaid;
            _sBackend.AppStateChanged += OnAppStateChanged;

            try
            {
                _sBackend.Initialize(OnInitialized);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                OnInitialized();
            }
        }

        /// <summary>
        /// Shows an interstitial. <paramref name="onComplete"/> runs once: true when an ad was shown and closed, false
        /// when none was ready (the next one is already loading).
        /// </summary>
        public static void ShowInterstitial(Action<bool> onComplete = null) =>
            Show(AdMobFormat.Interstitial, onComplete);

        /// <summary>
        /// Shows a rewarded ad. <paramref name="onComplete"/> runs once after the ad closed, with true only when the
        /// player earned the reward.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="onComplete"/> is null.</exception>
        public static void ShowRewarded(Action<bool> onComplete)
        {
            if (onComplete == null)
            {
                throw new ArgumentNullException(nameof(onComplete));
            }

            Show(AdMobFormat.Rewarded, onComplete);
        }

        /// <summary>Shows the app open ad now (for example from your loading screen).</summary>
        public static void ShowAppOpen(Action<bool> onComplete = null) => Show(AdMobFormat.AppOpen, onComplete);

        /// <summary>Shows an anchored adaptive banner (creating and loading it the first time).</summary>
        public static void ShowBanner(BannerPosition position = BannerPosition.Bottom)
        {
            string unit = UnitOf(AdMobFormat.Banner);

            if (!_sInitialized || string.IsNullOrEmpty(unit))
            {
                Debug.LogWarning(LogPrefix + (!_sInitialized
                    ? "ShowBanner called before AdMobAds.Init completed."
                    : "ShowBanner: no banner ad unit configured for this platform."));
                return;
            }

            _sBannerPosition = position;
            LoadBanner(unit, 0);
        }

        /// <summary>Hides the banner. <see cref="ShowBanner"/> shows it again.</summary>
        public static void HideBanner()
        {
            _sBannerPosition = null;
            _sBannerLoaded = false;

            if (_sInitialized)
            {
                Call(() => _sBackend.HideBanner());
            }
        }

        internal static void RegisterBackend(IAdMobBackend backend) => _sBackend = backend;

        internal static void Log(string message)
        {
            if (Application.isEditor)
            {
                Debug.Log(LogPrefix + message);
            }
        }

        internal static void Schedule(float seconds, Action action)
        {
            if (Scheduler != null)
            {
                Scheduler(seconds, action);
            }
            else if (_sRunner != null)
            {
                _sRunner.RunAfter(seconds, action);
            }
            else
            {
                action();
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void ResetStatics()
        {
            if (_sBackend != null)
            {
                _sBackend.Paid -= OnPaid;
                _sBackend.AppStateChanged -= OnAppStateChanged;
            }

            if (_sRunner != null)
            {
                UnityEngine.Object.Destroy(_sRunner.gameObject);
            }

            _sSlots.Clear();
            _sBackend = null;
            _sConfig = null;
            _sRunner = null;
            _sPendingReady = null;
            _sStarted = false;
            _sInitialized = false;
            _sShowing = false;
            _sSkipNextForeground = false;
            _sBannerPosition = null;
            _sBannerLoaded = false;
            Clock = () => Time.realtimeSinceStartup;
            Scheduler = null;
            AdStarted = null;
            AdEnded = null;
            RevenuePaid = null;
            AdMobSimulation.Reset();
        }

        private static void OnInitialized()
        {
            if (_sInitialized)
            {
                return;
            }

            _sInitialized = true;

            foreach (AdMobFormat format in ExpirySeconds.Keys)
            {
                if (!string.IsNullOrEmpty(UnitOf(format)))
                {
                    _sSlots[format] = new Slot();
                    Load(format);
                }
            }

            Action pending = _sPendingReady;
            _sPendingReady = null;
            SafeInvoke(pending);
        }

        private static string UnitOf(AdMobFormat format)
        {
            AdMobAdUnits units = _sConfig?.Current;

            switch (format)
            {
                case AdMobFormat.Interstitial:
                    return units?.Interstitial;
                case AdMobFormat.Rewarded:
                    return units?.Rewarded;
                case AdMobFormat.AppOpen:
                    return units?.AppOpen;
                default:
                    return units?.Banner;
            }
        }

        private static bool IsReady(AdMobFormat format)
        {
            if (!_sInitialized || !_sSlots.TryGetValue(format, out Slot slot) || !slot.Loaded)
            {
                return false;
            }

            if (Clock() - slot.LoadedAt >= ExpirySeconds[format])
            {
                // Expired: drop it and load a fresh one.
                slot.Loaded = false;
                Call(() => _sBackend.Destroy(format));
                Load(format);
                return false;
            }

            return CallOr(() => _sBackend.CanShow(format), false);
        }

        private static void Load(AdMobFormat format)
        {
            if (!_sSlots.TryGetValue(format, out Slot slot) || slot.Loading || !_sBackend.CanLoad)
            {
                return;
            }

            slot.Loading = true;
            int generation = ++slot.Generation;

            Call(() => _sBackend.Load(format, UnitOf(format), (ok, error) =>
            {
                if (generation != slot.Generation || !_sSlots.ContainsKey(format))
                {
                    return;
                }

                slot.Loading = false;

                if (ok)
                {
                    slot.Loaded = true;
                    slot.LoadedAt = Clock();
                    slot.Failures = 0;
                    return;
                }

                slot.Failures++;
                float delay = RetryDelay(slot.Failures);
                Log($"{format} failed to load ({error}); retrying in {delay:0} s.");
                Schedule(delay, () =>
                {
                    if (generation == slot.Generation)
                    {
                        Load(format);
                    }
                });
            }), () => slot.Loading = false);
        }

        /// <summary>2 s after the first failure, doubling up to <see cref="MaxRetryDelaySeconds"/>.</summary>
        internal static float RetryDelay(int failures) =>
            Mathf.Min(MaxRetryDelaySeconds, Mathf.Pow(2f, Mathf.Clamp(failures, 1, 10)));

        private static void Show(AdMobFormat format, Action<bool> onComplete)
        {
            if (!_sInitialized || _sShowing || !IsReady(format))
            {
                if (!_sInitialized)
                {
                    Debug.LogWarning(LogPrefix + $"Show {format} called before AdMobAds.Init completed.");
                }

                SafeInvoke(onComplete, false);
                return;
            }

            Slot slot = _sSlots[format];
            slot.Loaded = false;
            _sShowing = true;
            bool opened = false;
            bool rewarded = false;
            bool finished = false;

            void Finish(bool result)
            {
                if (finished)
                {
                    return;
                }

                finished = true;
                _sShowing = false;

                if (opened)
                {
                    Raise(AdEnded);
                }

                SafeInvoke(onComplete, result);
                Load(format);
            }

            var events = new AdEvents
            {
                Opened = () =>
                {
                    if (!opened && !finished)
                    {
                        opened = true;
                        Raise(AdStarted);
                    }
                },
                Rewarded = () => rewarded = true,
                Clicked = () => _sSkipNextForeground = true,
                Failed = error =>
                {
                    Log($"{format} failed to show: {error}");
                    Finish(false);
                },
                Closed = () =>
                {
                    if (format != AdMobFormat.Rewarded || rewarded)
                    {
                        Finish(format != AdMobFormat.Rewarded || rewarded);
                        return;
                    }

                    Schedule(LateRewardSeconds, () => Finish(rewarded));
                },
            };

            if (!Call(() => _sBackend.Show(format, events)))
            {
                Finish(false);
            }
        }

        private static void LoadBanner(string unit, int failures)
        {
            BannerPosition? requested = _sBannerPosition;

            if (!requested.HasValue)
            {
                return;
            }

            Call(() => _sBackend.ShowBanner(unit, requested.Value, (ok, error) =>
            {
                if (_sBannerPosition != requested)
                {
                    return;
                }

                _sBannerLoaded = ok;

                if (!ok && _sBackend.CanLoad)
                {
                    float delay = RetryDelay(failures + 1);
                    Log($"Banner failed to load ({error}); retrying in {delay:0} s.");
                    Schedule(delay, () => LoadBanner(unit, failures + 1));
                }
            }));
        }

        private static void OnAppStateChanged(bool foreground)
        {
            if (!foreground)
            {
                return;
            }

            // Returning from an ad click is not a new visit: don't greet the player with another ad.
            if (_sSkipNextForeground)
            {
                _sSkipNextForeground = false;
                return;
            }

            if (_sConfig != null && _sConfig.ShowAppOpenOnForeground && !_sShowing && IsReady(AdMobFormat.AppOpen))
            {
                Show(AdMobFormat.AppOpen, null);
            }
        }

        private static void OnPaid(AdRevenue revenue) => SafeInvoke(RevenuePaid, revenue);

        private static bool Call(Action call, Action onError = null)
        {
            try
            {
                call();
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                onError?.Invoke();
                return false;
            }
        }

        private static T CallOr<T>(Func<T> call, T fallback)
        {
            try
            {
                return call();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                return fallback;
            }
        }

        private static void Raise(Action handlers) => SafeInvoke(handlers);

        private static void SafeInvoke(Action callback)
        {
            if (callback == null)
            {
                return;
            }

            foreach (Delegate handler in callback.GetInvocationList())
            {
                try
                {
                    ((Action)handler)();
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception);
                }
            }
        }

        private static void SafeInvoke<T>(Action<T> callback, T value)
        {
            if (callback == null)
            {
                return;
            }

            foreach (Delegate handler in callback.GetInvocationList())
            {
                try
                {
                    ((Action<T>)handler)(value);
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception);
                }
            }
        }

        private sealed class Slot
        {
            public bool Loaded;
            public bool Loading;
            public float LoadedAt;
            public int Failures;
            public int Generation;
        }
    }
}
