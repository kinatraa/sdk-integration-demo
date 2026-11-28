using System;
using System.Collections.Generic;
using UnityEngine;

namespace kinatraa.AppLovinMax
{
    /// <summary>
    /// The simulation used when the AppLovin MAX plugin is not installed: in the Editor it simulates ads so the game
    /// flow can be tested; in player builds nothing loads, so no ad is shown and rewarded ads grant nothing.
    /// Reset at the start of every play session.
    /// </summary>
    public static class MaxSimulation
    {
        /// <summary>Simulate ads. Default: true in the Editor, false in player builds.</summary>
        public static bool SimulateAds { get; set; } = Application.isEditor;

        /// <summary>How long a simulated ad stays on screen, in real-time seconds.</summary>
        public static float SimulatedAdSeconds { get; set; } = 1f;

        /// <summary>Whether a simulated rewarded ad grants the reward.</summary>
        public static bool SimulateRewardGranted { get; set; } = true;

        /// <summary>Whether simulated loads fail (to test the retries and "no ad" paths).</summary>
        public static bool SimulateNoFill { get; set; }

        internal static void Reset()
        {
            SimulateAds = Application.isEditor;
            SimulatedAdSeconds = 1f;
            SimulateRewardGranted = true;
            SimulateNoFill = false;
        }
    }

    internal sealed class NullMaxBackend : IMaxBackend
    {
        private readonly HashSet<MaxFormat> _loaded = new HashSet<MaxFormat>();

        public bool CanLoad => MaxSimulation.SimulateAds;

        public event Action<bool> AppStateChanged { add { } remove { } }

        public event Action<MaxAdRevenue> Paid { add { } remove { } }

        public void Initialize(Action onDone) => onDone();

        public void Load(MaxFormat format, string adUnitId, Action<bool, string> onLoaded)
        {
            if (!MaxSimulation.SimulateAds)
            {
                onLoaded(false, "AppLovin MAX plugin not installed");
                return;
            }

            if (MaxSimulation.SimulateNoFill)
            {
                onLoaded(false, "simulated no fill");
                return;
            }

            _loaded.Add(format);
            onLoaded(true, null);
        }

        public bool CanShow(MaxFormat format) => _loaded.Contains(format);

        public void Show(MaxFormat format, AdEvents events)
        {
            _loaded.Remove(format);
            MaxAds.Log($"Simulated {format} ad for {MaxSimulation.SimulatedAdSeconds:0.#} s.");
            events.Opened();
            MaxAds.Schedule(MaxSimulation.SimulatedAdSeconds, () =>
            {
                if (format == MaxFormat.Rewarded && MaxSimulation.SimulateRewardGranted)
                {
                    events.Rewarded();
                }

                events.Closed();
            });
        }

        public void Destroy(MaxFormat format) => _loaded.Remove(format);

        public void ShowBanner(string adUnitId, BannerPosition position, Action<bool, string> onLoaded)
        {
            if (MaxSimulation.SimulateAds)
            {
                MaxAds.Log("Simulated banner at the " + position.ToString().ToLowerInvariant() + ".");
            }

            onLoaded(MaxSimulation.SimulateAds, MaxSimulation.SimulateAds ? null : "AppLovin MAX plugin not installed");
        }

        public void HideBanner()
        {
        }
    }
}
