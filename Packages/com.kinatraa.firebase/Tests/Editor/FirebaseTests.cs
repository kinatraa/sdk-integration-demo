using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using kinatraa.Firebase.Editor;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace kinatraa.Firebase.Tests
{
    public class FirebaseTests
    {
        private sealed class FakeApp : IAppBackend
        {
            public Action<bool, string> Done;
            public int Inits;

            public void Init(Action<bool, string> onDone)
            {
                Inits++;
                Done = onDone;
            }
        }

        private sealed class FakeAnalytics : IAnalyticsBackend
        {
            public readonly List<string> Calls = new List<string>();

            public void LogEvent(string name, IReadOnlyList<KeyValuePair<string, object>> parameters) =>
                Calls.Add(name + string.Concat(parameters.Select(p => $" {p.Key}={p.Value}:{p.Value.GetType().Name}")));

            public void SetUserProperty(string name, string value) => Calls.Add($"prop {name}={value}");
            public void SetUserId(string userId) => Calls.Add("user " + userId);
            public void SetCollectionEnabled(bool enabled) => Calls.Add("collect " + enabled);
        }

        private sealed class FakeCrashlytics : ICrashlyticsBackend
        {
            public readonly List<string> Calls = new List<string>();

            public void OnAppReady(bool fatal) => Calls.Add("ready fatal=" + fatal);
            public void Log(string message) => Calls.Add("log " + message);
            public void SetCustomKey(string key, string value) => Calls.Add($"key {key}={value}");
            public void SetUserId(string userId) => Calls.Add("user " + userId);
            public void RecordException(Exception exception) => Calls.Add("exception " + exception.Message);
            public void SetCollectionEnabled(bool enabled) => Calls.Add("collect " + enabled);
        }

        private sealed class FakeRemoteConfig : IRemoteConfigBackend
        {
            public readonly Dictionary<string, string> Remote = new Dictionary<string, string>();
            public IDictionary<string, object> Defaults;
            public Action<bool> FetchDone;
            public TimeSpan Expiration;
            public Action<IReadOnlyCollection<string>> OnUpdate;

            public void SetDefaults(IDictionary<string, object> defaults, Action onDone)
            {
                Defaults = defaults;
                onDone();
            }

            public void FetchAndActivate(TimeSpan cacheExpiration, Action<bool> onDone)
            {
                Expiration = cacheExpiration;
                FetchDone = onDone;
            }

            public bool TryGetString(string key, out string value) => Remote.TryGetValue(key, out value);
            public void ListenForUpdates(Action<IReadOnlyCollection<string>> onActivated) => OnUpdate = onActivated;
        }

        private FakeApp _app;
        private FakeAnalytics _analytics;
        private FakeCrashlytics _crashlytics;
        private FakeRemoteConfig _remoteConfig;

        [SetUp]
        public void SetUp()
        {
            FirebaseServices.ResetStatics();
            FirebaseServices.LogCalls = false;
            _app = new FakeApp();
            _analytics = new FakeAnalytics();
            _crashlytics = new FakeCrashlytics();
            _remoteConfig = new FakeRemoteConfig();
        }

        [TearDown]
        public void TearDown() => FirebaseServices.ResetStatics();

        private void RegisterAll()
        {
            FirebaseServices.RegisterApp(_app);
            Analytics.Register(_analytics);
            Crashlytics.Register(_crashlytics);
            RemoteConfig.Register(_remoteConfig);
        }

        [Test]
        public void Init_WithoutTheSdk_ReportsUnavailable_AndCallsAreDropped()
        {
            bool? ready = null;

            FirebaseServices.Init(r => ready = r);
            Analytics.LogEvent("level_start");

            Assert.AreEqual(false, ready);
            Assert.IsFalse(FirebaseServices.IsSdkInstalled);
            Assert.IsTrue(FirebaseServices.IsInitialized);
        }

        [Test]
        public void Init_ReportsOnce_ToEveryCaller()
        {
            RegisterAll();
            var results = new List<bool>();
            FirebaseServices.Init(r => results.Add(r));
            FirebaseServices.Init(r => results.Add(r));

            _app.Done(true, null);
            FirebaseServices.Init(r => results.Add(r));

            CollectionAssert.AreEqual(new[] { true, true, true }, results);
            Assert.AreEqual(1, _app.Inits);
            Assert.IsTrue(FirebaseServices.IsReady);
        }

        [Test]
        public void CallsBeforeReady_AreQueuedInOrder_AndSentWhenReady()
        {
            RegisterAll();
            Analytics.LogEvent("first");
            Crashlytics.Log("boot");
            FirebaseServices.Init();
            Analytics.LogEvent("second");
            CollectionAssert.IsEmpty(_analytics.Calls);

            _app.Done(true, null);

            CollectionAssert.AreEqual(new[] { "first", "second" }, _analytics.Calls);
            CollectionAssert.AreEqual(new[] { "ready fatal=True", "log boot" }, _crashlytics.Calls,
                "Crashlytics is configured before the queued calls run.");
        }

        [Test]
        public void QueuedCalls_AreDropped_WhenFirebaseIsUnavailable()
        {
            RegisterAll();
            Analytics.LogEvent("first");
            FirebaseServices.Init();
            LogAssert.Expect(LogType.Error, new Regex("not available"));

            _app.Done(false, "Google Play services missing");
            Analytics.LogEvent("after");

            CollectionAssert.IsEmpty(_analytics.Calls);
            Assert.IsFalse(FirebaseServices.IsReady);
        }

        [Test]
        public void Queue_KeepsTheNewestCalls()
        {
            RegisterAll();

            for (int i = 0; i < FirebaseServices.MaxQueuedCalls + 10; i++)
            {
                Analytics.LogEvent("e" + i);
            }

            FirebaseServices.Init();
            _app.Done(true, null);

            Assert.AreEqual(FirebaseServices.MaxQueuedCalls, _analytics.Calls.Count);
            Assert.AreEqual("e10", _analytics.Calls[0]);
        }

        [Test]
        public void LogEvent_ConvertsParameterValues()
        {
            RegisterAll();
            FirebaseServices.Init();
            _app.Done(true, null);

            Analytics.LogEvent("score", new Dictionary<string, object>
            {
                { "points", 12 }, { "ratio", 0.5f }, { "won", true }, { "name", "x" }, { "nothing", null },
            });

            Assert.AreEqual("score points=12:Int64 ratio=0.5:Double won=1:Int64 name=x:String nothing=:String",
                _analytics.Calls[0]);
        }

        [TestCase("level_start", true)]
        [TestCase("Level2", true)]
        [TestCase("2level", false)]
        [TestCase("level-start", false)]
        [TestCase("firebase_custom", false)]
        [TestCase("a_name_that_is_definitely_longer_than_forty_chars", false)]
        [TestCase("", false)]
        public void NameRules_FollowFirebase(string name, bool valid)
        {
            Assert.AreEqual(valid, Analytics.CheckNameRules(name) == null);
        }

        [Test]
        public void LogEvent_WarnsAboutInvalidNames_AndTooManyParameters_ButSends()
        {
            RegisterAll();
            FirebaseServices.Init();
            _app.Done(true, null);
            var parameters = Enumerable.Range(0, Analytics.MaxParameters + 1).ToDictionary(i => "p" + i, i => (object)i);
            LogAssert.Expect(LogType.Warning, new Regex("name 'bad-name'"));
            LogAssert.Expect(LogType.Warning, new Regex("26 parameters"));

            Analytics.LogEvent("bad-name", parameters);

            Assert.AreEqual(1, _analytics.Calls.Count);
        }

        [Test]
        public void LogEvent_WithAnEmptyName_IsNotSent()
        {
            RegisterAll();
            FirebaseServices.Init();
            _app.Done(true, null);
            LogAssert.Expect(LogType.Warning, new Regex("empty"));

            Analytics.LogEvent("");

            CollectionAssert.IsEmpty(_analytics.Calls);
        }

        [Test]
        public void Crashlytics_FatalSetting_IsAppliedWhenReady()
        {
            RegisterAll();
            Crashlytics.ReportUncaughtExceptionsAsFatal = false;
            FirebaseServices.Init();
            _app.Done(true, null);

            Crashlytics.RecordException(new InvalidOperationException("caught"));
            Crashlytics.SetCustomKey("level", "3");

            CollectionAssert.AreEqual(new[] { "ready fatal=False", "exception caught", "key level=3" }, _crashlytics.Calls);
        }

        [Test]
        public void RemoteConfig_GettersUseRemoteThenDefaultsThenFallback()
        {
            RegisterAll();
            RemoteConfig.SetDefaults(new Dictionary<string, object>
            {
                { "lives", 3 }, { "speed", 1.5 }, { "event_on", false }, { "title", "Hello" },
            });
            Assert.AreEqual(3, RemoteConfig.GetInt("lives"), "Defaults work before Init.");

            FirebaseServices.Init();
            _app.Done(true, null);
            _remoteConfig.Remote["lives"] = "5";
            _remoteConfig.Remote["event_on"] = "true";

            Assert.AreEqual(5, RemoteConfig.GetInt("lives"));
            Assert.AreEqual(1.5, RemoteConfig.GetDouble("speed"));
            Assert.IsTrue(RemoteConfig.GetBool("event_on"));
            Assert.AreEqual("Hello", RemoteConfig.GetString("title"));
            Assert.AreEqual(7, RemoteConfig.GetLong("missing", 7));
            Assert.AreEqual(4, _remoteConfig.Defaults.Count, "Defaults are handed to Firebase when ready.");
        }

        [Test]
        public void RemoteConfig_UnparsableValues_UseTheFallback()
        {
            RegisterAll();
            FirebaseServices.Init();
            _app.Done(true, null);
            _remoteConfig.Remote["n"] = "abc";

            Assert.AreEqual(9, RemoteConfig.GetInt("n", 9));
            Assert.AreEqual(true, RemoteConfig.GetBool("n", true));
            Assert.AreEqual(2.5f, RemoteConfig.GetFloat("n", 2.5f));
        }

        [Test]
        public void RemoteConfig_FetchBeforeReady_IsQueued_AndRaisesUpdated()
        {
            RegisterAll();
            RemoteConfig.MinimumFetchInterval = TimeSpan.Zero;
            bool? fetched = null;
            int updates = 0;
            RemoteConfig.Updated += _ => updates++;

            RemoteConfig.Fetch(ok => fetched = ok);
            FirebaseServices.Init();
            _app.Done(true, null);
            _remoteConfig.FetchDone(true);
            _remoteConfig.FetchDone(true);

            Assert.AreEqual(true, fetched);
            Assert.AreEqual(1, updates);
            Assert.AreEqual(TimeSpan.Zero, _remoteConfig.Expiration);
        }

        [Test]
        public void RemoteConfig_Fetch_WithoutFirebase_FailsAtOnce()
        {
            bool? fetched = null;

            RemoteConfig.Fetch(ok => fetched = ok);

            Assert.AreEqual(false, fetched);
        }

        [Test]
        public void RemoteConfig_RealtimeUpdates_StartListeningWhenReady()
        {
            RegisterAll();
            RemoteConfig.RealtimeUpdates = true;
            IReadOnlyCollection<string> keys = null;
            RemoteConfig.Updated += k => keys = k;
            FirebaseServices.Init();
            _app.Done(true, null);

            _remoteConfig.OnUpdate(new[] { "lives" });

            CollectionAssert.AreEqual(new[] { "lives" }, keys);
        }

        [Test]
        public void DefineSync_Merge_KeepsOtherDefines()
        {
            List<string> merged = FirebaseDefineSync.Merge(
                new[] { "MY_DEFINE", "KINATRAA_FIREBASE_CRASHLYTICS", "KINATRAA_FIREBASE_APP" },
                new[] { "KINATRAA_FIREBASE_APP", "KINATRAA_FIREBASE_ANALYTICS" });

            CollectionAssert.AreEqual(new[] { "MY_DEFINE", "KINATRAA_FIREBASE_APP", "KINATRAA_FIREBASE_ANALYTICS" }, merged);
        }

        [Test]
        public void DefineSync_Merge_KeepsTheOrderOfDefinesAlreadySet()
        {
            string[] current = { "KINATRAA_FIREBASE_APP", "KINATRAA_ADMOB", "KINATRAA_FIREBASE_ANALYTICS", "KINATRAA_APPLOVINMAX" };
            CollectionAssert.AreEqual(current, FirebaseDefineSync.Merge(current, new[] { "KINATRAA_FIREBASE_APP", "KINATRAA_FIREBASE_ANALYTICS" }));
        }

        [Test]
        public void ResetStatics_ClearsEverything()
        {
            RegisterAll();
            RemoteConfig.SetDefaults(new Dictionary<string, object> { { "a", 1 } });
            FirebaseServices.Init();
            _app.Done(true, null);

            FirebaseServices.ResetStatics();

            Assert.IsFalse(FirebaseServices.IsReady);
            Assert.IsFalse(FirebaseServices.IsSdkInstalled);
            Assert.AreEqual(0, RemoteConfig.GetInt("a"));
        }
    }
}
