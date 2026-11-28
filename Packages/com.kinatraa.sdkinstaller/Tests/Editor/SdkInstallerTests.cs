using System.Collections.Generic;
using System.Linq;
using kinatraa.SdkInstaller.Editor;
using NUnit.Framework;

namespace kinatraa.SdkInstaller.Tests
{
    public sealed class SdkInstallerTests
    {
        private static ProjectState Project(bool unity6, params string[] packages)
        {
            ProjectState state = new ProjectState
            {
                Unity6 = unity6,
                Manifest = (JsonObject)Json.Parse("{ \"dependencies\": { \"com.unity.modules.ui\": \"1.0.0\" } }"),
                AndroidSupported = true,
                GradleTemplateSourceFound = true,
                MissingGradleTemplates = new List<string>(ProjectScanner.GradleTemplates),
            };
            foreach (string package in packages)
            {
                string[] parts = package.Split('@');
                Resolve(state, parts[0], parts.Length > 1 ? parts[1] : "0.1.0");
            }

            return state;
        }

        private static void Resolve(ProjectState state, string name, string version, string source = "registry") =>
            state.Resolved[name] = new InstalledPackage { Name = name, Version = version, Source = source };

        /// <summary>What the Package Manager would resolve after the manifest changes.</summary>
        private static void ResolveInstalls(ProjectState state, Report report)
        {
            foreach (SdkPackage sdk in report.Installs)
            {
                Resolve(state, sdk.Name, sdk.Version, sdk.Source == SdkSource.GoogleTarball ? "localtarball" : "registry");
            }
        }

        private static ReportRow Row(Report report, string item) => report.AllRows.First(r => r.Item.Contains(item));

        private static string[] Scopes(JsonObject manifest, string url) =>
            ((List<object>)manifest["scopedRegistries"]).Cast<JsonObject>().Single(r => (string)r["url"] == url)
            .Array("scopes").Cast<string>().ToArray();

        [Test]
        public void Json_RoundTripsAManifestUnchanged()
        {
            const string text = "{\n  \"dependencies\": {\n    \"a\": \"1.0.0\",\n    \"b\": \"file:../x.tgz\"\n  },\n  \"scopedRegistries\": [\n    {\n      \"name\": \"r\",\n      \"url\": \"https://x\",\n      \"scopes\": [\n        \"com.x\"\n      ]\n    }\n  ],\n  \"enableLockFile\": true,\n  \"n\": 1.50,\n  \"e\": \"q\\\"\\\\\\n\",\n  \"empty\": []\n}\n";
            Assert.AreEqual(text, Json.Write(Json.Parse(text)));
        }

        [Test]
        public void Firebase_InCleanProject_InstallsTarballsAndEdm4uFromOpenUpm()
        {
            ProjectState state = Project(true, "com.kinatraa.firebase");
            Report report = SdkPlanner.Check(state);

            CollectionAssert.AreEquivalent(
                new[] { "com.google.firebase.app", "com.google.firebase.analytics", "com.google.firebase.crashlytics", "com.google.firebase.remote-config", SdkCatalog.Edm4u },
                report.Installs.Select(s => s.Name));

            Assert.IsTrue(SdkPlanner.Apply(report, state.Manifest));
            JsonObject deps = state.Manifest.Object("dependencies");
            Assert.AreEqual("file:../KinatraaSDKs/com.google.firebase.app-14.2.0.tgz", deps["com.google.firebase.app"]);
            Assert.AreEqual("1.2.190", deps[SdkCatalog.Edm4u]);
            CollectionAssert.AreEqual(new[] { SdkCatalog.Edm4u }, Scopes(state.Manifest, SdkCatalog.OpenUpmUrl));
            Assert.AreEqual("1.0.0", deps["com.unity.modules.ui"], "Other entries are kept.");
        }

