using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEngine;
using UnityEngine.Networking;

namespace kinatraa.SdkInstaller.Editor
{
    /// <summary>
    /// Checks the project and installs the third-party SDKs the kinatraa packages in it need. Install / Repair only
    /// adds or updates entries in Packages/manifest.json (after downloading Google's tarballs when needed), writes it
    /// once and lets the Package Manager resolve, so the project recompiles once. It never builds, never deletes
    /// packages, and does nothing when the project already has compatible versions.
    /// </summary>
    public static class SdkInstaller
    {
        internal const string LogPrefix = "[kinatraa.SdkInstaller] ";
        private const string BackupPath = "Library/kinatraa.SdkInstaller/manifest.json.backup";

        /// <summary>Checks the open project. Read only.</summary>
        internal static Report Check() => SdkPlanner.Check(ProjectScanner.Scan());

        /// <summary>Why Install / Repair cannot run now, or null. In batch mode a running compilation does not matter:
        /// the manifest is written once and resolved on the next project open.</summary>
        internal static string Blocker()
        {
            if (Application.isBatchMode) return null;
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "Exit Play Mode first.";
            if (EditorApplication.isCompiling) return "Wait for compilation to finish.";
            if (EditorApplication.isUpdating) return "Wait for the asset import to finish.";
            return null;
        }

        /// <summary>
        /// Installs or updates every SDK the kinatraa packages in the project need. Returns true when the manifest
        /// changed (the Package Manager then resolves and the project recompiles), false when there was nothing to do.
        /// Throws when a download fails or does not match its checksum; the manifest is then left as it was.
        /// </summary>
        public static bool Install()
        {
            string blocker = Blocker();
            if (blocker != null)
            {
                throw new InvalidOperationException(blocker);
            }

            Report report = Check();
            if (report.Installs.Count == 0)
            {
                Debug.Log(LogPrefix + "Nothing to install: every SDK is installed with a compatible version.");
                return false;
            }

            if (report.PackagesToUpdateFirst.Count > 0)
            {
                string message = "Update these kinatraa packages to 0.1.1 first: " + string.Join(", ", report.PackagesToUpdateFirst) +
                                 ". With their 0.1.0 define syncs, the project recompiles endlessly once the SDKs are installed.";
                if (Application.isBatchMode)
                {
                    Debug.LogWarning(LogPrefix + message);
                }
                else if (!EditorUtility.DisplayDialog("kinatraa SDK Installer", message + "\n\nIn each package's git URL, change #0.1.0 to #0.1.1.",
                             "Install anyway", "Cancel"))
                {
                    throw new OperationCanceledException("Install cancelled: update the kinatraa packages to 0.1.1 first.");
                }
            }

            Download(report.Installs.Where(s => s.Source == SdkSource.GoogleTarball).ToList());

            JsonObject manifest = ProjectScanner.ReadManifest();
            if (!SdkPlanner.Apply(report, manifest))
            {
                Debug.Log(LogPrefix + "Nothing to install: the manifest already lists every SDK.");
                return false;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(BackupPath));
            File.Copy(ProjectScanner.ManifestPath, BackupPath, true);
            File.WriteAllText(ProjectScanner.ManifestPath, Json.Write(manifest));
            Debug.Log(LogPrefix + "Added to Packages/manifest.json: " +
                      string.Join(", ", report.Installs.Select(s => s.Name + " " + s.Version)) +
                      $". The previous manifest is in {BackupPath}. Resolving packages...");
            Client.Resolve();
            return true;
        }

        /// <summary>Copies Unity's Gradle templates that are missing to Assets/Plugins/Android. Never replaces a file.</summary>
        internal static void AddGradleTemplates()
        {
            string source = ProjectScanner.GradleTemplateSource() ?? throw new InvalidOperationException("Unity's Gradle templates were not found. Is Android Build Support installed?");
            Directory.CreateDirectory(ProjectScanner.GradleTemplateFolder);
            foreach (string template in ProjectScanner.GradleTemplates)
            {
                string target = Path.Combine(ProjectScanner.GradleTemplateFolder, template);
                if (!File.Exists(target))
                {
                    File.Copy(Path.Combine(source, template), target);
                    Debug.Log(LogPrefix + "Added " + target.Replace('\\', '/'));
                }
            }

            AssetDatabase.Refresh();
        }

        internal static void SetAndroidMinSdk24()
        {
            PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)24;
            AssetDatabase.SaveAssets();
            Debug.Log(LogPrefix + "Android minimum API level set to 24.");
        }

        /// <summary>Moves Assets/ExternalDependencyManager to the trash after the user confirms. Returns false when
        /// the user declined.</summary>
        internal static bool RemoveAssetsEdm4u()
        {
            const string folder = "Assets/ExternalDependencyManager";
            bool confirmed = !Application.isBatchMode && EditorUtility.DisplayDialog("Remove EDM4U from Assets?",
                $"{folder} (imported by a .unitypackage, such as the AppLovin MAX plugin) will be moved to the trash, so that " +
                "only one copy of EDM4U remains: the package Firebase and AppLovin MAX depend on.\n\n" +
                "You can restore it from the trash. Commit your work first if you use version control.", "Move to Trash", "Cancel");
            if (!confirmed)
            {
                return false;
            }

            if (!AssetDatabase.MoveAssetToTrash(folder))
            {
                throw new IOException("Could not move " + folder + " to the trash.");
            }

            Debug.Log(LogPrefix + "Moved " + folder + " to the trash.");
            return true;
        }

