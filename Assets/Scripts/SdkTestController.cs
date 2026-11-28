using System;
using System.Collections.Generic;
using kinatraa.AdMob;
using kinatraa.AppLovinMax;
using kinatraa.Firebase;
using kinatraa.InAppPurchase;
using UnityEngine;
using UnityEngine.Diagnostics;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using AdMobBannerPosition = kinatraa.AdMob.BannerPosition;
using MaxBannerPosition = kinatraa.AppLovinMax.BannerPosition;
using ProductType = UnityEngine.Purchasing.ProductType;

/// <summary>
/// One screen with a test button for every SDK feature: Firebase (Analytics, Crashlytics, Remote Config), Unity IAP,
/// Google AdMob and AppLovin MAX. Every result is written to the on-screen log and the device log ("[Demo]").
///
/// Sandboxes: AdMob uses Google's test ad units, IAP uses Unity's fake store in the Editor, MAX shows AppLovin's
/// placeholder ads in the Editor. On a device, MAX starts only once its ad unit ids are set below and the SDK key is
/// set in AppLovin > Integration Manager.
/// </summary>
public sealed class SdkTestController : MonoBehaviour
{
    private const string Coins = "coins_100";
    private const string RemoveAds = "remove_ads";
    private const string WelcomeKey = "welcome_message";
    private const string CoinsPref = "demo_coins";
    private const int LogLines = 18;

    [Header("AppLovin MAX (from the MAX dashboard; leave empty without an AppLovin account)")]
    [SerializeField] private string _maxInterstitial = "";
    [SerializeField] private string _maxRewarded = "";
    [SerializeField] private string _maxAppOpen = "";
    [SerializeField] private string _maxBanner = "";
    [Tooltip("Your phone's advertising ID (GAID), to receive MAX test ads. Optional.")]
    [SerializeField] private string _maxTestDeviceGaid = "";

    private readonly List<string> _log = new List<string>();
    private Font _font;
    private Text _logText;
    private Text _firebaseStatus;
    private Text _iapStatus;
    private Text _adMobStatus;
    private Text _maxStatus;
    private Text _adMobBannerLabel;
    private Text _maxBannerLabel;
    private Text _coinsLabel;
    private Text _removeAdsLabel;
    private bool _maxStarted;
    private string _maxNote = "";
    private float _nextStatus;

    private int CoinBalance
    {
        get => PlayerPrefs.GetInt(CoinsPref, 0);
        set { PlayerPrefs.SetInt(CoinsPref, value); PlayerPrefs.Save(); }
    }

    private void Awake()
    {
        BuildUi();
        Log($"Demo started on {Application.platform}, Unity {Application.unityVersion}.");
        StartFirebase();
        StartIap();
        StartAdMob();
        StartMax();
    }

    private void OnDestroy()
    {
        Store.Purchased -= OnPurchased;
        AdMobAds.AdStarted -= OnAdMobStarted;
        AdMobAds.AdEnded -= OnAdMobEnded;
        AdMobAds.RevenuePaid -= OnAdMobRevenue;
        MaxAds.AdStarted -= OnMaxStarted;
        MaxAds.AdEnded -= OnMaxEnded;
        MaxAds.RevenuePaid -= OnMaxRevenue;
        RemoteConfig.Updated -= OnRemoteConfigUpdated;
    }

    private void Update()
    {
        if (Time.unscaledTime < _nextStatus)
        {
            return;
        }

        _nextStatus = Time.unscaledTime + 0.5f;
        _firebaseStatus.text = $"SDK: {Yes(FirebaseServices.IsSdkInstalled)}   Ready: {Yes(FirebaseServices.IsReady)}\n" +
                               $"{WelcomeKey} = \"{RemoteConfig.GetString(WelcomeKey)}\"";
        _iapStatus.text = $"Store ready: {Yes(Store.IsInitialized)}   Coins: {CoinBalance}   Remove Ads owned: {Yes(Store.IsOwned(RemoveAds))}";
        _coinsLabel.text = $"Buy 100 coins {Store.GetPrice(Coins)}";
        _removeAdsLabel.text = $"Buy Remove Ads {Store.GetPrice(RemoveAds)}";
        _adMobStatus.text = $"Ready  interstitial: {Yes(AdMobAds.IsInterstitialReady)}  rewarded: {Yes(AdMobAds.IsRewardedReady)}  " +
                            $"app open: {Yes(AdMobAds.IsAppOpenReady)}  banner: {Yes(AdMobAds.IsBannerShown)}";
        _adMobBannerLabel.text = AdMobAds.IsBannerShown ? "Hide banner" : "Show banner";
        _maxStatus.text = _maxStarted
            ? $"Ready  interstitial: {Yes(MaxAds.IsInterstitialReady)}  rewarded: {Yes(MaxAds.IsRewardedReady)}  " +
              $"app open: {Yes(MaxAds.IsAppOpenReady)}  banner: {Yes(MaxAds.IsBannerShown)}{_maxNote}"
            : "Not started: set the MAX ad unit ids on 'SDK Test' and the SDK key in AppLovin > Integration Manager.";
        _maxBannerLabel.text = MaxAds.IsBannerShown ? "Hide banner" : "Show banner";
    }

