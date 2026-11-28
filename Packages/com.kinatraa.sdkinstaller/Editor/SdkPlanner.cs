using System;
using System.Collections.Generic;
using System.Linq;

namespace kinatraa.SdkInstaller.Editor
{
    /// <summary>A package the Package Manager has resolved.</summary>
    internal sealed class InstalledPackage
    {
        public string Name;
        public string Version;
        /// <summary>The Package Manager source, lower case: registry, builtin, embedded, local, localtarball, git.</summary>
        public string Source;
    }

    /// <summary>Everything the planner looks at. <see cref="ProjectScanner"/> fills it from the open project; tests
    /// fill it by hand.</summary>
    internal sealed class ProjectState
    {
        public bool Unity6;
        public Dictionary<string, InstalledPackage> Resolved = new Dictionary<string, InstalledPackage>();
        public JsonObject Manifest = new JsonObject();
        /// <summary>SDKs imported under Assets (.unitypackage installs): package name → version ("" when unknown).</summary>
        public Dictionary<string, string> InAssets = new Dictionary<string, string>();

        public bool AndroidSupported;
        public bool GradleTemplateSourceFound;
        public List<string> MissingGradleTemplates = new List<string>();
        public int AndroidMinSdk;

        public bool GoogleServicesJson;
        public bool GoogleServiceInfoPlist;
        public List<string> MisnamedFirebaseConfigs = new List<string>();

        public bool AdMobSettingsFound;
        public string AdMobAndroidAppId;
        public string AdMobIosAppId;

        public bool MaxSettingsFound;
        public string MaxSdkKey;
    }

    internal enum RowStatus { Ok, Info, Missing, Outdated, Conflict }

    internal enum RowAction
    {
        None,
        /// <summary>Done by Install / Repair.</summary>
        Install,
        AddGradleTemplates,
        SetMinSdk24,
        /// <summary>Moves Assets/ExternalDependencyManager to the trash, after the user confirms.</summary>
        RemoveAssetsEdm4u,
        /// <summary>Only the user can do it; the note says how.</summary>
        Manual,
    }

    internal sealed class ReportRow
    {
        public string Item;
        public string Required;
        public string Found;
        public RowStatus Status;
        public RowAction Action;
        public string Note;

        public bool IsProblem => Status == RowStatus.Missing || Status == RowStatus.Outdated || Status == RowStatus.Conflict;
    }

    internal sealed class PackageReport
    {
        public string Name;
        public string Display;
        public string Version;
        /// <summary>False for kinatraa packages that need no third-party SDK.</summary>
        public bool Supported;
        public List<ReportRow> Dependencies = new List<ReportRow>();
        public List<ReportRow> Configuration = new List<ReportRow>();
    }

    internal sealed class Report
    {
        public List<PackageReport> Packages = new List<PackageReport>();
        /// <summary>Rows about packages several kinatraa packages share (EDM4U, dependency managers, Firebase versions).</summary>
        public List<ReportRow> Shared = new List<ReportRow>();
        /// <summary>The packages Install / Repair adds or updates.</summary>
        public List<SdkPackage> Installs = new List<SdkPackage>();
        /// <summary>kinatraa packages to update to 0.1.1 before installing SDKs: with their 0.1.0 define syncs, the
        /// new SDKs start an endless recompilation.</summary>
        public List<string> PackagesToUpdateFirst = new List<string>();

        public IEnumerable<ReportRow> AllRows =>
            Shared.Concat(Packages.SelectMany(p => p.Dependencies.Concat(p.Configuration)));

        public bool HasProblems => AllRows.Any(r => r.IsProblem);
    }