        /// <summary>A plain-text report, for logs and the command line.</summary>
        internal static string Describe(Report report)
        {
            StringBuilder sb = new StringBuilder();
            if (report.Packages.Count == 0)
            {
                sb.AppendLine("No kinatraa package found.");
            }

            foreach (PackageReport package in report.Packages)
            {
                sb.AppendLine($"{package.Display} {package.Version}{(package.Supported ? "" : " (no third-party SDK)")}");
                foreach (ReportRow row in package.Dependencies.Concat(package.Configuration))
                {
                    AppendRow(sb, row);
                }
            }

            if (report.Shared.Count > 0)
            {
                sb.AppendLine("Shared");
                foreach (ReportRow row in report.Shared)
                {
                    AppendRow(sb, row);
                }
            }

            return sb.ToString();
        }

        /// <summary>Command line: logs the report. Exit code 0 when no package dependency is missing, outdated or in
        /// conflict, 2 otherwise (configuration rows only need the user and do not count).</summary>
        public static void CheckFromCommandLine()
        {
            Report report = Check();
            Debug.Log(LogPrefix + "Report\n" + Describe(report));
            bool problems = report.Shared.Concat(report.Packages.SelectMany(p => p.Dependencies)).Any(r => r.IsProblem);
            EditorApplication.Exit(problems ? 2 : 0);
        }

        /// <summary>Command line: <see cref="Install"/>, then exit (0 installed or nothing to do, 1 on failure). Run the
        /// project again to resolve and compile the new packages.</summary>
        public static void InstallFromCommandLine()
        {
            try
            {
                Install();
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogError(LogPrefix + e.Message);
                EditorApplication.Exit(1);
            }
        }

        private static void AppendRow(StringBuilder sb, ReportRow row)
        {
            sb.Append("  [").Append(row.Status).Append("] ").Append(row.Item);
            if (row.Required != null) sb.Append(" | required ").Append(row.Required);
            if (row.Found != null) sb.Append(" | found ").Append(row.Found);
            if (row.Action != RowAction.None) sb.Append(" | action ").Append(row.Action);
            if (row.Note != null) sb.Append(" | ").Append(row.Note);
            sb.AppendLine();
        }

        /// <summary>Downloads Google's tarballs that are not in the project yet and checks their SHA-256. Blocks with a
        /// progress bar (outside batch mode).</summary>
        private static void Download(List<SdkPackage> tarballs)
        {
            if (tarballs.Count == 0)
            {
                return;
            }

            Directory.CreateDirectory(SdkCatalog.TarballFolder);
            try
            {
                for (int i = 0; i < tarballs.Count; i++)
                {
                    SdkPackage sdk = tarballs[i];
                    string target = Path.Combine(SdkCatalog.TarballFolder, SdkCatalog.TarballFile(sdk));
                    if (File.Exists(target))
                    {
                        if (Sha256(target) == sdk.Sha256)
                        {
                            continue;
                        }

                        throw new IOException($"{target} exists but is not Google's {sdk.Name} {sdk.Version} tarball (checksum differs). " +
                                              "Delete or rename it, then try again.");
                    }

                    string temp = target + ".download";
                    string url = SdkCatalog.TarballUrl(sdk);
                    using (UnityWebRequest request = new UnityWebRequest(url, UnityWebRequest.kHttpVerbGET, new DownloadHandlerFile(temp) { removeFileOnAbort = true }, null))
                    {
                        UnityWebRequestAsyncOperation operation = request.SendWebRequest();
                        while (!operation.isDone)
                        {
                            if (!Application.isBatchMode && EditorUtility.DisplayCancelableProgressBar("kinatraa SDK Installer",
                                    $"Downloading {sdk.Display} {sdk.Version} ({i + 1}/{tarballs.Count})", request.downloadProgress))
                            {
                                request.Abort();
                                throw new OperationCanceledException("Download cancelled.");
                            }

                            System.Threading.Thread.Sleep(50);
                        }

                        if (request.result != UnityWebRequest.Result.Success)
                        {
                            File.Delete(temp);
                            throw new IOException($"Downloading {url} failed: {request.error}");
                        }
                    }

                    if (Sha256(temp) != sdk.Sha256)
                    {
                        File.Delete(temp);
                        throw new IOException($"{url} does not match the expected checksum. Nothing was installed.");
                    }

                    File.Move(temp, target);
                    Debug.Log(LogPrefix + "Downloaded " + target.Replace('\\', '/'));
                }
            }
            finally
            {
                if (!Application.isBatchMode)
                {
                    EditorUtility.ClearProgressBar();
                }
            }
        }

        private static string Sha256(string path)
        {
            using (SHA256 sha = SHA256.Create())
            using (FileStream stream = File.OpenRead(path))
            {
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
            }
        }
    }
}