    // ---------------------------------------------------------------- Firebase

    private void StartFirebase()
    {
        // Answers before Firebase is ready and when the key is missing in the console.
        RemoteConfig.SetDefaults(new Dictionary<string, object> { { WelcomeKey, "Hello from the in-app default" } });
        RemoteConfig.Updated += OnRemoteConfigUpdated;
        FirebaseServices.Init(ready =>
        {
            Log(ready ? "Firebase ready." : "Firebase unavailable: check google-services.json and Google Play services.");
            Analytics.LogEvent("demo_opened");
        });
    }

    private void FirebaseLogEvent()
    {
        Analytics.LogEvent("demo_button", new Dictionary<string, object> { { "sdk", "firebase" }, { "clicks", 1 } });
        Log("Analytics: logged 'demo_button' (sdk=firebase, clicks=1). See it in Firebase > Analytics > DebugView.");
    }

    private void FirebaseUserProperty()
    {
        Analytics.SetUserProperty("tester_type", "sdk_reviewer");
        Log("Analytics: user property tester_type = sdk_reviewer.");
    }

    private void CrashlyticsNonFatal()
    {
        Crashlytics.Log("Non-fatal test button pressed");
        Crashlytics.SetCustomKey("demo_screen", "sdk_test");
        Crashlytics.RecordException(new InvalidOperationException("Test non-fatal exception from the SDK demo"));
        Log("Crashlytics: non-fatal exception recorded. It is sent with the next app start.");
    }

    private void CrashlyticsCrash()
    {
        Log("Crashlytics: forcing a native crash. Open the app again to send the report.");
        Crashlytics.Log("Native crash test button pressed");
        Utils.ForceCrash(ForcedCrashCategory.AccessViolation);
    }

    private void RemoteConfigFetch()
    {
        // Firebase recommends a low interval while developing; the default (12 hours) applies otherwise.
        RemoteConfig.MinimumFetchInterval = TimeSpan.Zero;
        Log("Remote Config: fetching...");
        RemoteConfig.Fetch(ok => Log(ok
            ? $"Remote Config: fetched and activated. {WelcomeKey} = \"{RemoteConfig.GetString(WelcomeKey)}\""
            : "Remote Config: fetch failed (offline, or Firebase not ready)."));
    }

    private void OnRemoteConfigUpdated(IReadOnlyCollection<string> keys)
    {
        Log("Remote Config updated" + (keys.Count > 0 ? ": " + string.Join(", ", keys) : "."));
    }

    // ---------------------------------------------------------------- In-App Purchase

    private void StartIap()
    {
        // Grant here: the purchase is confirmed to the store only after this handler returns.
        Store.Purchased += OnPurchased;
        Store.Init(new[]
        {
            new StoreProduct(Coins, ProductType.Consumable),
            new StoreProduct(RemoveAds, ProductType.NonConsumable),
        }, ready => Log(ready
            ? $"IAP ready: {Coins} {Store.GetPrice(Coins)}, {RemoveAds} {Store.GetPrice(RemoveAds)}."
            : "IAP unavailable: on a device the products must exist in Google Play Console (Internal testing)."));
    }

    private void OnPurchased(StorePurchase purchase)
    {
        if (purchase.ProductId == Coins)
        {
            CoinBalance += 100;
        }

        Log($"IAP: granted {purchase.ProductId} (transaction {purchase.TransactionId}).");
    }

