# What is verified and what is not

Every Firebase call was checked against the Firebase Unity SDK 14.2.0 assemblies (their public API, read by
reflection) and Firebase's Unity guides. There are no TODO markers in the code.

## Verified

- Edit Mode tests pass (queue, facades through fake backends, define sync) on Unity 6000.3.13f1 with the SDK installed
  (Editor, Android and iOS targets) and on 2022.3.62f2 without it (Android and iOS targets).
- With the four SDK tarballs installed, the define sync sets the four defines and every backend assembly compiles;
  without them, none is compiled and the package still compiles.
- An Android player (IL2CPP) builds with the Basic Usage sample and contains Firebase's Android libraries, once the
  custom Gradle templates are enabled (see the README); an iOS Xcode project is generated too (not compiled in Xcode: no Mac was used).

## Not verified

| Area | What is not verified | Why |
|---|---|---|
| Firebase project | Events in DebugView, Crashlytics reports, Remote Config values from the console. | No Firebase project or config files were used; the dependency check and the default app were not run on a device. |
| .unitypackage install | Detection with the SDK imported as `.unitypackage`s. | Tested with the tarballs. Detection is by DLL file name, which both installs use. |
| Naming rules | The 40-character / 25-parameter limits and the `firebase_` prefix. | They come from Firebase's API reference page, read only in part (summarized), not from a verbatim quote. They only produce warnings. |
| Real-time updates | `OnConfigUpdateListener` on a device. | Needs a Firebase project. |
| Crashlytics | Symbol upload for IL2CPP Android builds. | Firebase's own tooling (`firebase crashlytics:symbols:upload`), outside this package. |
