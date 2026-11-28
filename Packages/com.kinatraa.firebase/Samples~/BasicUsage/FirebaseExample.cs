using System;
using System.Collections.Generic;
using UnityEngine;

namespace kinatraa.Firebase.Samples
{
    /// <summary>
    /// Buttons for Analytics, Crashlytics and Remote Config. Without the Firebase SDK (or in the Editor without a
    /// config file) the calls are logged to the Console instead.
    /// </summary>
    public sealed class FirebaseExample : MonoBehaviour
    {
        private string _status = "Starting Firebase...";
        private int _level = 1;

        private void Awake()
        {
            // Defaults answer before Firebase is ready, offline, and without the SDK.
            RemoteConfig.SetDefaults(new Dictionary<string, object>
            {
                { "welcome_text", "Welcome!" },
                { "starting_lives", 3 },
                { "double_coins_event", false },
            });
            RemoteConfig.RealtimeUpdates = true;
            RemoteConfig.Updated += _ => _status = "Remote Config updated.";

            // Queued until Firebase is ready.
            Analytics.LogEvent("app_start");

            FirebaseServices.Init(ready =>
            {
                _status = ready ? "Firebase ready." : "Firebase unavailable (see the Console).";
                RemoteConfig.Fetch();
            });
        }

        private void OnGUI()
        {
            GUILayout.BeginArea(new Rect(10, 10, 440, Screen.height - 20));
            GUILayout.Label(_status);
            GUILayout.Label($"SDK installed: {FirebaseServices.IsSdkInstalled}   Ready: {FirebaseServices.IsReady}");
            GUILayout.Label($"welcome_text: {RemoteConfig.GetString("welcome_text")}");
            GUILayout.Label($"starting_lives: {RemoteConfig.GetInt("starting_lives")}   " +
                            $"double_coins_event: {RemoteConfig.GetBool("double_coins_event")}");

            if (GUILayout.Button($"Analytics: level_start (level {_level})"))
            {
                Analytics.LogEvent("level_start", "level", _level);
            }

            if (GUILayout.Button("Analytics: level_end, success"))
            {
                Analytics.LogEvent("level_end", new Dictionary<string, object> { { "level", _level }, { "success", true } });
                _level++;
            }

            if (GUILayout.Button("Analytics: user property 'player_type' = 'casual'"))
            {
                Analytics.SetUserProperty("player_type", "casual");
            }

            if (GUILayout.Button("Crashlytics: log + custom key + non-fatal exception"))
            {
                Crashlytics.Log("Pressed the test button");
                Crashlytics.SetCustomKey("level", _level.ToString());
                Crashlytics.RecordException(new InvalidOperationException("Test non-fatal exception"));
            }

            if (GUILayout.Button("Remote Config: fetch now"))
            {
                RemoteConfig.MinimumFetchInterval = TimeSpan.Zero;
                RemoteConfig.Fetch(ok => _status = ok ? "Fetched and activated." : "Fetch failed.");
            }

            GUILayout.EndArea();
        }
    }
}