    private void Buy(string productId)
    {
        Log($"IAP: buying {productId}...");
        Store.Buy(productId, result => Log($"IAP: {productId} -> {result}."));
    }

    private void Restore()
    {
        // Restore is the App Store's button. Google Play (and the Editor's fake store) return owned items by
        // themselves when the store connects, so Remove Ads is already owned there after a reinstall.
        Store.Restore(ok => Log(ok
            ? $"IAP: restore finished. Remove Ads owned: {Yes(Store.IsOwned(RemoveAds))}."
            : $"IAP: this store has no restore step; owned items came back at startup. Remove Ads owned: {Yes(Store.IsOwned(RemoveAds))}."));
    }

    // ---------------------------------------------------------------- AdMob

    private void StartAdMob()
    {
        // Google's test ad units, so no account is needed and no real impression is counted.
        AdMobConfig config = AdMobConfig.TestAds;
        config.ShowAppOpenOnForeground = false;
        AdMobAds.AdStarted += OnAdMobStarted;
        AdMobAds.AdEnded += OnAdMobEnded;
        AdMobAds.RevenuePaid += OnAdMobRevenue;
        AdMobAds.Init(config, () => Log("AdMob ready (Google test ads)."));
    }

    private void OnAdMobStarted() { PauseForAd(); Log("AdMob: ad opened."); }

    private void OnAdMobEnded() { ResumeAfterAd(); Log("AdMob: ad closed."); }

    private void OnAdMobRevenue(AdRevenue revenue) =>
        Log($"AdMob: paid event {revenue.Value} {revenue.CurrencyCode} ({revenue.Precision}).");

    private void AdMobBanner()
    {
        if (AdMobAds.IsBannerShown)
        {
            AdMobAds.HideBanner();
            Log("AdMob: banner hidden.");
        }
        else
        {
            AdMobAds.ShowBanner(AdMobBannerPosition.Bottom);
            Log("AdMob: showing the banner at the bottom.");
        }
    }

    // ---------------------------------------------------------------- AppLovin MAX

    private void StartMax()
    {
        MaxAdUnits units = new MaxAdUnits { Interstitial = _maxInterstitial, Rewarded = _maxRewarded, AppOpen = _maxAppOpen, Banner = _maxBanner };
        bool configured = !string.IsNullOrEmpty(_maxInterstitial) || !string.IsNullOrEmpty(_maxRewarded) ||
                          !string.IsNullOrEmpty(_maxAppOpen) || !string.IsNullOrEmpty(_maxBanner);
        if (!configured && !Application.isEditor)
        {
            Log("MAX: not started. It needs an AppLovin SDK key and ad unit ids.");
            return;
        }

        if (!configured)
        {
            // The MAX plugin shows its own placeholder ads in the Editor for any ad unit id.
            units = new MaxAdUnits { Interstitial = "editor-interstitial", Rewarded = "editor-rewarded", AppOpen = "editor-app-open", Banner = "editor-banner" };
            _maxNote = "\n(Editor: AppLovin's placeholder ads)";
        }

        if (!string.IsNullOrEmpty(_maxTestDeviceGaid))
        {
            // AppLovin: set test devices before the SDK initializes.
            MaxSdk.SetTestDeviceAdvertisingIdentifiers(new[] { _maxTestDeviceGaid });
        }

        MaxAds.AdStarted += OnMaxStarted;
        MaxAds.AdEnded += OnMaxEnded;
        MaxAds.RevenuePaid += OnMaxRevenue;
        MaxAds.Init(new MaxConfig { Android = units, IOS = units, ShowAppOpenOnForeground = false },
            () => Log(configured ? "MAX ready." : "MAX ready (Editor placeholder ads)."));
        _maxStarted = true;
    }

    private void OnMaxStarted() { PauseForAd(); Log("MAX: ad opened."); }

    private void OnMaxEnded() { ResumeAfterAd(); Log("MAX: ad closed."); }

    private void OnMaxRevenue(MaxAdRevenue revenue) =>
        Log($"MAX: revenue {revenue.Revenue} from {revenue.NetworkName} ({revenue.Format}).");

    private void MaxBanner()
    {
        if (!_maxStarted)
        {
            Log("MAX: not started.");
        }
        else if (MaxAds.IsBannerShown)
        {
            MaxAds.HideBanner();
            Log("MAX: banner hidden.");
        }
        else
        {
            MaxAds.ShowBanner(MaxBannerPosition.Top);
            Log("MAX: showing the banner at the top.");
        }
    }