        [Test]
        public void Install_IsIdempotent()
        {
            ProjectState state = Project(true, "com.kinatraa.firebase", "com.kinatraa.admob", "com.kinatraa.applovinmax", "com.kinatraa.inapppurchase", "com.unity.purchasing@5.5.0");
            Report first = SdkPlanner.Check(state);
            Assert.IsTrue(SdkPlanner.Apply(first, state.Manifest));
            string written = Json.Write(state.Manifest);

            // Applying the same report again changes nothing.
            Assert.IsFalse(SdkPlanner.Apply(first, state.Manifest));

            ResolveInstalls(state, first);
            Report second = SdkPlanner.Check(state);
            Assert.AreEqual(0, second.Installs.Count, string.Join(", ", second.Installs.Select(s => s.Name)));
            Assert.IsFalse(SdkPlanner.Apply(second, state.Manifest));
            Assert.AreEqual(written, Json.Write(state.Manifest));
        }

        [Test]
        public void AllPackages_ShareOneOpenUpmRegistryAndOneEdm4u()
        {
            ProjectState state = Project(true, "com.kinatraa.firebase", "com.kinatraa.admob", "com.kinatraa.applovinmax");
            Report report = SdkPlanner.Check(state);
            SdkPlanner.Apply(report, state.Manifest);

            Assert.AreEqual(1, report.Installs.Count(s => s.Name == SdkCatalog.Edm4u));
            Assert.AreEqual(1, report.Installs.Count(s => s.Name == SdkCatalog.Ugui), "uGUI once for AdMob and MAX.");
            CollectionAssert.AreEquivalent(new[] { SdkCatalog.Edm4u, "com.google.ads.mobile" }, Scopes(state.Manifest, SdkCatalog.OpenUpmUrl));
            CollectionAssert.AreEquivalent(SdkCatalog.AppLovinScopes, Scopes(state.Manifest, SdkCatalog.AppLovinUrl));
            Assert.AreEqual(2, ((List<object>)state.Manifest["scopedRegistries"]).Count);
            Assert.AreEqual("8.7.0", state.Manifest.Object("dependencies")["com.applovin.mediation.ads"]);
            Assert.AreEqual(RowStatus.Info, Row(report, "Dependency managers").Status, "Unity EDM next to EDM4U is reported.");
        }

        [Test]
        public void ExistingRegistry_GetsTheScopeAddedOrIsReused()
        {
            ProjectState state = Project(true, "com.kinatraa.admob", "com.unity.ugui@2.0.0");
            state.Manifest["scopedRegistries"] = Json.Parse("[{ \"name\": \"OpenUPM\", \"url\": \"https://package.openupm.com/\", \"scopes\": [\"com.example\"] }]");
            SdkPlanner.Apply(SdkPlanner.Check(state), state.Manifest);
            CollectionAssert.AreEqual(new[] { "com.example", "com.google.ads.mobile" },
                ((List<object>)state.Manifest["scopedRegistries"]).Cast<JsonObject>().Single().Array("scopes"));

            ProjectState covered = Project(true, "com.kinatraa.admob", "com.unity.ugui@2.0.0");
            covered.Manifest["scopedRegistries"] = Json.Parse("[{ \"name\": \"google\", \"url\": \"https://package.openupm.com\", \"scopes\": [\"com.google\"] }]");
            SdkPlanner.Apply(SdkPlanner.Check(covered), covered.Manifest);
            CollectionAssert.AreEqual(new[] { "com.google" },
                ((List<object>)covered.Manifest["scopedRegistries"]).Cast<JsonObject>().Single().Array("scopes"), "Google's documented com.google scope already covers it.");
        }

        [Test]
        public void Iap_VersionFollowsTheEditor()
        {
            ProjectState unity6 = Project(true, "com.kinatraa.inapppurchase", "com.unity.purchasing@5.5.0");
            Report report6 = SdkPlanner.Check(unity6);
            Assert.AreEqual(RowStatus.Outdated, Row(report6, "Unity IAP").Status);
            Assert.AreEqual("5.6.0", report6.Installs.Single().Version);

            ProjectState unity2022 = Project(false, "com.kinatraa.inapppurchase", "com.unity.purchasing@5.5.0");
            Report report2022 = SdkPlanner.Check(unity2022);
            Assert.AreEqual(RowStatus.Ok, Row(report2022, "Unity IAP").Status);
            Assert.AreEqual(0, report2022.Installs.Count);
        }

