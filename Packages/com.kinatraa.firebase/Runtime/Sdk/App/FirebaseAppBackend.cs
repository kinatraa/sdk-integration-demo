using System;
using Firebase.Extensions;
using UnityEngine;
using UnityEngine.Scripting;
using DependencyStatus = Firebase.DependencyStatus;
using SdkApp = Firebase.FirebaseApp;

// Nothing references this assembly, so without this the managed code stripper removes it and Firebase never starts.
[assembly: AlwaysLinkAssembly]

namespace kinatraa.Firebase.Sdk
{
    /// <summary>Firebase App SDK: the dependency check from Firebase's Unity setup guide.</summary>
    internal sealed class FirebaseAppBackend : IAppBackend
    {
        [Preserve]
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void Register() => FirebaseServices.RegisterApp(new FirebaseAppBackend());

        public void Init(Action<bool, string> onDone)
        {
            SdkApp.CheckAndFixDependenciesAsync().ContinueWithOnMainThread(task =>
            {
                if (task.IsFaulted || task.IsCanceled)
                {
                    onDone(false, task.Exception?.GetBaseException().Message ?? "dependency check cancelled");
                    return;
                }

                if (task.Result != DependencyStatus.Available)
                {
                    onDone(false, "Could not resolve all Firebase dependencies: " + task.Result);
                    return;
                }

                try
                {
                    // Creates the default app from google-services.json / GoogleService-Info.plist.
                    SdkApp app = SdkApp.DefaultInstance;
                    onDone(app != null, app != null ? null : "no default FirebaseApp");
                }
                catch (Exception exception)
                {
                    onDone(false, exception.Message);
                }
            });
        }
    }
}