    private void MaxMediationDebugger()
    {
        if (!_maxStarted || !MaxSdk.IsInitialized())
        {
            Log("MAX: the Mediation Debugger opens once MAX is initialized.");
            return;
        }

        MaxSdk.ShowMediationDebugger();
        Log("MAX: Mediation Debugger opened (Completed Integrations > a network > Test Ad > Enable, then restart).");
    }

    // ---------------------------------------------------------------- Shared

    private void ShowFullScreen(string sdk, string format, Action<Action<bool>> show)
    {
        Log($"{sdk}: showing {format}...");
        show(ok => Log(format == "rewarded"
            ? $"{sdk}: rewarded {(ok ? "-> reward granted (+10 coins)." : "-> no reward (closed early or not ready).")}"
            : $"{sdk}: {format} {(ok ? "shown and closed." : "not ready yet. Try again in a moment.")}"));
    }

    private void Rewarded(string sdk, Action<Action<bool>> show)
    {
        ShowFullScreen(sdk, "rewarded", done => show(rewarded =>
        {
            if (rewarded)
            {
                CoinBalance += 10;
            }

            done(rewarded);
        }));
    }

    private static void PauseForAd()
    {
        Time.timeScale = 0f;
        AudioListener.volume = 0f;
    }

    private static void ResumeAfterAd()
    {
        Time.timeScale = 1f;
        AudioListener.volume = 1f;
    }

    private void Log(string message)
    {
        Debug.Log("[Demo] " + message);
        _log.Insert(0, DateTime.Now.ToString("HH:mm:ss") + "  " + message);
        if (_log.Count > LogLines)
        {
            _log.RemoveAt(_log.Count - 1);
        }

        if (_logText != null)
        {
            _logText.text = string.Join("\n", _log);
        }
    }

    private static string Yes(bool value) => value ? "yes" : "no";

    // ---------------------------------------------------------------- UI

    private void BuildUi()
    {
        _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (FindAnyObjectByType<EventSystem>() == null)
        {
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        }

        GameObject canvasObject = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);
        // Portrait phones differ in height, not width: scale by width so both button columns always fit.
        scaler.matchWidthOrHeight = 0f;

        RectTransform background = NewRect("Background", canvasObject.transform);
        Stretch(background, Vector2.zero, Vector2.one);
        background.gameObject.AddComponent<Image>().color = new Color(0.09f, 0.1f, 0.12f);

        // Room for the MAX banner at the top and the AdMob banner at the bottom.
        RectTransform safe = NewRect("Content", background);
        Stretch(safe, Vector2.zero, Vector2.one);
        safe.offsetMin = new Vector2(24, 190);
        safe.offsetMax = new Vector2(-24, -190);

        RectTransform buttons = BuildScroll(safe, new Vector2(0, 0.34f), Vector2.one);
        Label(buttons, "SDK Integration Demo", 52, FontStyle.Bold, 80);
        Label(buttons, $"{Application.identifier}  v{Application.version}", 26, FontStyle.Normal, 40);

        Transform grid = Section(buttons, "Firebase (Analytics, Crashlytics, Remote Config)", out _firebaseStatus);
        AddButton(grid, "Analytics: log event", FirebaseLogEvent);
        AddButton(grid, "Analytics: user property", FirebaseUserProperty);
        AddButton(grid, "Crashlytics: non-fatal", CrashlyticsNonFatal);
        AddButton(grid, "Crashlytics: crash app", CrashlyticsCrash);
        AddButton(grid, "Remote Config: fetch", RemoteConfigFetch);

        grid = Section(buttons, "In-App Purchase (Unity IAP)", out _iapStatus);
        _coinsLabel = AddButton(grid, "Buy 100 coins", () => Buy(Coins));
        _removeAdsLabel = AddButton(grid, "Buy Remove Ads", () => Buy(RemoveAds));
        AddButton(grid, "Restore purchases", Restore);

        grid = Section(buttons, "Google AdMob (test ads)", out _adMobStatus);
        AddButton(grid, "Interstitial", () => ShowFullScreen("AdMob", "interstitial", AdMobAds.ShowInterstitial));
        AddButton(grid, "Rewarded (+10 coins)", () => Rewarded("AdMob", AdMobAds.ShowRewarded));
        AddButton(grid, "App open", () => ShowFullScreen("AdMob", "app open", AdMobAds.ShowAppOpen));
        _adMobBannerLabel = AddButton(grid, "Show banner", AdMobBanner);

