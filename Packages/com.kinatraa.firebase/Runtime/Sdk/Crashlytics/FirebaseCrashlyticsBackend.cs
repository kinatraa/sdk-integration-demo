using System;
using UnityEngine;
using UnityEngine.Scripting;
using SdkCrashlytics = Firebase.Crashlytics.Crashlytics;

[assembly: AlwaysLinkAssembly]

namespace kinatraa.Firebase.Sdk
{
    internal sealed class FirebaseCrashlyticsBackend : ICrashlyticsBackend
    {
        [Preserve]
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void Register() => Crashlytics.Register(new FirebaseCrashlyticsBackend());

        // Crashlytics starts with the default FirebaseApp (Firebase's Unity guide).
        public void OnAppReady(bool reportUncaughtExceptionsAsFatal) =>
            SdkCrashlytics.ReportUncaughtExceptionsAsFatal = reportUncaughtExceptionsAsFatal;

        public void Log(string message) => SdkCrashlytics.Log(message);

        public void SetCustomKey(string key, string value) => SdkCrashlytics.SetCustomKey(key, value);

        public void SetUserId(string userId) => SdkCrashlytics.SetUserId(userId);

        public void RecordException(Exception exception) => SdkCrashlytics.LogException(exception);

        public void SetCollectionEnabled(bool enabled) => SdkCrashlytics.IsCrashlyticsCollectionEnabled = enabled;
    }
}
