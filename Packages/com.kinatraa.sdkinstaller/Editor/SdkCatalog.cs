using System.Collections.Generic;

namespace kinatraa.SdkInstaller.Editor
{
    /// <summary>Where a third-party package comes from. Each source is the one its vendor documents.</summary>
    internal enum SdkSource
    {
        /// <summary>Unity's own registry (no scoped registry needed).</summary>
        Unity,
        /// <summary>OpenUPM, as Google documents for Google Mobile Ads and as the AppLovin plugin uses for EDM4U.</summary>
        OpenUpm,
        /// <summary>AppLovin's registry, as the AppLovin plugin's own "Migrate to UPM" step sets it up.</summary>
        AppLovin,
        /// <summary>A tarball from Google's archive (dl.google.com), saved in the project and referenced with file:.</summary>
        GoogleTarball,
    }

    /// <summary>A third-party UPM package a kinatraa package needs.</summary>
    internal sealed class SdkPackage
    {
        public string Name;
        public string Display;
        public string Version;
        public SdkSource Source;
        /// <summary>SHA-256 of the tarball (GoogleTarball only), checked after every download.</summary>
        public string Sha256;
    }

    /// <summary>Project configuration a kinatraa package needs besides packages.</summary>
    internal enum ConfigCheck
    {
        FirebaseConfigFiles,
        GradleTemplates,
        AndroidMinSdk24,
        AdMobAppIds,
        MaxSdkKey,
        MaxJetifier,
    }

    /// <summary>What each supported kinatraa package needs, taken from its README and the SDK versions it was tested
    /// with.</summary>
    internal sealed class KinatraaPackage
    {
        public string Name;
        public string Display;
        public SdkPackage[] Sdks;
        public ConfigCheck[] Checks;
    }

    internal static class SdkCatalog
    {
        public const string OpenUpmUrl = "https://package.openupm.com";
        public const string OpenUpmName = "package.openupm.com";
        public const string AppLovinUrl = "https://unity.packages.applovin.com/";
        public const string AppLovinName = "AppLovin MAX Unity";
        /// <summary>The scopes the AppLovin plugin registers for its registry.</summary>
        public static readonly string[] AppLovinScopes = { "com.applovin.mediation.ads", "com.applovin.mediation.adapters", "com.applovin.mediation.dsp" };

        /// <summary>Project-relative folder for downloaded tarballs. Commit it, so teammates resolve the same files.</summary>
        public const string TarballFolder = "KinatraaSDKs";

        public const string Edm4u = "com.google.external-dependency-manager";
        public const string UnityEdm = "com.unity.external-dependency-manager";
        public const string Ugui = "com.unity.ugui";

        private const string FirebaseVersion = "14.2.0";

        public static readonly SdkPackage FirebaseApp = Tarball("com.google.firebase.app", "Firebase App", "94b713e94514e3ef1c17143be64009ed9e8c7c9221b4c6078b33e7a3c381372b");
        public static readonly SdkPackage FirebaseAnalytics = Tarball("com.google.firebase.analytics", "Firebase Analytics", "8ed0720f18de9413e8c36dffbec9f57da3d253c55e884a80e83456e8d351e4f2");
        public static readonly SdkPackage FirebaseCrashlytics = Tarball("com.google.firebase.crashlytics", "Firebase Crashlytics", "318d728d7c57cfdfc7eb5318dd3f87fd197df2a21d2aa1cbd0130f5a092a2cf0");
        public static readonly SdkPackage FirebaseRemoteConfig = Tarball("com.google.firebase.remote-config", "Firebase Remote Config", "a460b65f203fe02c77a498ee2675e22ab1647b5e5f0a91a9ded6d80ace929fcf");