        grid = Section(buttons, "AppLovin MAX", out _maxStatus);
        AddButton(grid, "Interstitial", () => ShowFullScreen("MAX", "interstitial", MaxAds.ShowInterstitial));
        AddButton(grid, "Rewarded (+10 coins)", () => Rewarded("MAX", MaxAds.ShowRewarded));
        AddButton(grid, "App open", () => ShowFullScreen("MAX", "app open", MaxAds.ShowAppOpen));
        _maxBannerLabel = AddButton(grid, "Show banner", MaxBanner);
        AddButton(grid, "Mediation Debugger", MaxMediationDebugger);

        RectTransform logPanel = NewRect("Log", safe);
        Stretch(logPanel, Vector2.zero, new Vector2(1, 0.33f));
        logPanel.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.55f);
        _logText = NewText(logPanel, "", 24, FontStyle.Normal, TextAnchor.UpperLeft);
        Stretch(_logText.rectTransform, Vector2.zero, Vector2.one);
        _logText.rectTransform.offsetMin = new Vector2(16, 12);
        _logText.rectTransform.offsetMax = new Vector2(-16, -12);
        _logText.verticalOverflow = VerticalWrapMode.Truncate;
    }

    private RectTransform BuildScroll(RectTransform parent, Vector2 anchorMin, Vector2 anchorMax)
    {
        RectTransform view = NewRect("Buttons", parent);
        Stretch(view, anchorMin, anchorMax);
        view.gameObject.AddComponent<Image>().color = new Color(1, 1, 1, 0.02f);
        view.gameObject.AddComponent<RectMask2D>();
        ScrollRect scroll = view.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.scrollSensitivity = 40;

        RectTransform content = NewRect("List", view);
        content.anchorMin = new Vector2(0, 1);
        content.anchorMax = new Vector2(1, 1);
        content.pivot = new Vector2(0.5f, 1);
        content.offsetMin = Vector2.zero;
        content.offsetMax = Vector2.zero;
        VerticalLayoutGroup layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 14;
        layout.padding = new RectOffset(8, 8, 8, 24);
        layout.childControlHeight = true;
        layout.childControlWidth = true;
        layout.childForceExpandHeight = false;
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll.viewport = view;
        scroll.content = content;
        return content;
    }

    private Transform Section(Transform parent, string title, out Text status)
    {
        Label(parent, title, 36, FontStyle.Bold, 56).color = new Color(1f, 0.78f, 0.3f);
        status = Label(parent, "", 26, FontStyle.Normal, 76);
        status.color = new Color(0.75f, 0.8f, 0.85f);

        RectTransform grid = NewRect(title, parent);
        GridLayoutGroup layout = grid.gameObject.AddComponent<GridLayoutGroup>();
        layout.cellSize = new Vector2(500, 108);
        layout.spacing = new Vector2(16, 14);
        layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        layout.constraintCount = 2;
        return grid;
    }

    private Text AddButton(Transform parent, string label, Action onClick)
    {
        RectTransform rect = NewRect(label, parent);
        rect.gameObject.AddComponent<Image>().color = new Color(0.2f, 0.42f, 0.85f);
        Button button = rect.gameObject.AddComponent<Button>();
        button.onClick.AddListener(() => onClick());
        Text text = NewText(rect, label, 30, FontStyle.Bold, TextAnchor.MiddleCenter);
        Stretch(text.rectTransform, Vector2.zero, Vector2.one);
        return text;
    }

    private Text Label(Transform parent, string text, int size, FontStyle style, float height)
    {
        Text label = NewText(parent, text, size, style, TextAnchor.MiddleLeft);
        label.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
        return label;
    }

    private Text NewText(Transform parent, string value, int size, FontStyle style, TextAnchor anchor)
    {
        Text text = NewRect("Text", parent).gameObject.AddComponent<Text>();
        text.font = _font;
        text.text = value;
        text.fontSize = size;
        text.fontStyle = style;
        text.alignment = anchor;
        text.color = Color.white;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        return text;
    }

    private static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    private static void Stretch(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax)
    {
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
