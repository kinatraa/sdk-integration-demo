using System;
using System.Collections.Generic;
using UnityEngine;

namespace kinatraa.Firebase
{
    /// <summary>
    /// Starts Firebase once for <see cref="Analytics"/>, <see cref="Crashlytics"/> and <see cref="RemoteConfig"/>.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item><description>Call <see cref="Init"/> as early as possible. Calls made before it completes are queued and
    /// sent once Firebase is ready (up to <see cref="MaxQueuedCalls"/>), or dropped if Firebase is unavailable.
    /// </description></item>
    /// <item><description>Each product works only when its Firebase SDK is installed (see
    /// <see cref="IsSdkInstalled"/>); otherwise its calls are logged in the Editor and ignored in builds.</description></item>
    /// <item><description>Main thread only. Static state is reset at the start of every play session.</description></item>
    /// </list>
    /// </remarks>
    public static class FirebaseServices
    {
        internal const string LogPrefix = "[kinatraa.Firebase] ";

        /// <summary>Calls queued before <see cref="Init"/> completes, beyond which the oldest are dropped.</summary>
        public const int MaxQueuedCalls = 500;

        private static readonly Queue<Action> _sQueue = new Queue<Action>();
        private static IAppBackend _sApp;
        private static Action<bool> _sPendingInit;
        private static State _sState;

        private enum State
        {
            NotStarted,
            Starting,
            Ready,
            Unavailable,
        }

        /// <summary>Whether calls are logged to the Console when no Firebase SDK handles them. Default: Editor only.
        /// </summary>
        public static bool LogCalls { get; set; } = Application.isEditor;

        /// <summary>True once Firebase is initialized and usable.</summary>
        public static bool IsReady => _sState == State.Ready;

        /// <summary>True once <see cref="Init"/> completed, successfully or not.</summary>
        public static bool IsInitialized => _sState == State.Ready || _sState == State.Unavailable;

        /// <summary>True when the Firebase App SDK (com.google.firebase.app) is installed and compiled for this
        /// build.</summary>
        public static bool IsSdkInstalled => _sApp != null;

        /// <summary>
        /// Checks Google Play services (fixing them when possible) and initializes Firebase.
        /// <paramref name="onReady"/> receives false when Firebase is unavailable (SDK not installed, Google Play
        /// services missing or outdated, config file missing). Calling it again only waits for the same start.
        /// </summary>
        public static void Init(Action<bool> onReady = null)
        {
            if (IsInitialized)
            {
                SafeInvoke(onReady, IsReady);
                return;
            }

            _sPendingInit += onReady;

            if (_sState == State.Starting)
            {
                return;
            }

            _sState = State.Starting;

            if (_sApp == null)
            {
                if (LogCalls)
                {
                    Debug.Log(LogPrefix + "Firebase SDK not installed: calls are logged only.");
                }

                Complete(false);
                return;
            }

            try
            {
                _sApp.Init((ok, error) =>
                {
                    if (!ok)
                    {
                        Debug.LogError(LogPrefix + "Firebase is not available: " + error);
                    }

                    Complete(ok);
                });
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                Complete(false);
            }
        }

        internal static void RegisterApp(IAppBackend backend) => _sApp = backend;

        /// <summary>Runs <paramref name="call"/> now when Firebase is ready, queues it while it starts, drops it when
        /// unavailable. <paramref name="describe"/> is logged instead when nothing handles the call.</summary>
        internal static void Run(object backend, Action call, Func<string> describe)
        {
            switch (_sState)
            {
                case State.Ready when backend != null:
                    Invoke(call);
                    return;
                case State.NotStarted when backend != null:
                case State.Starting when backend != null:
                    if (_sQueue.Count >= MaxQueuedCalls)
                    {
                        _sQueue.Dequeue();
                    }

                    _sQueue.Enqueue(call);
                    return;
            }

            if (LogCalls)
            {
                Debug.Log(LogPrefix + describe());
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void ResetStatics()
        {
            _sQueue.Clear();
            _sApp = null;
            _sPendingInit = null;
            _sState = State.NotStarted;
            LogCalls = Application.isEditor;
            Analytics.ResetStatics();
            Crashlytics.ResetStatics();
            RemoteConfig.ResetStatics();
        }

        private static void Complete(bool ready)
        {
            _sState = ready ? State.Ready : State.Unavailable;

            if (ready)
            {
                Crashlytics.OnAppReady();
                RemoteConfig.OnAppReady();
            }

            while (_sQueue.Count > 0)
            {
                Action call = _sQueue.Dequeue();

                if (ready)
                {
                    Invoke(call);
                }
            }

            Action<bool> pending = _sPendingInit;
            _sPendingInit = null;
            SafeInvoke(pending, ready);
        }

        private static void Invoke(Action call)
        {
            try
            {
                call();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }

        internal static void SafeInvoke<T>(Action<T> callback, T value)
        {
            if (callback == null)
            {
                return;
            }

            foreach (Delegate handler in callback.GetInvocationList())
            {
                try
                {
                    ((Action<T>)handler)(value);
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception);
                }
            }
        }
    }
}