    /// <summary>Decides what a project is missing and how to fix it. Pure: no Unity calls, so it is unit-tested.
    /// Running it again on a fixed project finds nothing to install.</summary>
    internal static class SdkPlanner
    {
        public static Report Check(ProjectState state)
        {
            Report report = new Report();
            IReadOnlyList<KinatraaPackage> catalog = SdkCatalog.Packages(state.Unity6);

            List<KinatraaPackage> used = new List<KinatraaPackage>();
            foreach (InstalledPackage installed in state.Resolved.Values.Where(p => p.Name.StartsWith("com.kinatraa.", StringComparison.Ordinal)).OrderBy(p => p.Name))
            {
                if (installed.Name == "com.kinatraa.sdkinstaller")
                {
                    continue;
                }

                KinatraaPackage known = catalog.FirstOrDefault(k => k.Name == installed.Name);
                report.Packages.Add(new PackageReport
                {
                    Name = installed.Name, Display = known?.Display ?? installed.Name, Version = installed.Version, Supported = known != null,
                });
                if (known != null)
                {
                    used.Add(known);
                }
            }

            // EDM4U under Assets (the MAX .unitypackage brings one) next to EDM4U as a package means two copies of the
            // same assemblies. Packages that would bring the package copy wait until the Assets copy is removed.
            bool edmInAssets = state.InAssets.ContainsKey(SdkCatalog.Edm4u);
            bool edmPackageWanted = state.Resolved.ContainsKey(SdkCatalog.Edm4u) || used.Any(k => SdkCatalog.NeedsEdm4u(k.Name) &&
                k.Sdks.Any(s => s.Name != SdkCatalog.Ugui && !state.InAssets.ContainsKey(s.Name)));
            bool edmBlocked = edmInAssets && edmPackageWanted;

            Dictionary<string, ReportRow> decided = new Dictionary<string, ReportRow>();
            foreach (KinatraaPackage kinatraa in used)
            {
                PackageReport packageReport = report.Packages.First(p => p.Name == kinatraa.Name);
                foreach (SdkPackage sdk in kinatraa.Sdks)
                {
                    if (!decided.TryGetValue(sdk.Name, out ReportRow row))
                    {
                        row = CheckSdk(state, sdk, edmBlocked && SdkCatalog.NeedsEdm4u(kinatraa.Name));
                        decided[sdk.Name] = row;
                        if (row.Action == RowAction.Install)
                        {
                            report.Installs.Add(sdk);
                        }
                    }

                    packageReport.Dependencies.Add(row);
                }

                foreach (ConfigCheck check in kinatraa.Checks)
                {
                    packageReport.Configuration.Add(CheckConfig(state, check));
                }
            }

            if (used.Any(k => SdkCatalog.NeedsEdm4u(k.Name)))
            {
                report.Shared.Add(CheckEdm4u(state, report, edmInAssets, edmBlocked));
            }

            AddDependencyManagerNote(state, report);
            AddFirebaseVersionCheck(state, report);
            AddDefineSyncCheck(report);
            return report;
        }

        /// <summary>Adds the Install / Repair changes to <paramref name="manifest"/>: dependencies, and scoped
        /// registries or scopes the new packages need. Returns false when the manifest already has them all.</summary>
        public static bool Apply(Report report, JsonObject manifest)
        {
            bool changed = false;
            JsonObject dependencies = manifest.Object("dependencies");
            foreach (SdkPackage sdk in report.Installs)
            {
                string value = sdk.Source == SdkSource.GoogleTarball
                    ? $"file:../{SdkCatalog.TarballFolder}/{SdkCatalog.TarballFile(sdk)}"
                    : sdk.Version;
                if (!(dependencies[sdk.Name] is string current) || current != value)
                {
                    dependencies[sdk.Name] = value;
                    changed = true;
                }

                switch (sdk.Source)
                {
                    case SdkSource.OpenUpm:
                        changed |= EnsureScope(manifest, SdkCatalog.OpenUpmName, SdkCatalog.OpenUpmUrl, sdk.Name);
                        break;
                    case SdkSource.AppLovin:
                        foreach (string scope in SdkCatalog.AppLovinScopes)
                        {
                            changed |= EnsureScope(manifest, SdkCatalog.AppLovinName, SdkCatalog.AppLovinUrl, scope);
                        }

                        break;
                }
            }

            return changed;
        }

