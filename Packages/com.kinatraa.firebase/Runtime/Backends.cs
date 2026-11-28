using System;
using System.Collections.Generic;

namespace kinatraa.Firebase
{
    // Implemented by the kinatraa.Firebase.Sdk.* assemblies, which compile only when the matching Firebase SDK is
    // installed and register themselves at startup. Without them the facades log calls (Editor) or do nothing.

    internal interface IAppBackend
    {
        /// <summary>Checks and fixes Google Play services, then creates the default app. Reports true when Firebase
        /// can be used; on the main thread.</summary>
        void Init(Action<bool, string> onDone);
    }

    internal interface IAnalyticsBackend
    {
        /// <summary>Values are string, long or double (converted by <see cref="Analytics"/>).</summary>
        void LogEvent(string name, IReadOnlyList<KeyValuePair<string, object>> parameters);

        void SetUserProperty(string name, string value);
        void SetUserId(string userId);
        void SetCollectionEnabled(bool enabled);
    }

    internal interface ICrashlyticsBackend
    {
        void OnAppReady(bool reportUncaughtExceptionsAsFatal);
        void Log(string message);
        void SetCustomKey(string key, string value);
        void SetUserId(string userId);
        void RecordException(Exception exception);
        void SetCollectionEnabled(bool enabled);
    }

    internal interface IRemoteConfigBackend
    {
        void SetDefaults(IDictionary<string, object> defaults, Action onDone);

        /// <summary>Fetches when the cached values are older than <paramref name="cacheExpiration"/>, then activates.
        /// Reports success on the main thread.</summary>
        void FetchAndActivate(TimeSpan cacheExpiration, Action<bool> onDone);

        /// <summary>False when the key has neither a remote nor a default value.</summary>
        bool TryGetString(string key, out string value);

        /// <summary>Listens for real-time updates; <paramref name="onActivated"/> receives the updated keys after they
        /// were activated, on the main thread.</summary>
        void ListenForUpdates(Action<IReadOnlyCollection<string>> onActivated);
    }
}
