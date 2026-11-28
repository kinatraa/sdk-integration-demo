using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace kinatraa.SdkInstaller.Editor
{
    /// <summary>Tools > kinatraa > SDK Installer: what each kinatraa package needs, what is installed, and the
    /// Install / Repair and Fix actions.</summary>
    public sealed class SdkInstallerWindow : EditorWindow
    {
        private const string MenuRoot = "Tools/kinatraa/SDK Installer/";

        private Report _report;
        private string _error;
        private Vector2 _scroll;

        [MenuItem(MenuRoot + "Open", priority = 0)]
        public static void Open()
        {
            SdkInstallerWindow window = GetWindow<SdkInstallerWindow>("kinatraa SDK Installer");
            window.minSize = new Vector2(560, 320);
            window.Refresh();
        }

        [MenuItem(MenuRoot + "Install or Repair SDKs", priority = 1)]
        private static void InstallMenu() => Run(() => SdkInstaller.Install());

        private void OnEnable() => Refresh();

        private void OnFocus() => Refresh();

        private void Refresh()
        {
            try
            {
                _report = SdkInstaller.Check();
                _error = null;
            }
            catch (Exception e)
            {
                _report = null;
                _error = e.Message;
            }

            Repaint();
        }

        private void OnGUI()
        {
            string blocker = SdkInstaller.Blocker();
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                if (GUILayout.Button("Re-check", EditorStyles.toolbarButton, GUILayout.Width(70)))
                {
                    Refresh();
                }

                GUILayout.FlexibleSpace();
                using (new EditorGUI.DisabledScope(blocker != null || _report == null || _report.Installs.Count == 0))
                {
                    string label = _report == null || _report.Installs.Count == 0 ? "Install / Repair" : $"Install / Repair ({_report.Installs.Count})";
                    if (GUILayout.Button(label, EditorStyles.toolbarButton, GUILayout.Width(130)))
                    {
                        Run(() => SdkInstaller.Install());
                        Refresh();
                        GUIUtility.ExitGUI();
                    }
                }
            }

            if (_error != null)
            {
                EditorGUILayout.HelpBox(_error, MessageType.Error);
                return;
            }

            if (blocker != null)
            {
                EditorGUILayout.HelpBox(blocker, MessageType.Info);
            }

            if (_report == null)
            {
                return;
            }

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            if (_report.Packages.Count == 0)
            {
                EditorGUILayout.HelpBox("No kinatraa package is installed. Add com.kinatraa.firebase, com.kinatraa.inapppurchase, " +
                                        "com.kinatraa.admob or com.kinatraa.applovinmax, then come back.", MessageType.Info);
            }
            else if (!_report.HasProblems)
            {
                EditorGUILayout.HelpBox("Every SDK and setting the kinatraa packages need is in place.", MessageType.None);
            }

            foreach (PackageReport package in _report.Packages)
            {
                EditorGUILayout.Space();
                EditorGUILayout.LabelField($"{package.Display}  {package.Version}", EditorStyles.boldLabel);
                if (!package.Supported)
                {
                    EditorGUILayout.LabelField("Needs no third-party SDK.", EditorStyles.miniLabel);
                    continue;
                }

                if (package.Dependencies.Count > 0)
                {
                    EditorGUILayout.LabelField("Dependencies", EditorStyles.miniBoldLabel);
                    foreach (ReportRow row in package.Dependencies) DrawRow(row);
                }

                if (package.Configuration.Count > 0)
                {
                    EditorGUILayout.LabelField("Configuration", EditorStyles.miniBoldLabel);
                    foreach (ReportRow row in package.Configuration) DrawRow(row);
                }
            }

            if (_report.Shared.Count > 0)
            {
                EditorGUILayout.Space();
                EditorGUILayout.LabelField("Shared", EditorStyles.boldLabel);
                foreach (ReportRow row in _report.Shared) DrawRow(row);
            }

            EditorGUILayout.EndScrollView();
        }

        private void DrawRow(ReportRow row)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label(Icon(row.Status), GUILayout.Width(20), GUILayout.Height(18));
                string versions = row.Required != null ? $"   required {row.Required}, found {row.Found}" : $"   {row.Found}";
                EditorGUILayout.LabelField(row.Item + versions);

                string fix = FixLabel(row.Action);
                if (fix != null && row.IsProblem)
                {
                    using (new EditorGUI.DisabledScope(SdkInstaller.Blocker() != null))
                    {
                        if (GUILayout.Button(fix, GUILayout.Width(110)))
                        {
                            Run(() => Fix(row.Action));
                            Refresh();
                            GUIUtility.ExitGUI();
                        }
                    }
                }
            }

            if (!string.IsNullOrEmpty(row.Note))
            {
                EditorGUILayout.LabelField(row.Note, EditorStyles.wordWrappedMiniLabel);
            }
        }

        private static void Fix(RowAction action)
        {
            switch (action)
            {
                case RowAction.Install: SdkInstaller.Install(); break;
                case RowAction.AddGradleTemplates: SdkInstaller.AddGradleTemplates(); break;
                case RowAction.SetMinSdk24: SdkInstaller.SetAndroidMinSdk24(); break;
                case RowAction.RemoveAssetsEdm4u: SdkInstaller.RemoveAssetsEdm4u(); break;
            }
        }

        private static string FixLabel(RowAction action)
        {
            switch (action)
            {
                case RowAction.Install: return "Install";
                case RowAction.AddGradleTemplates: return "Add templates";
                case RowAction.SetMinSdk24: return "Set to 24";
                case RowAction.RemoveAssetsEdm4u: return "Remove...";
                default: return null;
            }
        }

        private static GUIContent Icon(RowStatus status)
        {
            switch (status)
            {
                case RowStatus.Ok: return EditorGUIUtility.IconContent("TestPassed");
                case RowStatus.Info: return EditorGUIUtility.IconContent("console.infoicon.sml");
                case RowStatus.Conflict: return EditorGUIUtility.IconContent("console.erroricon.sml");
                default: return EditorGUIUtility.IconContent("console.warnicon.sml");
            }
        }

        private static void Run(Action action)
        {
            try
            {
                action();
            }
            catch (OperationCanceledException e)
            {
                Debug.Log(SdkInstaller.LogPrefix + e.Message);
            }
            catch (Exception e)
            {
                Debug.LogError(SdkInstaller.LogPrefix + e.Message);
                EditorUtility.DisplayDialog("kinatraa SDK Installer", e.Message, "OK");
            }
        }
    }

    /// <summary>Opens the window once per Editor session when a kinatraa package is missing an SDK. Never installs
    /// anything by itself.</summary>
    [InitializeOnLoad]
    internal static class SdkInstallerStartup
    {
        private const string ShownKey = "kinatraa.SdkInstaller.Shown";

        static SdkInstallerStartup()
        {
            if (Application.isBatchMode || SessionState.GetBool(ShownKey, false))
            {
                return;
            }

            EditorApplication.delayCall += () =>
            {
                try
                {
                    Report report = SdkInstaller.Check();
                    if (report.Installs.Count == 0 && !report.AllRows.Any(r => r.IsProblem && r.Action == RowAction.RemoveAssetsEdm4u))
                    {
                        return;
                    }

                    SessionState.SetBool(ShownKey, true);
                    Debug.LogWarning(SdkInstaller.LogPrefix + "Some kinatraa packages are missing their SDKs. Tools > kinatraa > SDK Installer > Open.");
                    SdkInstallerWindow.Open();
                }
                catch (Exception e)
                {
                    Debug.LogWarning(SdkInstaller.LogPrefix + "Check failed: " + e.Message);
                }
            };
        }
    }
}
