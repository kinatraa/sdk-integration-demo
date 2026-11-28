using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Compilation;
using UnityEngine;

namespace kinatraa.AppLovinMax.Editor
{
    /// <summary>
    /// Keeps the KINATRAA_APPLOVINMAX scripting define in sync with the AppLovin MAX plugin in the project, for every
    /// build target, so kinatraa.AppLovinMax.Sdk compiles only when the plugin is there. Works for the .unitypackage and
    /// the UPM install: detection is based on the plugin's MaxSdk.Scripts assembly definition on disk.
    /// Runs on every domain reload, after DLL imports or deletions, and after every compilation.
    /// </summary>
    [InitializeOnLoad]
    public static class MaxDefineSync
    {
        /// <summary>Define → assembly definition name that enables it.</summary>
        public static readonly IReadOnlyDictionary<string, string> Defines = new Dictionary<string, string>
        {
            { "KINATRAA_APPLOVINMAX", "MaxSdk.Scripts" },
        };

        private const string LogPrefix = "[kinatraa.AppLovinMax] ";

        static MaxDefineSync()
        {
            Sync();
            CompilationPipeline.compilationFinished -= OnCompilationFinished;
            CompilationPipeline.compilationFinished += OnCompilationFinished;
        }

        /// <summary>The defines whose SDK assembly is in the project now.</summary>
        public static HashSet<string> Detect()
        {
            // Based on the asmdef file, so it reflects the project on disk even before a domain reload.
            return new HashSet<string>(Defines
                .Where(d => !string.IsNullOrEmpty(CompilationPipeline.GetAssemblyDefinitionFilePathFromAssemblyName(d.Value)))
                .Select(d => d.Key));
        }

        /// <summary>Adds the define when the SDK is installed and removes it otherwise, for every build target.
        /// Idempotent. Returns true if anything changed.</summary>
        public static bool Sync()
        {
            HashSet<string> wanted = Detect();
            int changed = 0;

            foreach (NamedBuildTarget target in Targets)
            {
                List<string> current = PlayerSettings.GetScriptingDefineSymbols(target)
                    .Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).Select(d => d.Trim()).ToList();
                List<string> updated = Merge(current, wanted);

                if (!updated.SequenceEqual(current))
                {
                    PlayerSettings.SetScriptingDefineSymbols(target, string.Join(";", updated));
                    changed++;
                }
            }

            if (changed > 0)
            {
                EditorApplication.delayCall += AssetDatabase.SaveAssets;
                Debug.Log(LogPrefix + $"AppLovin MAX plugin detected: {(wanted.Count == 0 ? "none" : string.Join(", ", wanted))}. " +
                          $"Updated the scripting defines of {changed} build target(s).");
            }

            return changed > 0;
        }

        /// <summary>Removes the AppLovin MAX defines that are no longer wanted and appends the missing ones. Defines already
        /// set keep their place, so the define syncs of several kinatraa packages never reorder each other's
        /// defines (which made every reload request another compilation).</summary>
        internal static List<string> Merge(IEnumerable<string> current, ICollection<string> wanted)
        {
            List<string> result = current.Where(d => !Defines.ContainsKey(d) || wanted.Contains(d)).Distinct().ToList();
            result.AddRange(Defines.Keys.Where(d => wanted.Contains(d) && !result.Contains(d)));
            return result;
        }

        private static IEnumerable<NamedBuildTarget> Targets
        {
            get
            {
                var seen = new HashSet<string>();

                foreach (FieldInfo field in typeof(BuildTargetGroup).GetFields(BindingFlags.Public | BindingFlags.Static))
                {
                    if (field.IsDefined(typeof(ObsoleteAttribute), false))
                    {
                        continue;
                    }

                    var group = (BuildTargetGroup)field.GetValue(null);

                    if (group == BuildTargetGroup.Unknown)
                    {
                        continue;
                    }

                    NamedBuildTarget target;

                    try
                    {
                        target = NamedBuildTarget.FromBuildTargetGroup(group);
                    }
                    catch (Exception)
                    {
                        continue;
                    }

                    if (seen.Add(target.TargetName))
                    {
                        yield return target;
                    }
                }
            }
        }

        private static void OnCompilationFinished(object context) => EditorApplication.delayCall += () => Sync();

        private sealed class AsmdefWatcher : AssetPostprocessor
        {
            private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
            {
                if (imported.Concat(deleted).Concat(moved).Concat(movedFrom)
                    .Any(p => p.EndsWith(".asmdef", StringComparison.OrdinalIgnoreCase)))
                {
                    EditorApplication.delayCall += () => Sync();
                }
            }
        }
    }
}