        /// <summary>Makes a scoped registry serve <paramref name="scope"/>: nothing when a registry already covers it,
        /// the scope added to the registry with the same URL, or a new registry.</summary>
        internal static bool EnsureScope(JsonObject manifest, string name, string url, string scope)
        {
            List<JsonObject> registries = (manifest["scopedRegistries"] as List<object> ?? new List<object>()).OfType<JsonObject>().ToList();
            if (registries.Any(r => (r["scopes"] as List<object> ?? new List<object>()).OfType<string>().Any(s => Covers(s, scope))))
            {
                return false;
            }

            JsonObject registry = registries.FirstOrDefault(r => SameUrl(r["url"] as string, url));
            if (registry == null)
            {
                registry = new JsonObject { ["name"] = name, ["url"] = url };
                manifest.Array("scopedRegistries").Add(registry);
            }

            registry.Array("scopes").Add(scope);
            return true;
        }

        /// <summary>A registry scope covers a package when it is the package name or a dot-separated prefix of it.</summary>
        internal static bool Covers(string registryScope, string packageName) =>
            packageName == registryScope || packageName.StartsWith(registryScope + ".", StringComparison.Ordinal);

        /// <summary>Same major version and not older: the rule for reusing an installed version.</summary>
        internal static int Compare(string found, string required, out bool sameMajor)
        {
            int[] a = Parse(found);
            int[] b = Parse(required);
            sameMajor = a[0] == b[0];
            for (int i = 0; i < 3; i++)
            {
                if (a[i] != b[i])
                {
                    return a[i] < b[i] ? -1 : 1;
                }
            }

            return 0;
        }

        private static ReportRow CheckSdk(ProjectState state, SdkPackage sdk, bool blockedByAssetsEdm)
        {
            ReportRow row = new ReportRow { Item = sdk.Display + " (" + sdk.Name + ")", Required = sdk.Version };
            bool inAssets = state.InAssets.TryGetValue(sdk.Name, out string assetsVersion);
            state.Resolved.TryGetValue(sdk.Name, out InstalledPackage resolved);

            if (inAssets && resolved != null)
            {
                return Set(row, $"{assetsVersion} in Assets and {resolved.Version} as a package", RowStatus.Conflict, RowAction.Manual,
                    "Installed twice. Remove one copy: the folder under Assets or the package.");
            }

            if (sdk.Name == SdkCatalog.Ugui && resolved != null)
            {
                return Set(row, resolved.Version, RowStatus.Ok, RowAction.None, null);
            }

            if (!inAssets && resolved == null)
            {
                return blockedByAssetsEdm
                    ? Set(row, "missing", RowStatus.Missing, RowAction.RemoveAssetsEdm4u, "Waits for EDM4U to be removed from Assets (see Shared).")
                    : Set(row, "missing", RowStatus.Missing, RowAction.Install, InstallNote(sdk));
            }

            string found = inAssets ? assetsVersion : resolved.Version;
            string where = inAssets ? " (Assets)" : resolved.Source == "registry" || resolved.Source == "builtin" ? "" : $" ({resolved.Source})";
            if (inAssets && found.Length == 0)
            {
                return Set(row, "in Assets, version unknown", RowStatus.Info, RowAction.None, "Kept as it is.");
            }

            int order = Compare(found, sdk.Version, out bool sameMajor);
            if (sameMajor && order >= 0)
            {
                return Set(row, found + where, RowStatus.Ok, RowAction.None, order > 0 ? "Newer than tested; reused." : null);
            }

            if (order > 0)
            {
                return Set(row, found + where, RowStatus.Conflict, RowAction.Manual,
                    $"A newer major version than {sdk.Version}, which the kinatraa package was tested with. Left as it is.");
            }

            if (inAssets)
            {
                return Set(row, found + where, RowStatus.Outdated, RowAction.Manual,
                    "Imported as a .unitypackage: update it the same way, or delete its folder and press Install / Repair.");
            }

            return blockedByAssetsEdm
                ? Set(row, found + where, RowStatus.Outdated, RowAction.RemoveAssetsEdm4u, "Waits for EDM4U to be removed from Assets (see Shared).")
                : Set(row, found + where, RowStatus.Outdated, RowAction.Install, "Updated to " + sdk.Version + ".");
        }

