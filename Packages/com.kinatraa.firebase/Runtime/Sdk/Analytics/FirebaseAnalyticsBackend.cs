using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Scripting;
using Parameter = Firebase.Analytics.Parameter;
using SdkAnalytics = Firebase.Analytics.FirebaseAnalytics;

[assembly: AlwaysLinkAssembly]

namespace kinatraa.Firebase.Sdk
{
    internal sealed class FirebaseAnalyticsBackend : IAnalyticsBackend
    {
        [Preserve]
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void Register() => Analytics.Register(new FirebaseAnalyticsBackend());

        public void LogEvent(string name, IReadOnlyList<KeyValuePair<string, object>> parameters)
        {
            if (parameters.Count == 0)
            {
                SdkAnalytics.LogEvent(name);
                return;
            }

            SdkAnalytics.LogEvent(name, parameters.Select(ToParameter).ToArray());
        }

        public void SetUserProperty(string name, string value) => SdkAnalytics.SetUserProperty(name, value);

        public void SetUserId(string userId) => SdkAnalytics.SetUserId(userId);

        public void SetCollectionEnabled(bool enabled) => SdkAnalytics.SetAnalyticsCollectionEnabled(enabled);

        // Analytics.Convert only produces string, long and double values.
        private static Parameter ToParameter(KeyValuePair<string, object> parameter)
        {
            switch (parameter.Value)
            {
                case long l:
                    return new Parameter(parameter.Key, l);
                case double d:
                    return new Parameter(parameter.Key, d);
                default:
                    return new Parameter(parameter.Key, parameter.Value as string ?? string.Empty);
            }
        }
    }
}
