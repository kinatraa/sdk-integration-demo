using System;
using System.Collections.Generic;
using System.Linq;
using Firebase.Extensions;
using UnityEngine;
using UnityEngine.Scripting;
using ConfigUpdateEventArgs = Firebase.RemoteConfig.ConfigUpdateEventArgs;
using ConfigValue = Firebase.RemoteConfig.ConfigValue;
using SdkRemoteConfig = Firebase.RemoteConfig.FirebaseRemoteConfig;
using ValueSource = Firebase.RemoteConfig.ValueSource;

[assembly: AlwaysLinkAssembly]

namespace kinatraa.Firebase.Sdk
{
    /// <summary>Remote Config through FirebaseRemoteConfig.DefaultInstance, following Firebase's Unity guide: defaults,
    /// FetchAsync(cache expiration), then ActivateAsync; real-time updates through OnConfigUpdateListener.</summary>
    internal sealed class FirebaseRemoteConfigBackend : IRemoteConfigBackend
    {
        private Action<IReadOnlyCollection<string>> _onUpdate;

        [Preserve]
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void Register() => RemoteConfig.Register(new FirebaseRemoteConfigBackend());

        public void SetDefaults(IDictionary<string, object> defaults, Action onDone)
        {
            SdkRemoteConfig.DefaultInstance.SetDefaultsAsync(defaults).ContinueWithOnMainThread(_ => onDone());
        }

        public void FetchAndActivate(TimeSpan cacheExpiration, Action<bool> onDone)
        {
            SdkRemoteConfig config = SdkRemoteConfig.DefaultInstance;
            config.FetchAsync(cacheExpiration).ContinueWithOnMainThread(fetch =>
            {
                if (fetch.IsFaulted || fetch.IsCanceled)
                {
                    Debug.LogWarning(FirebaseServices.LogPrefix + "Remote Config fetch failed: " +
                                     (fetch.Exception?.GetBaseException().Message ?? "cancelled"));
                    onDone(false);
                    return;
                }

                // Fetched values are only used after ActivateAsync.
                config.ActivateAsync().ContinueWithOnMainThread(activate =>
                    onDone(!activate.IsFaulted && !activate.IsCanceled));
            });
        }

        public bool TryGetString(string key, out string value)
        {
            ConfigValue config = SdkRemoteConfig.DefaultInstance.GetValue(key);

            if (config.Source == ValueSource.StaticValue)
            {
                value = null;
                return false;
            }

            value = config.StringValue;
            return true;
        }

        public void ListenForUpdates(Action<IReadOnlyCollection<string>> onActivated)
        {
            _onUpdate = onActivated;
            SdkRemoteConfig.DefaultInstance.OnConfigUpdateListener += OnConfigUpdate;
        }

        private void OnConfigUpdate(object sender, ConfigUpdateEventArgs args)
        {
            if (args.Error != default)
            {
                Debug.LogWarning(FirebaseServices.LogPrefix + "Remote Config real-time update error: " + args.Error);
                return;
            }

            List<string> keys = args.UpdatedKeys?.ToList() ?? new List<string>();
            SdkRemoteConfig.DefaultInstance.ActivateAsync().ContinueWithOnMainThread(activate =>
            {
                if (!activate.IsFaulted && !activate.IsCanceled)
                {
                    _onUpdate?.Invoke(keys);
                }
            });
        }
    }
}
