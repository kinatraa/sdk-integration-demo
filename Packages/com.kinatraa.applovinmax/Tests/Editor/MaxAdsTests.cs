using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using kinatraa.AppLovinMax.Editor;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace kinatraa.AppLovinMax.Tests
{
    public class MaxAdsTests
    {
        private sealed class FakeBackend : IMaxBackend
        {
            public Action InitDone;
            public readonly Dictionary<MaxFormat, Action<bool, string>> Loads = new Dictionary<MaxFormat, Action<bool, string>>();
            public readonly HashSet<MaxFormat> Loaded = new HashSet<MaxFormat>();
            public readonly List<string> Calls = new List<string>();
            public AdEvents Events;
            public Action<bool, string> BannerLoaded;

            public bool CanLoad => true;
            public event Action<bool> AppStateChanged;
            public event Action<MaxAdRevenue> Paid;

            public void Initialize(Action onDone) => InitDone = onDone;

            public void Load(MaxFormat format, string adUnitId, Action<bool, string> onLoaded)
            {
                Calls.Add("Load " + format);
                Loads[format] = onLoaded;
            }

            public bool CanShow(MaxFormat format) => Loaded.Contains(format);

            public void Show(MaxFormat format, AdEvents events)
            {
                Calls.Add("Show " + format);
                Loaded.Remove(format);
                Events = events;
            }

            public void Destroy(MaxFormat format)
            {
                Calls.Add("Destroy " + format);
                Loaded.Remove(format);
            }

            public void ShowBanner(string adUnitId, BannerPosition position, Action<bool, string> onLoaded)
            {
                Calls.Add("Banner " + position);
                BannerLoaded = onLoaded;
            }

            public void HideBanner() => Calls.Add("HideBanner");

            public void Complete(MaxFormat format, bool ok = true)
            {
                if (ok)
                {
                    Loaded.Add(format);
                }

                Action<bool, string> callback = Loads[format];
                Loads.Remove(format);
                callback(ok, ok ? null : "no fill");
            }

            public void Foreground() => AppStateChanged?.Invoke(true);
            public void Pay(MaxAdRevenue revenue) => Paid?.Invoke(revenue);
            public int CountOf(string call) => Calls.Count(c => c == call);
        }

        private FakeBackend _backend;
        private float _now;
        private List<(float At, Action Action)> _scheduled;
        private List<string> _events;

        private static MaxConfig Config(bool appOpenOnForeground = true) => new MaxConfig
        {
            Android = new MaxAdUnits { Interstitial = "i", Rewarded = "r", AppOpen = "a", Banner = "b" },
            IOS = new MaxAdUnits { Interstitial = "i", Rewarded = "r", AppOpen = "a", Banner = "b" },
            ShowAppOpenOnForeground = appOpenOnForeground,
        };

        [SetUp]
        public void SetUp()
        {
            MaxAds.ResetStatics();
            _backend = new FakeBackend();
            MaxAds.RegisterBackend(_backend);
            _now = 0f;
            _scheduled = new List<(float, Action)>();
            MaxAds.Clock = () => _now;
            MaxAds.Scheduler = (seconds, action) => _scheduled.Add((_now + seconds, action));
            _events = new List<string>();
            MaxAds.AdStarted += () => _events.Add("AdStarted");
            MaxAds.AdEnded += () => _events.Add("AdEnded");
        }

        [TearDown]
        public void TearDown() => MaxAds.ResetStatics();

        private void Advance(float seconds)
        {
            _now += seconds;
            List<(float At, Action Action)> due = _scheduled.Where(s => s.At <= _now).ToList();
            _scheduled.RemoveAll(s => s.At <= _now);
            due.ForEach(s => s.Action());
        }

        private void InitAndLoadAll(bool appOpenOnForeground = true)
        {
            MaxAds.Init(Config(appOpenOnForeground));
            _backend.InitDone();

            foreach (MaxFormat format in _backend.Loads.Keys.ToList())
            {
                _backend.Complete(format);
            }
        }

        [Test]
        public void Init_LoadsEveryConfiguredFullScreenFormat_AfterTheSdkInitialized()
        {
            bool ready = false;
            MaxAds.Init(Config(), () => ready = true);
            CollectionAssert.IsEmpty(_backend.Calls, "Nothing loads before MobileAds.Initialize completes.");

            _backend.InitDone();

            Assert.IsTrue(ready);
            CollectionAssert.AreEquivalent(new[] { "Load Interstitial", "Load Rewarded", "Load AppOpen" }, _backend.Calls);
        }

        [Test]
        public void Init_SkipsFormatsWithoutAnAdUnit()
        {
            MaxAds.Init(new MaxConfig { Android = new MaxAdUnits { Rewarded = "r" }, IOS = new MaxAdUnits { Rewarded = "r" } });
            _backend.InitDone();

            CollectionAssert.AreEqual(new[] { "Load Rewarded" }, _backend.Calls);
        }

        [Test]
        public void Interstitial_RaisesEventsInOrder_AndReloads()
        {
            InitAndLoadAll();
            bool? shown = null;
            MaxAds.AdEnded += () => Assert.IsNull(shown, "onComplete runs after AdEnded.");

            MaxAds.ShowInterstitial(r => shown = r);
            Assert.IsTrue(MaxAds.IsShowingAd);
            _backend.Events.Opened();
            _backend.Events.Closed();

            Assert.AreEqual(true, shown);
            CollectionAssert.AreEqual(new[] { "AdStarted", "AdEnded" }, _events);
            Assert.IsFalse(MaxAds.IsShowingAd);
            Assert.AreEqual(2, _backend.CountOf("Load Interstitial"), "The next interstitial is loaded.");
        }

        [Test]
        public void Show_WhenNotReady_CompletesFalseAtOnce()
        {
            MaxAds.Init(Config());
            _backend.InitDone();
            bool? shown = null;

            MaxAds.ShowInterstitial(r => shown = r);

            Assert.AreEqual(false, shown);
            Assert.AreEqual(0, _backend.CountOf("Show Interstitial"));
        }

        [Test]
        public void Show_BeforeInit_CompletesFalse()
        {
            bool? rewarded = null;
            LogAssert.Expect(LogType.Warning, new Regex("before MaxAds.Init"));

            MaxAds.ShowRewarded(r => rewarded = r);

            Assert.AreEqual(false, rewarded);
        }

        [Test]
        public void OneFullScreenAdAtATime()
        {
            InitAndLoadAll();
            bool? second = null;

            MaxAds.ShowInterstitial();
            MaxAds.ShowRewarded(r => second = r);

            Assert.AreEqual(false, second);
            Assert.AreEqual(0, _backend.CountOf("Show Rewarded"));
        }

        [Test]
        public void Rewarded_GrantsOnlyWithTheRewardEvent()
        {
            InitAndLoadAll();
            var results = new List<bool>();

            MaxAds.ShowRewarded(r => results.Add(r));
            _backend.Events.Opened();
            _backend.Events.Rewarded();
            _backend.Events.Closed();

            CollectionAssert.AreEqual(new[] { true }, results);
        }

        [Test]
        public void Rewarded_WaitsBrieflyForARewardThatArrivesAfterTheClose()
        {
            InitAndLoadAll();
            bool? rewarded = null;

            MaxAds.ShowRewarded(r => rewarded = r);
            _backend.Events.Opened();
            _backend.Events.Closed();
            Assert.IsNull(rewarded);
            _backend.Events.Rewarded();
            Advance(MaxAds.LateRewardSeconds);

            Assert.AreEqual(true, rewarded);
        }

        [Test]
        public void Rewarded_ClosedWithoutReward_ReportsFalse()
        {
            InitAndLoadAll();
            bool? rewarded = null;

            MaxAds.ShowRewarded(r => rewarded = r);
            _backend.Events.Opened();
            _backend.Events.Closed();
            Advance(MaxAds.LateRewardSeconds);

            Assert.AreEqual(false, rewarded);
        }

        [Test]
        public void FailedToShow_CompletesFalse_WithoutAdEnded_IfItNeverOpened()
        {
            InitAndLoadAll();
            bool? shown = null;

            MaxAds.ShowInterstitial(r => shown = r);
            _backend.Events.Failed("internal error");

            Assert.AreEqual(false, shown);
            CollectionAssert.IsEmpty(_events);
            Assert.AreEqual(2, _backend.CountOf("Load Interstitial"));
        }

        [Test]
        public void Callbacks_RunOnce_EvenIfTheSdkRepeatsEvents()
        {
            InitAndLoadAll();
            int completions = 0;

            MaxAds.ShowInterstitial(_ => completions++);
            _backend.Events.Opened();
            _backend.Events.Opened();
            _backend.Events.Closed();
            _backend.Events.Closed();
            _backend.Events.Failed("late");

            Assert.AreEqual(1, completions);
            CollectionAssert.AreEqual(new[] { "AdStarted", "AdEnded" }, _events);
        }

        [Test]
        public void FailedLoads_AreRetriedWithAGrowingDelay()
        {
            MaxAds.Init(new MaxConfig { Android = new MaxAdUnits { Interstitial = "i" }, IOS = new MaxAdUnits { Interstitial = "i" } });
            _backend.InitDone();

            _backend.Complete(MaxFormat.Interstitial, false);
            Advance(1.9f);
            Assert.AreEqual(1, _backend.CountOf("Load Interstitial"));
            Advance(0.1f);
            Assert.AreEqual(2, _backend.CountOf("Load Interstitial"), "First retry after 2 s.");

            _backend.Complete(MaxFormat.Interstitial, false);
            Advance(3.9f);
            Assert.AreEqual(2, _backend.CountOf("Load Interstitial"));
            Advance(0.1f);
            Assert.AreEqual(3, _backend.CountOf("Load Interstitial"), "Second retry after 4 s.");
        }

        // AppLovin's sample: Math.Pow(2, Math.Min(6, retryAttempt)).
        [TestCase(1, 2f)]
        [TestCase(2, 4f)]
        [TestCase(6, 64f)]
        [TestCase(20, 64f)]
        public void RetryDelay_DoublesUpToTheMaximum(int failures, float expected)
        {
            Assert.AreEqual(expected, MaxAds.RetryDelay(failures));
        }

        [Test]
        public void LoadedAds_DoNotExpireHere_BecauseMaxReloadsExpiredAdsItself()
        {
            InitAndLoadAll();

            _now += 24 * 3600f;

            Assert.IsTrue(MaxAds.IsInterstitialReady);
            Assert.AreEqual(0, _backend.CountOf("Destroy Interstitial"));
        }

        [Test]
        public void AppOpen_ShowsOnForeground_WhenNoOtherAdIsOnScreen()
        {
            InitAndLoadAll();

            MaxAds.ShowInterstitial();
            _backend.Foreground();
            Assert.AreEqual(0, _backend.CountOf("Show AppOpen"), "Not over another ad.");
            _backend.Events.Closed();

            _backend.Foreground();

            Assert.AreEqual(1, _backend.CountOf("Show AppOpen"));
        }

        [Test]
        public void AppOpen_IsNotShown_WhenReturningFromAnAdClick()
        {
            InitAndLoadAll();
            MaxAds.ShowInterstitial();
            _backend.Events.Opened();
            _backend.Events.Clicked();
            _backend.Events.Closed();

            _backend.Foreground();
            Assert.AreEqual(0, _backend.CountOf("Show AppOpen"));
            _backend.Foreground();

            Assert.AreEqual(1, _backend.CountOf("Show AppOpen"), "Only the return from the click is skipped.");
        }

        [Test]
        public void AppOpen_OnForeground_CanBeTurnedOff()
        {
            InitAndLoadAll(appOpenOnForeground: false);

            _backend.Foreground();
            MaxAds.ShowAppOpen();

            Assert.AreEqual(1, _backend.CountOf("Show AppOpen"), "Only the explicit ShowAppOpen.");
        }

        [Test]
        public void Banner_Shows_Hides_AndRetriesFailedLoads()
        {
            InitAndLoadAll();

            MaxAds.ShowBanner(BannerPosition.Top);
            _backend.BannerLoaded(false, "no fill");
            Advance(2f);
            Assert.AreEqual(2, _backend.CountOf("Banner Top"));
            _backend.BannerLoaded(true, null);
            Assert.IsTrue(MaxAds.IsBannerShown);

            MaxAds.HideBanner();

            Assert.IsFalse(MaxAds.IsBannerShown);
            Assert.AreEqual(1, _backend.CountOf("HideBanner"));
        }

        [Test]
        public void Banner_LoadAfterHide_IsIgnored()
        {
            InitAndLoadAll();
            MaxAds.ShowBanner();

            MaxAds.HideBanner();
            _backend.BannerLoaded(true, null);

            Assert.IsFalse(MaxAds.IsBannerShown);
        }

        [Test]
        public void RevenuePaid_IsForwarded()
        {
            InitAndLoadAll();
            MaxAdRevenue? paid = null;
            MaxAds.RevenuePaid += r => paid = r;

            _backend.Pay(new MaxAdRevenue(MaxFormat.Rewarded, "r", 0.0015, "AppLovin", "exact", "level_end"));

            Assert.AreEqual(0.0015, paid.Value.Revenue, 1e-9);
            Assert.AreEqual("AppLovin", paid.Value.NetworkName);
        }

        [Test]
        public void HandlerExceptions_AreLogged_AndDoNotBreakTheFlow()
        {
            InitAndLoadAll();
            MaxAds.AdStarted += () => throw new InvalidOperationException("boom");
            bool? shown = null;
            LogAssert.Expect(LogType.Exception, new Regex("boom"));

            MaxAds.ShowInterstitial(r => shown = r);
            _backend.Events.Opened();
            _backend.Events.Closed();

            Assert.AreEqual(true, shown);
        }

        [Test]
        public void WithoutTheSdk_InPlayerBuilds_NothingLoadsOrRetries()
        {
            MaxAds.ResetStatics();
            MaxSimulation.SimulateAds = false;
            MaxAds.Scheduler = (seconds, action) => _scheduled.Add((seconds, action));
            MaxAds.Init(Config());
            bool? rewarded = null;

            MaxAds.ShowRewarded(r => rewarded = r);

            Assert.AreEqual(false, rewarded);
            Assert.IsFalse(MaxAds.IsSdkInstalled);
            CollectionAssert.IsEmpty(_scheduled, "No retries are scheduled.");
        }

        [Test]
        public void WithoutTheSdk_InTheEditor_AdsAreSimulated()
        {
            MaxAds.ResetStatics();
            MaxAds.Scheduler = (seconds, action) => _scheduled.Add((seconds, action));
            MaxAds.AdStarted += () => _events.Add("AdStarted");
            MaxAds.Init(Config());
            bool? rewarded = null;

            MaxAds.ShowRewarded(r => rewarded = r);
            Assert.AreEqual(new[] { "AdStarted" }, _events.ToArray());
            _scheduled.ForEach(s => s.Action());

            Assert.AreEqual(true, rewarded);
        }

        [Test]
        public void DefineSync_Merge_KeepsOtherDefines()
        {
            CollectionAssert.AreEqual(new[] { "A", "KINATRAA_APPLOVINMAX" }, MaxDefineSync.Merge(new[] { "A" }, new[] { "KINATRAA_APPLOVINMAX" }));
            CollectionAssert.AreEqual(new[] { "A" }, MaxDefineSync.Merge(new[] { "KINATRAA_APPLOVINMAX", "A" }, new string[0]));
        }

        [Test]
        public void DefineSync_Merge_KeepsTheOrderOfDefinesAlreadySet()
        {
            string[] current = { "KINATRAA_APPLOVINMAX", "KINATRAA_FIREBASE_APP", "B" };
            CollectionAssert.AreEqual(current, MaxDefineSync.Merge(current, new[] { "KINATRAA_APPLOVINMAX" }));
        }
    }
}
