using System;
using System.Collections.Generic;
using UnityEngine;

namespace kinatraa.AdMob
{
    /// <summary>
    /// The simulation used when the Google Mobile Ads SDK is not installed: in the Editor it simulates ads so the game
    /// flow can be tested; in player builds nothing loads, so no ad is shown and rewarded ads grant nothing.
    /// Reset at the start of every play session.
    /// </summary>
    public static class AdMobSimulation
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

    internal sealed class NullAdMobBackend : IAdMobBackend
    {
        private readonly HashSet<AdMobFormat> _loaded = new HashSet<AdMobFormat>();

        public bool CanLoad => AdMobSimulation.SimulateAds;

        public event Action<bool> AppStateChanged { add { } remove { } }

        public event Action<AdRevenue> Paid { add { } remove { } }

        public void Initialize(Action onDone) => onDone();

        public void Load(AdMobFormat format, string adUnitId, Action<bool, string> onLoaded)
        {
            if (!AdMobSimulation.SimulateAds)
            {
                onLoaded(false, "Google Mobile Ads SDK not installed");
                return;
            }

            if (AdMobSimulation.SimulateNoFill)
            {
                onLoaded(false, "simulated no fill");
                return;
            }

            _loaded.Add(format);
            onLoaded(true, null);
        }

        public bool CanShow(AdMobFormat format) => _loaded.Contains(format);

        public void Show(AdMobFormat format, AdEvents events)
        {
            _loaded.Remove(format);
            AdMobAds.Log($"Simulated {format} ad for {AdMobSimulation.SimulatedAdSeconds:0.#} s.");
            events.Opened();
            AdMobAds.Schedule(AdMobSimulation.SimulatedAdSeconds, () =>
            {
                if (format == AdMobFormat.Rewarded && AdMobSimulation.SimulateRewardGranted)
                {
                    events.Rewarded();
                }

                events.Closed();
            });
        }

        public void Destroy(AdMobFormat format) => _loaded.Remove(format);

        public void ShowBanner(string adUnitId, BannerPosition position, Action<bool, string> onLoaded)
        {
            if (AdMobSimulation.SimulateAds)
            {
                AdMobAds.Log("Simulated banner at the " + position.ToString().ToLowerInvariant() + ".");
            }

            onLoaded(AdMobSimulation.SimulateAds, AdMobSimulation.SimulateAds ? null : "Google Mobile Ads SDK not installed");
        }

        public void HideBanner()
        {
        }
    }
}
