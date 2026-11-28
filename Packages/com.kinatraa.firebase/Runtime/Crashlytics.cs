using System;
using UnityEngine;

namespace kinatraa.Firebase
{
    /// <summary>Firebase Crashlytics (com.google.firebase.crashlytics).</summary>
    /// <remarks>Crashlytics keeps at most 64 custom keys (1 kB each) and 64 kB of logs per session.</remarks>
    public static class Crashlytics
    {
        private static ICrashlyticsBackend _sBackend;

        /// <summary>
        /// Report uncaught C# exceptions as fatal events (Firebase's recommended setting), applied when Firebase becomes
        /// ready. Default: true. Native crashes are always fatal.
        /// </summary>
        public static bool ReportUncaughtExceptionsAsFatal { get; set; } = true;

        /// <summary>Adds a line to the logs attached to the next crash or non-fatal report.</summary>
        public static void Log(string message)
        {
            ICrashlyticsBackend backend = _sBackend;
            FirebaseServices.Run(backend, () => backend.Log(message ?? string.Empty), () => "Crashlytics.Log " + message);
        }

        /// <summary>Sets a key attached to the reports.</summary>
        public static void SetCustomKey(string key, string value)
        {
            if (string.IsNullOrEmpty(key))
            {
                Debug.LogWarning(FirebaseServices.LogPrefix + "Crashlytics.SetCustomKey: the key is empty.");
                return;
            }

            ICrashlyticsBackend backend = _sBackend;
            FirebaseServices.Run(backend, () => backend.SetCustomKey(key, value ?? string.Empty),
                () => $"Crashlytics.SetCustomKey {key}={value}");
        }

        /// <summary>Sets the user id attached to the reports. An empty string clears it.</summary>
        public static void SetUserId(string userId)
        {
            ICrashlyticsBackend backend = _sBackend;
            FirebaseServices.Run(backend, () => backend.SetUserId(userId ?? string.Empty),
                () => "Crashlytics.SetUserId " + userId);
        }

        /// <summary>Reports a caught exception as a non-fatal event.</summary>
        public static void RecordException(Exception exception)
        {
            if (exception == null)
            {
                return;
            }

            ICrashlyticsBackend backend = _sBackend;
            FirebaseServices.Run(backend, () => backend.RecordException(exception),
                () => "Crashlytics.RecordException " + exception.GetType().Name + ": " + exception.Message);
        }

        /// <summary>Turns crash collection on or off (it is on by default).</summary>
        public static void SetCollectionEnabled(bool enabled)
        {
            ICrashlyticsBackend backend = _sBackend;
            FirebaseServices.Run(backend, () => backend.SetCollectionEnabled(enabled),
                () => "Crashlytics.SetCollectionEnabled " + enabled);
        }

        internal static void Register(ICrashlyticsBackend backend) => _sBackend = backend;

        internal static void OnAppReady()
        {
            if (_sBackend == null)
            {
                return;
            }

            try
            {
                _sBackend.OnAppReady(ReportUncaughtExceptionsAsFatal);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }

        internal static void ResetStatics()
        {
            _sBackend = null;
            ReportUncaughtExceptionsAsFatal = true;
        }
    }
}
