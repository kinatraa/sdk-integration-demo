# Basic Usage sample

`FirebaseExample`: IMGUI buttons for Analytics, Crashlytics and Remote Config, so it needs no UI package.

| Button / moment | Shows |
|---|---|
| Awake | `RemoteConfig.SetDefaults`, real-time updates, an event logged before `FirebaseServices.Init` (queued) |
| Analytics buttons | `Analytics.LogEvent` with one or several parameters, `Analytics.SetUserProperty` |
| Crashlytics button | `Crashlytics.Log`, `SetCustomKey`, `RecordException` (non-fatal) |
| Remote Config: fetch now | `RemoteConfig.Fetch` with `MinimumFetchInterval = TimeSpan.Zero` |
| Labels | `RemoteConfig.GetString` / `GetInt` / `GetBool`, `FirebaseServices.IsReady` |

## Run it

Add `FirebaseExample` to an empty GameObject and press Play. Without the Firebase SDK, or without
`google-services.json` / `GoogleService-Info.plist` in `Assets`, Firebase reports unavailable and the calls are logged
to the Console; the Remote Config labels show the defaults.

On a device with your Firebase project's config files, events appear in the Firebase console's DebugView (enable debug
mode for the device), non-fatal reports in Crashlytics, and Remote Config values once published.