        private static ReportRow CheckEdm4u(ProjectState state, Report report, bool inAssets, bool blocked)
        {
            SdkPackage edm = SdkCatalog.ExternalDependencyManager;
            ReportRow row = new ReportRow { Item = edm.Display + " (" + edm.Name + ")", Required = edm.Version };

            if (blocked)
            {
                return Set(row, $"{state.InAssets[edm.Name]} in Assets", RowStatus.Conflict, RowAction.RemoveAssetsEdm4u,
                    "EDM4U is under Assets/ExternalDependencyManager (from a .unitypackage) and is also wanted as a package by " +
                    "Firebase or AppLovin MAX. Remove the Assets copy (moved to the trash after you confirm), then press Install / Repair.");
            }

            if (inAssets)
            {
                return Set(row, $"{state.InAssets[edm.Name]} in Assets", RowStatus.Ok, RowAction.None, "Reused: every SDK that needs it is under Assets too.");
            }

            bool sdkWanted = report.Installs.Any(s => s.Source == SdkSource.GoogleTarball || s.Source == SdkSource.AppLovin) ||
                             state.Resolved.ContainsKey(SdkCatalog.FirebaseApp.Name) || state.Resolved.ContainsKey(SdkCatalog.AppLovinMax.Name);
            if (!state.Resolved.TryGetValue(edm.Name, out InstalledPackage resolved))
            {
                if (!sdkWanted)
                {
                    return Set(row, "missing", RowStatus.Info, RowAction.None, "Comes with Firebase or AppLovin MAX.");
                }

                report.Installs.Add(edm);
                return Set(row, "missing", RowStatus.Missing, RowAction.Install, InstallNote(edm));
            }

            int order = Compare(resolved.Version, edm.Version, out bool sameMajor);
            if (sameMajor && order >= 0)
            {
                return Set(row, resolved.Version, RowStatus.Ok, RowAction.None, "One copy, shared by Firebase and AppLovin MAX.");
            }

            if (!sameMajor && order > 0)
            {
                return Set(row, resolved.Version, RowStatus.Conflict, RowAction.Manual, "A newer major version than tested. Left as it is.");
            }

            report.Installs.Add(edm);
            return Set(row, resolved.Version, RowStatus.Outdated, RowAction.Install, "Updated to " + edm.Version + ".");
        }

        private static void AddDependencyManagerNote(ProjectState state, Report report)
        {
            bool unityEdm = state.Resolved.ContainsKey(SdkCatalog.UnityEdm) || report.Installs.Any(s => s.Name == SdkCatalog.GoogleMobileAds.Name);
            bool edm4u = state.Resolved.ContainsKey(SdkCatalog.Edm4u) || state.InAssets.ContainsKey(SdkCatalog.Edm4u) ||
                         report.Installs.Any(s => s.Name == SdkCatalog.Edm4u);
            if (unityEdm && edm4u)
            {
                report.Shared.Add(new ReportRow
                {
                    Item = "Dependency managers", Found = "Unity EDM and EDM4U", Status = RowStatus.Info, Action = RowAction.Manual,
                    Note = "Google Mobile Ads 11.7.0 depends on Unity's External Dependency Manager; Firebase and AppLovin MAX depend on " +
                           "EDM4U. Both stay installed (each is a dependency of an SDK package) and Unity's EDM keeps one of them active. " +
                           "Choose in Assets > External Dependency Manager when Unity asks.",
                });
            }
        }

        /// <summary>The kinatraa packages whose 0.1.0 define syncs reorder each other's defines, so two or more of
        /// them in one project recompile on every reload. Fixed in 0.1.1.</summary>
        private static readonly string[] DefineSyncPackages = { "com.kinatraa.firebase", "com.kinatraa.admob", "com.kinatraa.applovinmax" };
        private const string DefineSyncFixed = "0.1.1";

