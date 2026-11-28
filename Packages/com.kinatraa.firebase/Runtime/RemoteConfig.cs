using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace kinatraa.Firebase
{
    /// <summary>Firebase Remote Config (com.google.firebase.remote-config).</summary>
    /// <remarks>
    /// Getters always answer: the activated remote value, else the default given to <see cref="SetDefaults"/>, else
    /// the fallback passed to the getter. They work before <see cref="FirebaseServices.Init"/> and without the SDK.
    /// </remarks>
    public static class RemoteConfig
    {
        private static readonly Dictionary<string, object> _sDefaults = new Dictionary<string, object>();
        private static IRemoteConfigBackend _sBackend;
        private static bool _sListening;

        /// <summary>
        /// Fetch only when the cached values are older than this. Firebase's default is 12 hours, fine for production;
        /// use <see cref="TimeSpan.Zero"/> while developing.
        /// </summary>
        public static TimeSpan MinimumFetchInterval { get; set; } = TimeSpan.FromHours(12);

        /// <summary>
        /// Listen for real-time updates once Firebase is ready: values published in the console are fetched, activated
        /// and reported by <see cref="Updated"/> without calling <see cref="Fetch"/>. Set before Init. Default: false.
        /// </summary>
        public static bool RealtimeUpdates { get; set; }

        /// <summary>Raised after new values were activated: with the changed keys for a real-time update, with an empty
        /// collection after <see cref="Fetch"/> (re-read every value you use).</summary>
        public static event Action<IReadOnlyCollection<string>> Updated;

        /// <summary>Sets in-app defaults (strings, numbers, bools), merged with earlier ones.</summary>
        public static void SetDefaults(IDictionary<string, object> defaults)
        {
            if (defaults == null)
            {
                return;
            }

            foreach (KeyValuePair<string, object> pair in defaults)
            {
                if (!string.IsNullOrEmpty(pair.Key))
                {
                    _sDefaults[pair.Key] = pair.Value;
                }
            }

            if (FirebaseServices.IsReady)
            {
                ApplyDefaults();
            }
        }

        /// <summary>
        /// Fetches new values (unless the cached ones are younger than <see cref="MinimumFetchInterval"/>) and
        /// activates them. <paramref name="onComplete"/> receives false when the fetch failed or Firebase is
        /// unavailable; the previous values stay active.
        /// </summary>
        public static void Fetch(Action<bool> onComplete = null)
        {
            IRemoteConfigBackend backend = _sBackend;

            if (backend == null || (FirebaseServices.IsInitialized && !FirebaseServices.IsReady))
            {
                if (FirebaseServices.LogCalls)
                {
                    Debug.Log(FirebaseServices.LogPrefix + "RemoteConfig.Fetch: no Firebase, defaults are used.");
                }

                FirebaseServices.SafeInvoke(onComplete, false);
                return;
            }

            bool done = false;
            FirebaseServices.Run(backend, () => backend.FetchAndActivate(MinimumFetchInterval, ok =>
            {
                if (done)
                {
                    return;
                }

                done = true;

                if (ok)
                {
                    FirebaseServices.SafeInvoke(Updated, (IReadOnlyCollection<string>)Array.Empty<string>());
                }

                FirebaseServices.SafeInvoke(onComplete, ok);
            }), () => "RemoteConfig.Fetch");
        }

        public static string GetString(string key, string fallback = "")
        {
            return TryGetRaw(key, out string value) ? value : fallback;
        }

        public static bool GetBool(string key, bool fallback = false)
        {
            if (!TryGetRaw(key, out string value))
            {
                return fallback;
            }

            switch (value.Trim().ToLowerInvariant())
            {
                case "1":
                case "true":
                case "t":
                case "yes":
                case "y":
                case "on":
                    return true;
                case "0":
                case "false":
                case "f":
                case "no":
                case "n":
                case "off":
                case "":
                    return false;
                default:
                    return fallback;
            }
        }

        public static long GetLong(string key, long fallback = 0)
        {
            if (!TryGetRaw(key, out string value))
            {
                return fallback;
            }

            if (long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out long result))
            {
                return result;
            }

            return double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double d)
                ? (long)d
                : fallback;
        }

        public static int GetInt(string key, int fallback = 0)
        {
            long value = GetLong(key, fallback);
            return value > int.MaxValue || value < int.MinValue ? fallback : (int)value;
        }

        public static double GetDouble(string key, double fallback = 0)
        {
            return TryGetRaw(key, out string value) &&
                   double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double result)
                ? result
                : fallback;
        }

        public static float GetFloat(string key, float fallback = 0f) => (float)GetDouble(key, fallback);

        internal static void Register(IRemoteConfigBackend backend) => _sBackend = backend;

        internal static void OnAppReady()
        {
            if (_sBackend == null)
            {
                return;
            }

            ApplyDefaults();

            if (RealtimeUpdates && !_sListening)
            {
                _sListening = true;

                try
                {
                    _sBackend.ListenForUpdates(keys => FirebaseServices.SafeInvoke(Updated, keys));
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception);
                }
            }
        }

        internal static void ResetStatics()
        {
            _sDefaults.Clear();
            _sBackend = null;
            _sListening = false;
            MinimumFetchInterval = TimeSpan.FromHours(12);
            RealtimeUpdates = false;
            Updated = null;
        }

        private static void ApplyDefaults()
        {
            if (_sDefaults.Count == 0)
            {
                return;
            }

            try
            {
                _sBackend.SetDefaults(new Dictionary<string, object>(_sDefaults), () => { });
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }

        private static bool TryGetRaw(string key, out string value)
        {
            value = null;

            if (string.IsNullOrEmpty(key))
            {
                return false;
            }

            if (_sBackend != null && FirebaseServices.IsReady)
            {
                try
                {
                    if (_sBackend.TryGetString(key, out value))
                    {
                        return true;
                    }
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception);
                }
            }

            if (_sDefaults.TryGetValue(key, out object fallback) && fallback != null)
            {
                value = fallback is IFormattable formattable
                    ? formattable.ToString(null, CultureInfo.InvariantCulture)
                    : fallback.ToString();
                return true;
            }

            return false;
        }
    }
}
