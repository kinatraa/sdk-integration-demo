# Getting started

## 1. Install

1. Add this package from its git URL: `https://github.com/kinatraa/com.kinatraa.firebase.git#0.1.1`.
2. Install the Firebase Unity SDK products you use (App plus Analytics, Crashlytics, Remote Config), as tarballs or
   `.unitypackage`s from Firebase's Unity download page. The package detects them by itself.
3. Put `google-services.json` and `GoogleService-Info.plist` in `Assets`.
4. Android with Unity 6: in Player Settings > Android > Publishing Settings, enable the custom main Gradle, Gradle
   properties and Gradle settings templates, so EDM4U can add Firebase's Android libraries.

## 2. Start Firebase

```csharp
FirebaseServices.Init(ready => Debug.Log("Firebase ready: " + ready));
```

Call it as early as possible. You can log events, Crashlytics breadcrumbs and read Remote Config right away: calls are
queued until Firebase is ready, and Remote Config answers with your defaults meanwhile.

## 3. Use the products

| When | Call |
|---|---|
| Something happened | `Analytics.LogEvent("level_end", "level", 3)` |
| A player trait | `Analytics.SetUserProperty("player_type", "whale")` (register it in the Firebase console) |
| Breadcrumb before a crash | `Crashlytics.Log("Opened shop")` |
| A caught exception | `Crashlytics.RecordException(e)` |
| A tunable value | `RemoteConfig.SetDefaults(...)` once, `RemoteConfig.Fetch()` after `Init`, `RemoteConfig.GetInt("starting_lives")` |

While developing, set `RemoteConfig.MinimumFetchInterval = TimeSpan.Zero` to fetch on every call; keep the 12-hour
default in production.

## 4. Try it

Import the **Basic Usage** sample, add `FirebaseExample` to a GameObject and press Play. Without the SDK or the
config files, the calls are logged to the Console.
