using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

namespace kinatraa.Firebase
{
    /// <summary>Google Analytics for Firebase (com.google.firebase.analytics).</summary>
    /// <remarks>
    /// Event names, parameter names and user property names are checked against Firebase's naming rules and a warning
    /// is logged when one is broken; the call is still sent, as Firebase decides what it drops.
    /// </remarks>
    public static class Analytics
    {
        /// <summary>Firebase's maximum number of parameters per event.</summary>
        public const int MaxParameters = 25;

        /// <summary>Firebase's maximum length of event, parameter and user property names.</summary>
        public const int MaxNameLength = 40;

        // 1 to 40 letters, digits or underscores, starting with a letter.
        private static readonly Regex NamePattern = new Regex("^[A-Za-z][A-Za-z0-9_]{0,39}$");
        // Firebase's reference reserves "firebase_" for its own events.
        private static readonly string[] ReservedPrefixes = { "firebase_" };

        private static IAnalyticsBackend _sBackend;

        /// <summary>Logs an event without parameters.</summary>
        public static void LogEvent(string name) => LogEvent(name, (IDictionary<string, object>)null);

        /// <summary>Logs an event with one parameter.</summary>
        public static void LogEvent(string name, string parameter, object value) =>
            LogEvent(name, new Dictionary<string, object> { { parameter, value } });

        /// <summary>
        /// Logs an event. Parameter values may be strings, integers, floating-point numbers or bools (sent as 1 or 0);
        /// anything else is sent as its string form.
        /// </summary>
        public static void LogEvent(string name, IDictionary<string, object> parameters)
        {
            if (string.IsNullOrEmpty(name))
            {
                Debug.LogWarning(FirebaseServices.LogPrefix + "Analytics.LogEvent: the event name is empty; not sent.");
                return;
            }

            CheckName("event", name);
            List<KeyValuePair<string, object>> converted = Convert(parameters);

            if (converted.Count > MaxParameters)
            {
                Debug.LogWarning(FirebaseServices.LogPrefix +
                                 $"Event '{name}' has {converted.Count} parameters; Firebase keeps at most {MaxParameters}.");
            }

            foreach (KeyValuePair<string, object> parameter in converted)
            {
                CheckName("parameter", parameter.Key);
            }

            IAnalyticsBackend backend = _sBackend;
            FirebaseServices.Run(backend, () => backend.LogEvent(name, converted),
                () => $"Analytics.LogEvent {name} {string.Join(", ", converted.Select(p => p.Key + "=" + p.Value))}");
        }

        /// <summary>Sets a user property (register it in the Firebase console to see it in reports). Null clears it.
        /// </summary>
        public static void SetUserProperty(string name, string value)
        {
            CheckName("user property", name);
            IAnalyticsBackend backend = _sBackend;
            FirebaseServices.Run(backend, () => backend.SetUserProperty(name, value),
                () => $"Analytics.SetUserProperty {name}={value}");
        }

        /// <summary>Sets the user id. Null clears it.</summary>
        public static void SetUserId(string userId)
        {
            IAnalyticsBackend backend = _sBackend;
            FirebaseServices.Run(backend, () => backend.SetUserId(userId), () => "Analytics.SetUserId " + userId);
        }

        /// <summary>Turns Analytics collection on or off for this device.</summary>
        public static void SetCollectionEnabled(bool enabled)
        {
            IAnalyticsBackend backend = _sBackend;
            FirebaseServices.Run(backend, () => backend.SetCollectionEnabled(enabled),
                () => "Analytics.SetCollectionEnabled " + enabled);
        }

        internal static void Register(IAnalyticsBackend backend) => _sBackend = backend;

        internal static void ResetStatics() => _sBackend = null;

        /// <summary>Null when the name follows Firebase's rules, otherwise the problem.</summary>
        internal static string CheckNameRules(string name)
        {
            if (string.IsNullOrEmpty(name) || !NamePattern.IsMatch(name))
            {
                return $"must be 1 to {MaxNameLength} letters, digits or underscores, starting with a letter";
            }

            string prefix = ReservedPrefixes.FirstOrDefault(p => name.StartsWith(p, StringComparison.Ordinal));
            return prefix != null ? $"must not start with the reserved prefix '{prefix}'" : null;
        }

        internal static List<KeyValuePair<string, object>> Convert(IDictionary<string, object> parameters)
        {
            var converted = new List<KeyValuePair<string, object>>();

            if (parameters == null)
            {
                return converted;
            }

            foreach (KeyValuePair<string, object> parameter in parameters)
            {
                if (string.IsNullOrEmpty(parameter.Key))
                {
                    continue;
                }

                converted.Add(new KeyValuePair<string, object>(parameter.Key, ConvertValue(parameter.Value)));
            }

            return converted;
        }

        private static object ConvertValue(object value)
        {
            switch (value)
            {
                case null:
                    return string.Empty;
                case string s:
                    return s;
                case bool b:
                    return b ? 1L : 0L;
                case float _:
                case double _:
                case decimal _:
                    return System.Convert.ToDouble(value, CultureInfo.InvariantCulture);
                case byte _:
                case sbyte _:
                case short _:
                case ushort _:
                case int _:
                case uint _:
                case long _:
                    return System.Convert.ToInt64(value, CultureInfo.InvariantCulture);
                case Enum e:
                    return e.ToString();
                default:
                    return System.Convert.ToString(value, CultureInfo.InvariantCulture);
            }
        }

        private static void CheckName(string kind, string name)
        {
            string problem = CheckNameRules(name);

            if (problem != null)
            {
                Debug.LogWarning(FirebaseServices.LogPrefix + $"Analytics {kind} name '{name}' {problem}.");
            }
        }
    }
}
