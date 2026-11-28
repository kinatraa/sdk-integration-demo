using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using kinatraa.AdMob.Editor;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace kinatraa.AdMob.Tests
{
    public class AdMobAdsTests
    {
        private sealed class FakeBackend : IAdMobBackend
        {
            public Action InitDone;
            public readonly Dictionary<AdMobFormat, Action<bool, string>> Loads = new Dictionary<AdMobFormat, Action<bool, string>>();
            public readonly HashSet<AdMobFormat> Loaded = new HashSet<AdMobFormat>();
            public readonly List<string> Calls = new List<string>();
            public AdEvents Events;
            public Action<bool, string> BannerLoaded;

            public bool CanLoad => true;
            public event Action<bool> AppStateChanged;
            public event Action<AdRevenue> Paid;

            public void Initialize(Action onDone) => InitDone = onDone;

            public void Load(AdMobFormat format, string adUnitId, Action<bool, string> onLoaded)
            {
                Calls.Add("Load " + format);
                Loads[format] = onLoaded;
            }

            public bool CanShow(AdMobFormat format) => Loaded.Contains(format);

            public void Show(AdMobFormat format, AdEvents events)
            {
                Calls.Add("Show " + format);
                Loaded.Remove(format);
                Events = events;
            }

            public void Destroy(AdMobFormat format)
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

            public void Complete(AdMobFormat format, bool ok = true)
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
            public void Pay(AdRevenue revenue) => Paid?.Invoke(revenue);
            public int CountOf(string call) => Calls.Count(c => c == call);
        }

        private FakeBackend _backend;
        private float _now;
        private List<(float At, Action Action)> _scheduled;
        private List<string> _events;

        private static AdMobConfig Config(bool appOpenOnForeground = true) => new AdMobConfig
        {
            Android = new AdMobAdUnits { Interstitial = "i", Rewarded = "r", AppOpen = "a", Banner = "b" },
            IOS = new AdMobAdUnits { Interstitial = "i", Rewarded = "r", AppOpen = "a", Banner = "b" },
            ShowAppOpenOnForeground = appOpenOnForeground,
        };

        [SetUp]
        public void SetUp()
        {
            AdMobAds.ResetStatics();
            _backend = new FakeBackend();
            AdMobAds.RegisterBackend(_backend);
            _now = 0f;
            _scheduled = new List<(float, Action)>();
            AdMobAds.Clock = () => _now;
            AdMobAds.Scheduler = (seconds, action) => _scheduled.Add((_now + seconds, action));
            _events = new List<string>();
            AdMobAds.AdStarted += () => _events.Add("AdStarted");
            AdMobAds.AdEnded += () => _events.Add("AdEnded");
        }

        [TearDown]
        public void TearDown() => AdMobAds.ResetStatics();

        private void Advance(float seconds)
        {
            _now += seconds;
            List<(float At, Action Action)> due = _scheduled.Where(s => s.At <= _now).ToList();
            _scheduled.RemoveAll(s => s.At <= _now);
            due.ForEach(s => s.Action());
        }

        private void InitAndLoadAll(bool appOpenOnForeground = true)
        {
            AdMobAds.Init(Config(appOpenOnForeground));
            _backend.InitDone();

            foreach (AdMobFormat format in _backend.Loads.Keys.ToList())
            {
                _backend.Complete(format);
            }
        }

        [Test]
        public void Init_LoadsEveryConfiguredFullScreenFormat_AfterTheSdkInitialized()
        {
            bool ready = false;
            AdMobAds.Init(Config(), () => ready = true);
            CollectionAssert.IsEmpty(_backend.Calls, "Nothing loads before MobileAds.Initialize completes.");

            _backend.InitDone();

            Assert.IsTrue(ready);
            CollectionAssert.AreEquivalent(new[] { "Load Interstitial", "Load Rewarded", "Load AppOpen" }, _backend.Calls);
        }

        [Test]
        public void Init_SkipsFormatsWithoutAnAdUnit()
        {
            AdMobAds.Init(new AdMobConfig { Android = new AdMobAdUnits { Rewarded = "r" }, IOS = new AdMobAdUnits { Rewarded = "r" } });
            _backend.InitDone();

            CollectionAssert.AreEqual(new[] { "Load Rewarded" }, _backend.Calls);
        }

        [Test]
        public void Interstitial_RaisesEventsInOrder_AndReloads()
        {
            InitAndLoadAll();
            bool? shown = null;
            AdMobAds.AdEnded += () => Assert.IsNull(shown, "onComplete runs after AdEnded.");

            AdMobAds.ShowInterstitial(r => shown = r);
            Assert.IsTrue(AdMobAds.IsShowingAd);
            _backend.Events.Opened();
            _backend.Events.Closed();

            Assert.AreEqual(true, shown);
            CollectionAssert.AreEqual(new[] { "AdStarted", "AdEnded" }, _events);
            Assert.IsFalse(AdMobAds.IsShowingAd);
            Assert.AreEqual(2, _backend.CountOf("Load Interstitial"), "The next interstitial is loaded.");
        }

        [Test]
        public void Show_WhenNotReady_CompletesFalseAtOnce()
        {
            AdMobAds.Init(Config());
            _backend.InitDone();
            bool? shown = null;

            AdMobAds.ShowInterstitial(r => shown = r);

            Assert.AreEqual(false, shown);
            Assert.AreEqual(0, _backend.CountOf("Show Interstitial"));
        }

        [Test]
        public void Show_BeforeInit_CompletesFalse()
        {
            bool? rewarded = null;
            LogAssert.Expect(LogType.Warning, new Regex("before AdMobAds.Init"));

            AdMobAds.ShowRewarded(r => rewarded = r);

            Assert.AreEqual(false, rewarded);
        }

        [Test]
        public void OneFullScreenAdAtATime()
        {
            InitAndLoadAll();
            bool? second = null;

            AdMobAds.ShowInterstitial();
            AdMobAds.ShowRewarded(r => second = r);

            Assert.AreEqual(false, second);
            Assert.AreEqual(0, _backend.CountOf("Show Rewarded"));
        }

        [Test]
        public void Rewarded_GrantsOnlyWithTheRewardEvent()
        {
            InitAndLoadAll();
            var results = new List<bool>();

            AdMobAds.ShowRewarded(r => results.Add(r));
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

            AdMobAds.ShowRewarded(r => rewarded = r);
            _backend.Events.Opened();
            _backend.Events.Closed();
            Assert.IsNull(rewarded);
            _backend.Events.Rewarded();
            Advance(AdMobAds.LateRewardSeconds);

            Assert.AreEqual(true, rewarded);
        }

        [Test]
        public void Rewarded_ClosedWithoutReward_ReportsFalse()
        {
            InitAndLoadAll();
            bool? rewarded = null;

            AdMobAds.ShowRewarded(r => rewarded = r);
            _backend.Events.Opened();
            _backend.Events.Closed();
            Advance(AdMobAds.LateRewardSeconds);

            Assert.AreEqual(false, rewarded);
        }

        [Test]
        public void FailedToShow_CompletesFalse_WithoutAdEnded_IfItNeverOpened()
        {
            InitAndLoadAll();
            bool? shown = null;

            AdMobAds.ShowInterstitial(r => shown = r);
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

            AdMobAds.ShowInterstitial(_ => completions++);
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
            AdMobAds.Init(new AdMobConfig { Android = new AdMobAdUnits { Interstitial = "i" }, IOS = new AdMobAdUnits { Interstitial = "i" } });
            _backend.InitDone();

            _backend.Complete(AdMobFormat.Interstitial, false);
            Advance(1.9f);
            Assert.AreEqual(1, _backend.CountOf("Load Interstitial"));
            Advance(0.1f);
            Assert.AreEqual(2, _backend.CountOf("Load Interstitial"), "First retry after 2 s.");

            _backend.Complete(AdMobFormat.Interstitial, false);
            Advance(3.9f);
            Assert.AreEqual(2, _backend.CountOf("Load Interstitial"));
            Advance(0.1f);
            Assert.AreEqual(3, _backend.CountOf("Load Interstitial"), "Second retry after 4 s.");
        }

        [TestCase(1, 2f)]
        [TestCase(2, 4f)]
        [TestCase(6, 64f)]
        [TestCase(20, 64f)]
        public void RetryDelay_DoublesUpToTheMaximum(int failures, float expected)
        {
            Assert.AreEqual(expected, AdMobAds.RetryDelay(failures));
        }

        [Test]
        public void ExpiredAds_AreDroppedAndReloaded()
        {
            InitAndLoadAll();
            Assert.IsTrue(AdMobAds.IsInterstitialReady);

            _now += 3600f;

            Assert.IsFalse(AdMobAds.IsInterstitialReady);
            Assert.AreEqual(1, _backend.CountOf("Destroy Interstitial"));
            Assert.AreEqual(2, _backend.CountOf("Load Interstitial"));
            Assert.IsTrue(AdMobAds.IsAppOpenReady, "App open ads last four hours.");
        }

        [Test]
        public void AppOpen_ShowsOnForeground_WhenNoOtherAdIsOnScreen()
        {
            InitAndLoadAll();

            AdMobAds.ShowInterstitial();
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
            AdMobAds.ShowInterstitial();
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
            AdMobAds.ShowAppOpen();

            Assert.AreEqual(1, _backend.CountOf("Show AppOpen"), "Only the explicit ShowAppOpen.");
        }

        [Test]
        public void Banner_Shows_Hides_AndRetriesFailedLoads()
        {
            InitAndLoadAll();

            AdMobAds.ShowBanner(BannerPosition.Top);
            _backend.BannerLoaded(false, "no fill");
            Advance(2f);
            Assert.AreEqual(2, _backend.CountOf("Banner Top"));
            _backend.BannerLoaded(true, null);
            Assert.IsTrue(AdMobAds.IsBannerShown);

            AdMobAds.HideBanner();

            Assert.IsFalse(AdMobAds.IsBannerShown);
            Assert.AreEqual(1, _backend.CountOf("HideBanner"));
        }

        [Test]
        public void Banner_LoadAfterHide_IsIgnored()
        {
            InitAndLoadAll();
            AdMobAds.ShowBanner();

            AdMobAds.HideBanner();
            _backend.BannerLoaded(true, null);

            Assert.IsFalse(AdMobAds.IsBannerShown);
        }

        [Test]
        public void RevenuePaid_IsForwarded()
        {
            InitAndLoadAll();
            AdRevenue? paid = null;
            AdMobAds.RevenuePaid += r => paid = r;

            _backend.Pay(new AdRevenue(AdMobFormat.Rewarded, "r", 1500, "USD", "Precise"));

            Assert.AreEqual(0.0015, paid.Value.Value, 1e-9);
        }

        [Test]
        public void HandlerExceptions_AreLogged_AndDoNotBreakTheFlow()
        {
            InitAndLoadAll();
            AdMobAds.AdStarted += () => throw new InvalidOperationException("boom");
            bool? shown = null;
            LogAssert.Expect(LogType.Exception, new Regex("boom"));

            AdMobAds.ShowInterstitial(r => shown = r);
            _backend.Events.Opened();
            _backend.Events.Closed();

            Assert.AreEqual(true, shown);
        }

        [Test]
        public void WithoutTheSdk_InPlayerBuilds_NothingLoadsOrRetries()
        {
            AdMobAds.ResetStatics();
            AdMobSimulation.SimulateAds = false;
            AdMobAds.Scheduler = (seconds, action) => _scheduled.Add((seconds, action));
            AdMobAds.Init(Config());
            bool? rewarded = null;

            AdMobAds.ShowRewarded(r => rewarded = r);

            Assert.AreEqual(false, rewarded);
            Assert.IsFalse(AdMobAds.IsSdkInstalled);
            CollectionAssert.IsEmpty(_scheduled, "No retries are scheduled.");
        }

        [Test]
        public void WithoutTheSdk_InTheEditor_AdsAreSimulated()
        {
            AdMobAds.ResetStatics();
            AdMobAds.Scheduler = (seconds, action) => _scheduled.Add((seconds, action));
            AdMobAds.AdStarted += () => _events.Add("AdStarted");
            AdMobAds.Init(Config());
            bool? rewarded = null;

            AdMobAds.ShowRewarded(r => rewarded = r);
            Assert.AreEqual(new[] { "AdStarted" }, _events.ToArray());
            _scheduled.ForEach(s => s.Action());

            Assert.AreEqual(true, rewarded);
        }

        [Test]
        public void DefineSync_Merge_KeepsOtherDefines()
        {
            CollectionAssert.AreEqual(new[] { "A", "KINATRAA_ADMOB" }, AdMobDefineSync.Merge(new[] { "A" }, new[] { "KINATRAA_ADMOB" }));
            CollectionAssert.AreEqual(new[] { "A" }, AdMobDefineSync.Merge(new[] { "KINATRAA_ADMOB", "A" }, new string[0]));
        }

        [Test]
        public void DefineSync_Merge_KeepsTheOrderOfDefinesAlreadySet()
        {
            string[] current = { "KINATRAA_ADMOB", "KINATRAA_FIREBASE_APP", "B" };
            CollectionAssert.AreEqual(current, AdMobDefineSync.Merge(current, new[] { "KINATRAA_ADMOB" }));
        }
    }
}