        private static void AddDefineSyncCheck(Report report)
        {
            List<PackageReport> packages = report.Packages.Where(p => DefineSyncPackages.Contains(p.Name)).ToList();
            if (packages.Count < 2)
            {
                return;
            }

            foreach (PackageReport package in packages.Where(p => Compare(p.Version, DefineSyncFixed, out _) < 0))
            {
                report.PackagesToUpdateFirst.Add($"{package.Name} {package.Version}");
                report.Shared.Add(new ReportRow
                {
                    Item = package.Display + " (" + package.Name + ")", Required = DefineSyncFixed, Found = package.Version,
                    Status = RowStatus.Outdated, Action = RowAction.Manual,
                    Note = $"Before {DefineSyncFixed}, its define sync reorders the other kinatraa packages' defines, so with two or more of " +
                           $"Firebase, AdMob and AppLovin MAX the project recompiles on every reload. Update it to {DefineSyncFixed} " +
                           $"(in its git URL, #{package.Version} becomes #{DefineSyncFixed}).",
                });
            }
        }

        private static void AddFirebaseVersionCheck(ProjectState state, Report report)
        {
            string target = SdkCatalog.FirebaseApp.Version;
            bool settingFirebase = report.Installs.Any(s => s.Source == SdkSource.GoogleTarball);
            if (!settingFirebase)
            {
                return;
            }

            string[] ours = { SdkCatalog.FirebaseApp.Name, SdkCatalog.FirebaseAnalytics.Name, SdkCatalog.FirebaseCrashlytics.Name, SdkCatalog.FirebaseRemoteConfig.Name };
            List<string> others = state.Resolved.Values
                .Where(p => p.Name.StartsWith("com.google.firebase.", StringComparison.Ordinal) && !ours.Contains(p.Name) && p.Version != target)
                .Select(p => p.Name + " " + p.Version).ToList();
            if (others.Count > 0)
            {
                report.Shared.Add(new ReportRow
                {
                    Item = "Other Firebase packages", Required = target, Found = string.Join(", ", others), Status = RowStatus.Conflict,
                    Action = RowAction.Manual, Note = "Every Firebase package must have the same version. Update these to " + target + " too.",
                });
            }
        }

