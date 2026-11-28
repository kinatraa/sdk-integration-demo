# SDK Integration Demo

A Unity project that integrates **Firebase** (Analytics, Crashlytics, Remote Config), **Unity In-App Purchasing**,
**Google AdMob** and **AppLovin MAX**, with one screen of buttons to test each SDK. Every result is shown in the
on-screen log and in the device log (tag `[Demo]`).

| | |
|---|---|
| Unity | 6000.3.13f1, URP, Android (IL2CPP, ARM64), minimum API level 25 |
| Package name | `com.kinatraa.sdkintegrationdemo` |
| Scene | `Assets/Scenes/SdkTest.unity` |
| Code | `Assets/Scripts/SdkTestController.cs` |

## SDKs and how they are installed

| SDK | Version | Source |
|---|---|---|
| Firebase App, Analytics, Crashlytics, Remote Config | 14.2.0 | Google's tarballs (`KinatraaSDKs/`) |
| Unity In-App Purchasing | 5.6.0 | Unity registry |
| Google Mobile Ads | 11.7.0 | OpenUPM |
| AppLovin MAX | 8.7.0 | AppLovin's registry |
| External Dependency Manager | EDM4U 1.2.190, plus Unity's EDM from Google Mobile Ads | OpenUPM / Unity |

The SDKs are used through small wrapper packages (`com.kinatraa.firebase` 0.1.1, `com.kinatraa.inapppurchase` 0.1.0,
`com.kinatraa.admob` 0.1.2, `com.kinatraa.applovinmax` 0.1.1). The wrappers handle initialization, retries, reward and purchase
confirmation rules. `com.kinatraa.sdkinstaller` (Tools > kinatraa > SDK Installer) installed the SDKs and checks the
configuration.

All five are embedded in `Packages/` (their source at the versions above), so the project opens without access to any
other repository. The SDK integration code is in `Packages/com.kinatraa.*/Runtime`.

## Configuration

| SDK | Setting | Value |
|---|---|---|
| Firebase | `Assets/google-services.json` | Firebase project `sdk-integration-demo`, Android app `com.kinatraa.sdkintegrationdemo` |
| Firebase | Remote Config key | `welcome_message` (string). The in-app default is "Hello from the in-app default". |
| Android | Gradle templates | Custom main, properties and settings templates in `Assets/Plugins/Android` (the dependency managers fill them) |
| AdMob | App ID (Assets > Google Mobile Ads > Settings) | Google's sample app ID `ca-app-pub-3940256099942544~3347511713` |
| AdMob | Ad units | Google's test ad units for interstitial, rewarded, app open and adaptive banner |
| IAP | Products | `coins_100` (consumable), `remove_ads` (non-consumable) |
| AppLovin MAX | SDK key, ad units | Not set (no AppLovin account), see below |

## Buttons

| Section | Buttons |
|---|---|
| Firebase | Analytics: log event, user property · Crashlytics: non-fatal, crash app · Remote Config: fetch |
| In-App Purchase | Buy 100 coins, Buy Remove Ads, Restore purchases |
| AdMob | Interstitial, Rewarded (+10 coins), App open, Show / hide banner (bottom) |
| AppLovin MAX | Interstitial, Rewarded (+10 coins), App open, Show / hide banner (top), Mediation Debugger |

Each section has a live status line: SDK ready, ad formats loaded, store ready, coins, Remote Config value.

## How to test

### Firebase (Android device)
1. Turn on DebugView for the app: `adb shell setprop debug.firebase.analytics.app com.kinatraa.sdkintegrationdemo`.
2. Open the app and wait for "Firebase ready." in the log.
3. **Analytics: log event** and **user property**: the `demo_button` event and `tester_type` appear in Firebase > Analytics > DebugView.
4. **Crashlytics: non-fatal**, then **crash app**, then open the app again: both reports appear in Firebase > Crashlytics.
5. In Firebase > Remote Config, add `welcome_message` and publish. **Remote Config: fetch** shows the new value.

### AdMob (Android device or Editor)
Every format shows Google's test ads. Rewarded adds 10 coins only when AdMob reports the reward.

### In-App Purchase
- **Editor:** Unity IAP's fake store (Unity's sandbox) runs the whole flow: products and prices, purchase, the
  purchase being granted and confirmed, restore. Remove Ads stays owned; coins add up.
- **Device:** the products must exist in Google Play Console and the build must be on a test track (Internal
  testing) with a license tester. This project has no Play Console account, so device purchases were not tested.

### AppLovin MAX
- **Editor:** the real MAX SDK initializes and AppLovin's placeholder ads are shown for every format. Every callback
  (loaded, displayed, hidden, reward) runs through the same code as on a device.
- **Device:** needs an AppLovin account, which this project does not have. To switch to live test ads with no code
  change:
  1. AppLovin dashboard: copy the SDK key (Account > General > Keys) into AppLovin > Integration Manager > SDK Key.
  2. MAX > Mediation > Manage > Ad Units: create Android ad units for `com.kinatraa.sdkintegrationdemo`.
  3. Put their IDs on the `SDK Test` object in the scene (MAX fields). Optionally add your device's advertising ID
     to receive test ads.
  4. On the device, **Mediation Debugger** > a network > Test Ad > Enable, then restart the app.

## What was verified

A Play Mode run pressed every button in the Unity Editor, closing each ad the way a tester would. The log showed:

| SDK | Result in the Editor |
|---|---|
| Firebase | "Firebase ready." Event, user property and non-fatal exception sent. Remote Config fetched and activated (in-app default shown until the key is published in the console). |
| IAP (fake store) | Products and prices loaded. `coins_100` and `remove_ads` purchased, granted and confirmed. Remove Ads stays owned. |
| AdMob (Google's Editor placeholder ads) | Interstitial, rewarded (reward granted), app open: opened and closed. Paid event received. Banner shown and hidden. Each format reloaded after showing. |
| AppLovin MAX (AppLovin's Editor placeholder ads) | Interstitial, rewarded (reward granted), app open: opened and closed. Banner shown and hidden. Mediation Debugger called. Each format reloaded after showing. |

The Android APK (IL2CPP, ARM64) builds. During the build the AppLovin plugin logs one expected error: its Quality
Service needs the SDK key.

### On a device (Pixel 8a, Android 17)

| SDK | Result, from the app's log (`adb logcat`) and the screen |
|---|---|
| Firebase Analytics | `demo_opened` and `demo_button` uploaded in DebugView mode, Google Analytics answered HTTP 204. |
| Firebase Crashlytics | Non-fatal exception and native crash (SIGSEGV) sent on the next launch, Crashlytics answered HTTP 200. |
| Firebase Remote Config | The value published in the console (`welcome_message`) is shown after fetch. |
| AdMob | Interstitial, rewarded and app open loaded at startup; Google's interstitial test ad shown and closed, paid event received. |
| IAP | Store unavailable: the products are not in Google Play Console (no Play Console account). |
| AppLovin MAX | Not started: no AppLovin SDK key or ad units. |

Analytics and Crashlytics send nothing from the Unity Editor: Firebase runs them only on Android and iOS (Firebase's
desktop support covers Remote Config but not these two). Test them on a device.

On Android, Restore does nothing: Google Play returns owned items by itself when the store connects. The Restore
button is for Apple's App Store.

## Build

File > Build Profiles > Android > Build, or the APK in `Builds/Android/`.