        [Test]
        public void CompatibleVersions_AreReused_NewerMajorsAreLeftAlone()
        {
            ProjectState state = Project(true, "com.kinatraa.admob", "com.google.ads.mobile@11.9.0", "com.unity.ugui@2.0.0");
            Report report = SdkPlanner.Check(state);
            Assert.AreEqual(RowStatus.Ok, Row(report, "Google Mobile Ads").Status);
            Assert.AreEqual(0, report.Installs.Count);

            ProjectState newer = Project(true, "com.kinatraa.admob", "com.google.ads.mobile@12.0.0", "com.unity.ugui@2.0.0");
            Report newerReport = SdkPlanner.Check(newer);
            Assert.AreEqual(RowStatus.Conflict, Row(newerReport, "Google Mobile Ads").Status);
            Assert.AreEqual(0, newerReport.Installs.Count);

            ProjectState older = Project(true, "com.kinatraa.admob", "com.google.ads.mobile@11.6.0", "com.unity.ugui@2.0.0");
            Assert.AreEqual("11.7.0", SdkPlanner.Check(older).Installs.Single().Version);
        }

        [Test]
        public void UnitypackageInstalls_AreReusedOrReported_NeverReplaced()
        {
            ProjectState state = Project(true, "com.kinatraa.applovinmax", "com.unity.ugui@2.0.0");
            state.InAssets["com.applovin.mediation.ads"] = "8.7.0";
            state.InAssets[SdkCatalog.Edm4u] = "1.2.186";
            Report report = SdkPlanner.Check(state);
            Assert.AreEqual(0, report.Installs.Count);
            Assert.AreEqual(RowStatus.Ok, Row(report, "AppLovin MAX").Status);
            Assert.AreEqual(RowStatus.Ok, Row(report, "EDM4U").Status, "EDM4U under Assets is reused when nothing needs the package.");

            state.InAssets["com.applovin.mediation.ads"] = "8.5.0";
            ReportRow outdated = Row(SdkPlanner.Check(state), "AppLovin MAX");
            Assert.AreEqual(RowStatus.Outdated, outdated.Status);
            Assert.AreEqual(RowAction.Manual, outdated.Action);
        }

        [Test]
        public void Edm4uInAssets_BlocksPackagesThatWouldAddASecondCopy()
        {
            ProjectState state = Project(true, "com.kinatraa.applovinmax", "com.kinatraa.firebase", "com.unity.ugui@2.0.0");
            state.InAssets["com.applovin.mediation.ads"] = "8.7.0";
            state.InAssets[SdkCatalog.Edm4u] = "1.2.186";
            Report report = SdkPlanner.Check(state);

            Assert.AreEqual(RowStatus.Conflict, Row(report, "EDM4U").Status);
            Assert.AreEqual(RowAction.RemoveAssetsEdm4u, Row(report, "EDM4U").Action);
            Assert.IsFalse(report.Installs.Any(s => s.Source == SdkSource.GoogleTarball || s.Name == SdkCatalog.Edm4u));

            // Once the Assets copy is gone, Firebase and the EDM4U package are installed.
            state.InAssets.Remove(SdkCatalog.Edm4u);
            Report after = SdkPlanner.Check(state);
            Assert.AreEqual(5, after.Installs.Count, string.Join(", ", after.Installs.Select(s => s.Name)));
        }

        [Test]
        public void SdkInAssetsAndAsPackage_IsAConflict()
        {
            ProjectState state = Project(true, "com.kinatraa.admob", "com.google.ads.mobile@11.7.0", "com.unity.ugui@2.0.0");
            state.InAssets["com.google.ads.mobile"] = "11.7.0";
            Assert.AreEqual(RowStatus.Conflict, Row(SdkPlanner.Check(state), "Google Mobile Ads").Status);
        }

        [Test]
        public void OtherFirebasePackages_WithAnotherVersion_AreReported()
        {
            ProjectState state = Project(true, "com.kinatraa.firebase", "com.google.firebase.auth@13.1.0");
            Assert.AreEqual(RowStatus.Conflict, Row(SdkPlanner.Check(state), "Other Firebase packages").Status);
        }