        private static ReportRow CheckConfig(ProjectState state, ConfigCheck check)
        {
            switch (check)
            {
                case ConfigCheck.FirebaseConfigFiles:
                {
                    List<string> missing = new List<string>();
                    if (!state.GoogleServicesJson) missing.Add("google-services.json (Android)");
                    if (!state.GoogleServiceInfoPlist) missing.Add("GoogleService-Info.plist (iOS)");
                    string misnamed = state.MisnamedFirebaseConfigs.Count > 0
                        ? " Found misnamed copies, rename them exactly: " + string.Join(", ", state.MisnamedFirebaseConfigs) + "."
                        : "";
                    return missing.Count == 0
                        ? Row("Firebase config files", "found", RowStatus.Ok, RowAction.None, null)
                        : Row("Firebase config files", "missing " + string.Join(", ", missing), RowStatus.Missing, RowAction.Manual,
                            "Download them from the Firebase console (Project settings > Your apps) and put them anywhere under Assets. " +
                            "Firebase does not start without them." + misnamed);
                }
                case ConfigCheck.GradleTemplates:
                    if (!state.AndroidSupported)
                    {
                        return Row("Android Gradle templates", "Android Build Support not installed", RowStatus.Info, RowAction.None, "Checked when it is installed.");
                    }

                    if (state.MissingGradleTemplates.Count == 0)
                    {
                        return Row("Android Gradle templates", "enabled", RowStatus.Ok, RowAction.None, null);
                    }

                    return Row("Android Gradle templates", "missing " + string.Join(", ", state.MissingGradleTemplates), RowStatus.Missing,
                        state.GradleTemplateSourceFound ? RowAction.AddGradleTemplates : RowAction.Manual,
                        "The dependency managers add the SDKs' Android libraries to these files. Fix copies Unity's own templates to " +
                        "Assets/Plugins/Android, as the Custom Main Gradle / Gradle Properties / Gradle Settings Template boxes in " +
                        "Player Settings > Android > Publishing Settings do. Existing files are never replaced.");
                case ConfigCheck.AndroidMinSdk24:
                    if (!state.AndroidSupported)
                    {
                        return Row("Android minimum API level", "Android Build Support not installed", RowStatus.Info, RowAction.None, null);
                    }

                    return state.AndroidMinSdk >= 24
                        ? Row("Android minimum API level", state.AndroidMinSdk.ToString(), RowStatus.Ok, RowAction.None, null)
                        : Row("Android minimum API level", state.AndroidMinSdk == 0 ? "Auto (lowest supported)" : state.AndroidMinSdk.ToString(),
                            RowStatus.Missing, RowAction.SetMinSdk24, "Firebase and Google Mobile Ads need API level 24 or higher. Fix sets it to 24.");
                case ConfigCheck.AdMobAppIds:
                {
                    List<string> empty = new List<string>();
                    if (!state.AdMobSettingsFound || string.IsNullOrWhiteSpace(state.AdMobAndroidAppId)) empty.Add("Android");
                    if (!state.AdMobSettingsFound || string.IsNullOrWhiteSpace(state.AdMobIosAppId)) empty.Add("iOS");
                    return empty.Count == 0
                        ? Row("AdMob app IDs", "set", RowStatus.Ok, RowAction.None, null)
                        : Row("AdMob app IDs", "empty: " + string.Join(", ", empty), RowStatus.Missing, RowAction.Manual,
                            "Assets > Google Mobile Ads > Settings...: enter your AdMob app IDs. Android builds fail with an empty app ID.");
                }
                case ConfigCheck.MaxSdkKey:
                    return state.MaxSettingsFound && !string.IsNullOrWhiteSpace(state.MaxSdkKey)
                        ? Row("AppLovin SDK key", "set", RowStatus.Ok, RowAction.None, null)
                        : Row("AppLovin SDK key", "empty", RowStatus.Missing, RowAction.Manual,
                            "AppLovin > Integration Manager > SDK Settings: enter the AppLovin SDK Key (AppLovin dashboard: Account > General > Keys).");
                case ConfigCheck.MaxJetifier:
                    return Row("Jetifier", "not checked", RowStatus.Info, RowAction.Manual,
                        "AppLovin asks to enable it: Assets > External Dependency Manager > Android Resolver > Settings > Use Jetifier.");
                default:
                    throw new ArgumentOutOfRangeException(nameof(check), check, null);
            }
        }

        private static string InstallNote(SdkPackage sdk)
        {
            switch (sdk.Source)
            {
                case SdkSource.GoogleTarball: return $"Downloaded from Google's archive to {SdkCatalog.TarballFolder}/ and added with file:.";
                case SdkSource.OpenUpm: return "Added from OpenUPM (" + SdkCatalog.OpenUpmUrl + ").";
                case SdkSource.AppLovin: return "Added from AppLovin's registry (" + SdkCatalog.AppLovinUrl + ").";
                default: return "Added from the Unity registry.";
            }
        }

        private static ReportRow Set(ReportRow row, string found, RowStatus status, RowAction action, string note)
        {
            row.Found = found;
            row.Status = status;
            row.Action = action;
            row.Note = note;
            return row;
        }

        private static ReportRow Row(string item, string found, RowStatus status, RowAction action, string note) =>
            new ReportRow { Item = item, Found = found, Status = status, Action = action, Note = note };

        private static bool SameUrl(string a, string b) =>
            a != null && string.Equals(a.TrimEnd('/'), b.TrimEnd('/'), StringComparison.OrdinalIgnoreCase);

        private static int[] Parse(string version)
        {
            int[] parts = new int[3];
            string[] split = (version ?? "").Split('-', '+')[0].Split('.');
            for (int i = 0; i < 3 && i < split.Length; i++)
            {
                int.TryParse(split[i], out parts[i]);
            }

            return parts;
        }
    }
}
