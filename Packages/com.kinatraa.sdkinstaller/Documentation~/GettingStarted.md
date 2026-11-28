# Getting started

## 1. Install

1. Add this package from its git URL: `https://github.com/kinatraa/com.kinatraa.sdkinstaller.git#0.1.2`.
2. Add the kinatraa packages you use, for example `https://github.com/kinatraa/com.kinatraa.firebase.git#0.1.1`.

## 2. Install the SDKs

1. **Tools > kinatraa > SDK Installer > Open** (it opens by itself when an SDK is missing).
2. Press **Install / Repair**. The Firebase tarballs are downloaded first (about 65 MB), then the Package Manager
   resolves and the project recompiles once.
3. Press **Re-check**. Every SDK row is OK.

## 3. Finish the configuration

Work down the rows that are not OK:

| Row | What to do |
|---|---|
| Android Gradle templates | **Add templates**. |
| Android minimum API level | **Set to 24**. |
| Firebase config files | Download `google-services.json` and `GoogleService-Info.plist` from the Firebase console into `Assets`. |
| AdMob app IDs | Assets > Google Mobile Ads > Settings... |
| AppLovin SDK key | AppLovin > Integration Manager. |
| EDM4U conflict | **Remove...**, after committing your work. |

## 4. Keep it up to date

Open the window after you update a kinatraa package or the Editor. Install / Repair updates what is older than the
supported versions and leaves the rest alone.

Commit `Packages/manifest.json`, `Packages/packages-lock.json` and `KinatraaSDKs/`.