        [Test]
        public void Configuration_IsReportedWithTheRightAction()
        {
            ProjectState state = Project(true, "com.kinatraa.firebase", "com.kinatraa.admob", "com.kinatraa.applovinmax");
            state.AndroidMinSdk = 23;
            state.GoogleServicesJson = true;
            state.AdMobSettingsFound = true;
            state.AdMobAndroidAppId = "ca-app-pub-1~2";
            Report report = SdkPlanner.Check(state);

            Assert.AreEqual(RowAction.AddGradleTemplates, Row(report, "Gradle templates").Action);
            Assert.AreEqual(RowAction.SetMinSdk24, Row(report, "minimum API").Action);
            StringAssert.Contains("GoogleService-Info.plist", Row(report, "Firebase config").Found);
            StringAssert.DoesNotContain("google-services.json", Row(report, "Firebase config").Found);
            Assert.AreEqual("empty: iOS", Row(report, "AdMob app IDs").Found);
            Assert.AreEqual(RowStatus.Missing, Row(report, "AppLovin SDK key").Status);

            state.MissingGradleTemplates.Clear();
            state.AndroidMinSdk = 24;
            state.GoogleServiceInfoPlist = true;
            state.AdMobIosAppId = "ca-app-pub-1~3";
            state.MaxSettingsFound = true;
            state.MaxSdkKey = "key";
            Report fixedReport = SdkPlanner.Check(state);
            Assert.IsFalse(fixedReport.Packages.SelectMany(p => p.Configuration).Any(r => r.IsProblem));
        }

        [Test]
        public void DefineSyncBug_IsReportedOnlyWhenTwoAffectedPackagesAreOlderThan011()
        {
            Assert.IsFalse(SdkPlanner.Check(Project(true, "com.kinatraa.admob")).Shared.Any(r => r.Item.Contains("kinatraa AdMob")),
                "One package alone does not loop.");

            Report report = SdkPlanner.Check(Project(true, "com.kinatraa.admob@0.1.0", "com.kinatraa.firebase@0.1.1", "com.kinatraa.inapppurchase@0.1.0"));
            ReportRow row = report.Shared.Single(r => r.Item.StartsWith("kinatraa "));
            StringAssert.Contains("com.kinatraa.admob", row.Item);
            Assert.AreEqual(RowStatus.Outdated, row.Status);
            Assert.AreEqual(RowAction.Manual, row.Action);
            CollectionAssert.AreEqual(new[] { "com.kinatraa.admob 0.1.0" }, report.PackagesToUpdateFirst, "Install warns before installing SDKs.");

            Assert.IsFalse(SdkPlanner.Check(Project(true, "com.kinatraa.admob@0.1.1", "com.kinatraa.applovinmax@0.1.1")).Shared
                .Any(r => r.Item.StartsWith("kinatraa ")));
        }

        [Test]
        public void WithoutAndroidSupport_AndroidChecksAreSkipped()
        {
            ProjectState state = Project(true, "com.kinatraa.admob");
            state.AndroidSupported = false;
            Report report = SdkPlanner.Check(state);
            Assert.AreEqual(RowStatus.Info, Row(report, "Gradle templates").Status);
            Assert.AreEqual(RowStatus.Info, Row(report, "minimum API").Status);
        }

        [Test]
        public void OnlyKinatraaPackagesWithSdks_AreChecked()
        {
            ProjectState state = Project(true, "com.kinatraa.core", "com.kinatraa.sdkinstaller");
            Report report = SdkPlanner.Check(state);
            Assert.AreEqual(1, report.Packages.Count);
            Assert.IsFalse(report.Packages[0].Supported);
            Assert.AreEqual(0, report.Installs.Count);
            Assert.IsFalse(report.HasProblems);
        }

        [Test]
        public void YamlValue_ReadsSettingsAssets()
        {
            const string yaml = "MonoBehaviour:\n  sdkKey: abc\n  adMobAndroidAppId: \n  adMobIOSAppId: ca-app-pub-1~2\n";
            Assert.AreEqual("abc", ProjectScanner.YamlValue(yaml, "sdkKey"));
            Assert.AreEqual("", ProjectScanner.YamlValue(yaml, "adMobAndroidAppId"));
            Assert.AreEqual("ca-app-pub-1~2", ProjectScanner.YamlValue(yaml, "adMobIOSAppId"));
            Assert.IsNull(ProjectScanner.YamlValue(yaml, "missing"));
        }
    }
}
