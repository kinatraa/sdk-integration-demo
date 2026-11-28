# kinatraa Firebase

A small, safe API over the [Firebase Unity SDK](https://firebase.google.com/docs/unity/setup) for **Analytics**,
**Crashlytics** and **Remote Config**.

- One `FirebaseServices.Init` that runs Firebase's dependency check (Google Play services) and reports whether
  Firebase can be used.
- Calls made before Firebase is ready are queued and sent once it is (or dropped if it is unavailable), so you can log
  from the first frame.
- Analytics event, parameter and user property names are checked against Firebase's naming rules (a warning, the call
  is still sent); parameter values of any common type are converted.
- Remote Config getters always answer (remote value, then your defaults, then the fallback), also offline and
  without the SDK; fetch with a minimum interval; optional real-time updates.
- Each product works only when its official Firebase SDK is installed. **No Firebase files are bundled.** Without an
  SDK, calls are logged in the Editor and ignored in builds, so the game code never needs `#if`.

Package: `com.kinatraa.firebase`. Namespace: `kinatraa.Firebase`. Unity 2022.3 or newer.

## Requirements and tested versions

| | Version |
|---|---|
| Unity | 2022.3 or newer (Firebase supports Unity 2022 LTS and later). Tested on 6000.3.13f1 and 2022.3.62f2. |
| Firebase Unity SDK | 14.2.0: `com.google.firebase.app` and any of `analytics`, `crashlytics`, `remote-config`. |
| Platforms | Firebase: Android API 24+, iOS 15+. |

## Install

1. This package: Package Manager > **+** > *Add package from git URL*:

   ```
   https://github.com/kinatraa/com.kinatraa.firebase.git#0.1.1
   ```

2. The Firebase Unity SDK, either way (both are detected):
   - **Tarballs**: download `com.google.firebase.app` and the products you use from Firebase's
     [Unity download page](https://firebase.google.com/download/unity), then Package Manager > **+** > *Add package
     from tarball* (App first). They need `com.google.external-dependency-manager` (EDM4U), also as a tarball.
   - **.unitypackage**: import `FirebaseApp.unitypackage` and the products' packages from the Firebase SDK zip.
3. Put `google-services.json` (Android) and `GoogleService-Info.plist` (iOS) from your Firebase project in `Assets`.
4. **Android with Unity 6**: enable *Custom Main Gradle Template*, *Custom Gradle Properties Template* and *Custom
   Gradle Settings Template* (Player Settings > Android > Publishing Settings). EDM4U then writes Firebase's Android
   libraries into `mainTemplate.gradle`. Without them its fallback download step fails with Unity 6's JDK (seen in
   testing: "Could not initialize class org.codehaus.groovy.reflection.ReflectionCache").

The package's Editor script detects which Firebase DLLs are in the project and keeps one scripting define per product
(`KINATRAA_FIREBASE_APP`, `_ANALYTICS`, `_CRASHLYTICS`, `_REMOTECONFIG`) in sync for every build target. You never
set them yourself.

## Quick start

```csharp
using System.Collections.Generic;
using kinatraa.Firebase;
using UnityEngine;

public sealed class Boot : MonoBehaviour
{
    private void Awake()
    {
        RemoteConfig.SetDefaults(new Dictionary<string, object> { { "starting_lives", 3 }, { "event_on", false } });

        FirebaseServices.Init(ready =>
        {
            if (ready)
            {
                RemoteConfig.Fetch(ok => Debug.Log("Remote Config: " + RemoteConfig.GetInt("starting_lives")));
            }
        });

        Analytics.LogEvent("app_open");   // queued until Firebase is ready
    }

    public void OnLevelStart(int level) => Analytics.LogEvent("level_start", "level", level);

    public void OnLevelEnd(int level, bool won) =>
        Analytics.LogEvent("level_end", new Dictionary<string, object> { { "level", level }, { "success", won } });

    public void OnCaught(System.Exception e) => Crashlytics.RecordException(e);
}
```

## API

| Member | Notes |
|---|---|
| `FirebaseServices.Init(Action<bool> onReady = null)` | Dependency check, then the default app. `false` when Firebase is unavailable: SDK not installed, Google Play services missing or outdated, config file missing. |
| `FirebaseServices.IsReady` / `IsInitialized` / `IsSdkInstalled` | State. |
| `FirebaseServices.LogCalls` | Log calls nothing handles (default: Editor only). |
| `Analytics.LogEvent(name)` / `(name, parameter, value)` / `(name, IDictionary<string, object>)` | Strings, integers, floating-point numbers; bools are sent as 1 / 0. |
| `Analytics.SetUserProperty(name, value)` / `SetUserId(id)` / `SetCollectionEnabled(bool)` | |
| `Crashlytics.Log(message)` / `SetCustomKey(key, value)` / `SetUserId(id)` / `RecordException(e)` / `SetCollectionEnabled(bool)` | `RecordException` is a non-fatal report. |
| `Crashlytics.ReportUncaughtExceptionsAsFatal` | Default `true` (Firebase's recommendation), applied when Firebase is ready. |
| `RemoteConfig.SetDefaults(IDictionary<string, object>)` | Merged; work before `Init` and without the SDK. |
| `RemoteConfig.Fetch(Action<bool> onComplete = null)` | Fetches if the cache is older than `MinimumFetchInterval` (default 12 hours, Firebase's), then activates. |
| `RemoteConfig.GetString` / `GetBool` / `GetInt` / `GetLong` / `GetFloat` / `GetDouble(key, fallback)` | Remote value, else your default, else `fallback`. |
| `RemoteConfig.RealtimeUpdates` / `Updated` | Set `RealtimeUpdates = true` before `Init` to get published values without fetching; `Updated` is raised after each activation. |

Calls made before `Init` completes are queued (up to `FirebaseServices.MaxQueuedCalls`, the oldest dropped first).

## Naming rules checked

Event, parameter and user property names: 1 to 40 letters, digits or underscores, starting with a letter, not starting
with `firebase_`; at most 25 parameters per event. A broken rule logs a warning and the call is still sent.

## Not included

Cloud Messaging, Authentication, Firestore and the other Firebase products; analytics consent mode. Use the Firebase
SDK directly for them; it works next to this package.

## Tests

Add the package to `testables` in `Packages/manifest.json`:

```json
"testables": [ "com.kinatraa.firebase" ]
```

Edit Mode tests cover the queue, the product facades through fake backends and the define sync.

## What is not verified

See [Documentation~/Unverified.md](Documentation~/Unverified.md): nothing was sent to a real Firebase project.

## License

[MIT](LICENSE). The Firebase SDK keeps its own license.