        /// <summary>Firebase 14.2.0 depends on EDM4U 1.2.190 and the MAX plugin 8.7.0 on 1.2.182, so 1.2.190 serves
        /// both.</summary>
        public static readonly SdkPackage ExternalDependencyManager = new SdkPackage
        {
            Name = Edm4u, Display = "External Dependency Manager for Unity (EDM4U)", Version = "1.2.190", Source = SdkSource.OpenUpm,
        };

        /// <summary>Unity IAP 5.6.0 on Unity 6, 5.5.0 on Unity 2022.3 (the versions the kinatraa package was tested
        /// with).</summary>
        public static SdkPackage UnityIap(bool unity6) => new SdkPackage
        {
            Name = "com.unity.purchasing", Display = "Unity IAP", Version = unity6 ? "5.6.0" : "5.5.0", Source = SdkSource.Unity,
        };

        public static readonly SdkPackage GoogleMobileAds = new SdkPackage
        {
            Name = "com.google.ads.mobile", Display = "Google Mobile Ads", Version = "11.7.0", Source = SdkSource.OpenUpm,
        };

        public static readonly SdkPackage AppLovinMax = new SdkPackage
        {
            Name = "com.applovin.mediation.ads", Display = "AppLovin MAX", Version = "8.7.0", Source = SdkSource.AppLovin,
        };

        /// <summary>uGUI is a built-in package whose version follows the Editor: 2.0.0 on Unity 6, 1.0.0 on 2022.3.</summary>
        public static SdkPackage UguiPackage(bool unity6) => new SdkPackage
        {
            Name = Ugui, Display = "Unity UI (uGUI)", Version = unity6 ? "2.0.0" : "1.0.0", Source = SdkSource.Unity,
        };

        public static IReadOnlyList<KinatraaPackage> Packages(bool unity6) => new[]
        {
            new KinatraaPackage
            {
                Name = "com.kinatraa.firebase", Display = "kinatraa Firebase",
                Sdks = new[] { FirebaseApp, FirebaseAnalytics, FirebaseCrashlytics, FirebaseRemoteConfig },
                Checks = new[] { ConfigCheck.FirebaseConfigFiles, ConfigCheck.GradleTemplates, ConfigCheck.AndroidMinSdk24 },
            },
            new KinatraaPackage
            {
                Name = "com.kinatraa.inapppurchase", Display = "kinatraa In-App Purchase",
                Sdks = new[] { UnityIap(unity6) },
                Checks = new ConfigCheck[0],
            },
            new KinatraaPackage
            {
                Name = "com.kinatraa.admob", Display = "kinatraa AdMob",
                Sdks = new[] { GoogleMobileAds, UguiPackage(unity6) },
                Checks = new[] { ConfigCheck.AdMobAppIds, ConfigCheck.GradleTemplates, ConfigCheck.AndroidMinSdk24 },
            },
            new KinatraaPackage
            {
                Name = "com.kinatraa.applovinmax", Display = "kinatraa AppLovin MAX",
                Sdks = new[] { AppLovinMax, UguiPackage(unity6) },
                Checks = new[] { ConfigCheck.MaxSdkKey, ConfigCheck.GradleTemplates, ConfigCheck.MaxJetifier },
            },
        };

        /// <summary>The kinatraa packages whose SDKs depend on EDM4U.</summary>
        public static bool NeedsEdm4u(string kinatraaPackage) =>
            kinatraaPackage == "com.kinatraa.firebase" || kinatraaPackage == "com.kinatraa.applovinmax";

        /// <summary>The tarball's URL in Google's archive.</summary>
        public static string TarballUrl(SdkPackage sdk) =>
            $"https://dl.google.com/games/registry/unity/{sdk.Name}/{sdk.Name}-{sdk.Version}.tgz";

        public static string TarballFile(SdkPackage sdk) => $"{sdk.Name}-{sdk.Version}.tgz";

        private static SdkPackage Tarball(string name, string display, string sha256) => new SdkPackage
        {
            Name = name, Display = display, Version = FirebaseVersion, Source = SdkSource.GoogleTarball, Sha256 = sha256,
        };
    }
}
