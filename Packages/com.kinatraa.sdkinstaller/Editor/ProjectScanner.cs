using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace kinatraa.SdkInstaller.Editor
{
    /// <summary>Reads the open project into a <see cref="ProjectState"/>. Read only.</summary>
    internal static class ProjectScanner
    {
        public const string ManifestPath = "Packages/manifest.json";

        /// <summary>The three templates Unity's Publishing Settings check boxes copy, and the dependency managers fill.</summary>
        public static readonly string[] GradleTemplates = { "mainTemplate.gradle", "gradleTemplate.properties", "settingsTemplate.gradle" };
        public const string GradleTemplateFolder = "Assets/Plugins/Android";

        /// <summary>Version marker files the SDKs' .unitypackages put under Assets (EDM4U's Version Handler format):
        /// file name prefix → package name.</summary>
        private static readonly Dictionary<string, string> VersionMarkers = new Dictionary<string, string>
        {
            { "external-dependency-manager_version-", SdkCatalog.Edm4u },
            { "GoogleMobileAds_version-", SdkCatalog.GoogleMobileAds.Name },
            { "FirebaseAnalytics_version-", SdkCatalog.FirebaseAnalytics.Name },
            { "FirebaseCrashlytics_version-", SdkCatalog.FirebaseCrashlytics.Name },
            { "FirebaseRemoteConfig_version-", SdkCatalog.FirebaseRemoteConfig.Name },
        };

        /// <summary>Where the .unitypackages import to by default.</summary>
        private static readonly string[] AssetRoots = { "Assets/ExternalDependencyManager", "Assets/GoogleMobileAds", "Assets/Firebase" };

        public static ProjectState Scan()
        {
            ProjectState state = new ProjectState
            {
#if UNITY_6000_0_OR_NEWER
                Unity6 = true,
#endif
            };

            foreach (PackageInfo package in PackageInfo.GetAllRegisteredPackages())
            {
                state.Resolved[package.name] = new InstalledPackage
                {
                    Name = package.name, Version = package.version, Source = package.source.ToString().ToLowerInvariant(),
                };
            }

            state.Manifest = ReadManifest();
            ScanAssets(state);
            ScanAndroid(state);
            ScanConfigFiles(state);
            ScanSettings(state);
            return state;
        }

        public static JsonObject ReadManifest()
        {
            return Json.Parse(File.ReadAllText(ManifestPath)) as JsonObject ?? throw new FormatException(ManifestPath + " is not a JSON object.");
        }

        private static void ScanAssets(ProjectState state)
        {
            foreach (string root in AssetRoots.Where(Directory.Exists))
            {
                foreach (string file in Directory.GetFiles(root, "*_version-*_manifest.txt", SearchOption.AllDirectories))
                {
                    string name = Path.GetFileName(file);
                    foreach (KeyValuePair<string, string> marker in VersionMarkers.Where(m => name.StartsWith(m.Key, StringComparison.Ordinal)))
                    {
                        string version = name.Substring(marker.Key.Length, name.Length - marker.Key.Length - "_manifest.txt".Length);
                        state.InAssets[marker.Value] = version;
                    }
                }
            }

            // Firebase App has no marker of its own; it ships with the other Firebase .unitypackages at the same version.
            if (File.Exists("Assets/Firebase/Plugins/Firebase.App.dll"))
            {
                state.InAssets[SdkCatalog.FirebaseApp.Name] = new[] { SdkCatalog.FirebaseAnalytics, SdkCatalog.FirebaseCrashlytics, SdkCatalog.FirebaseRemoteConfig }
                    .Select(s => state.InAssets.TryGetValue(s.Name, out string v) ? v : null).FirstOrDefault(v => v != null) ?? "";
            }

            // The MAX .unitypackage imports to Assets/MaxSdk; its UPM package lives under Packages.
            string maxAsmdef = CompilationPipeline.GetAssemblyDefinitionFilePathFromAssemblyName("MaxSdk.Scripts");
            if (!string.IsNullOrEmpty(maxAsmdef) && maxAsmdef.StartsWith("Assets/", StringComparison.Ordinal))
            {
                Type maxSdk = Type.GetType("MaxSdk, MaxSdk.Scripts");
                state.InAssets[SdkCatalog.AppLovinMax.Name] =
                    maxSdk?.GetProperty("Version", BindingFlags.Public | BindingFlags.Static)?.GetValue(null) as string ?? "";
            }
        }

        private static void ScanAndroid(ProjectState state)
        {
            state.AndroidSupported = BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android);
            if (!state.AndroidSupported)
            {
                return;
            }

            state.AndroidMinSdk = (int)PlayerSettings.Android.minSdkVersion;
            state.MissingGradleTemplates = GradleTemplates.Where(t => !File.Exists(Path.Combine(GradleTemplateFolder, t))).ToList();
            string source = GradleTemplateSource();
            state.GradleTemplateSourceFound = source != null && GradleTemplates.All(t => File.Exists(Path.Combine(source, t)));
        }

        /// <summary>Unity's own Gradle templates for this Editor, or null.</summary>
        public static string GradleTemplateSource()
        {
            try
            {
                string engine = BuildPipeline.GetPlaybackEngineDirectory(BuildTarget.Android, BuildOptions.None);
                string folder = Path.Combine(engine, "Tools", "GradleTemplates");
                return Directory.Exists(folder) ? folder : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static void ScanConfigFiles(ProjectState state)
        {
            foreach (string path in AssetDatabase.FindAssets("google-services").Concat(AssetDatabase.FindAssets("GoogleService-Info"))
                         .Select(AssetDatabase.GUIDToAssetPath).Distinct())
            {
                if (!path.StartsWith("Assets/", StringComparison.Ordinal))
                {
                    continue;
                }

                string file = Path.GetFileName(path);
                if (file == "google-services.json") state.GoogleServicesJson = true;
                else if (file == "GoogleService-Info.plist") state.GoogleServiceInfoPlist = true;
                // Firebase writes google-services-desktop.json to StreamingAssets itself, for the Editor.
                else if (file != "google-services-desktop.json" && Regex.IsMatch(file, @"^(google-services.*\.json|GoogleService-Info.*\.plist)$")) state.MisnamedFirebaseConfigs.Add(path);
            }
        }

        private static void ScanSettings(ProjectState state)
        {
            const string adMob = "Assets/GoogleMobileAds/Resources/GoogleMobileAdsSettings.asset";
            if (File.Exists(adMob))
            {
                string text = File.ReadAllText(adMob);
                state.AdMobSettingsFound = true;
                state.AdMobAndroidAppId = YamlValue(text, "adMobAndroidAppId");
                state.AdMobIosAppId = YamlValue(text, "adMobIOSAppId");
            }

            const string max = "Assets/MaxSdk/Resources/AppLovinSettings.asset";
            if (File.Exists(max))
            {
                state.MaxSettingsFound = true;
                state.MaxSdkKey = YamlValue(File.ReadAllText(max), "sdkKey");
            }
        }

        /// <summary>A top-level scalar of a serialized asset, or null.</summary>
        internal static string YamlValue(string yaml, string key)
        {
            Match match = Regex.Match(yaml, @"^\s*" + Regex.Escape(key) + @":[ \t]*(.*?)\s*$", RegexOptions.Multiline);
            return match.Success ? match.Groups[1].Value.Trim('\'', '"') : null;
        }
    }
}
