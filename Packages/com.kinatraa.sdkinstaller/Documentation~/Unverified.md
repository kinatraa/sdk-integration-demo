# What is verified and what is not

Every source, version, dependency and settings field the installer uses was checked against the vendors' current
documentation, their registries, and the SDK files themselves:
- AppLovin's registry and scopes come from the MAX 8.7.0 plugin's own migration code.
- The Firebase tarball checksums were computed from Google's archive.
- The settings fields were read from the GoogleMobileAdsSettings and AppLovinSettings assets.

## Verified

Every scenario ran on new projects in batch mode: install, open twice (resolve and compile), check, then install again.

| Scenario | Unity | Result |
|---|---|---|
| Unit tests (planner, manifest JSON) | 6000.3.13f1 | 15/15 pass. |
| In-App Purchase only | 6000.3.13f1 | Unity IAP 5.5.0 (pulled in by the kinatraa package) updated to 5.6.0. |
| Firebase only | 6000.3.13f1 | Four tarballs downloaded and checksummed, EDM4U 1.2.190 from OpenUPM, all four kinatraa Firebase backends compile. |
| AdMob only | 6000.3.13f1 | Google Mobile Ads 11.7.0 from OpenUPM and uGUI 2.0.0, backend compiles. |
| AppLovin MAX only | 6000.3.13f1 | MAX 8.7.0 from AppLovin's registry, uGUI, EDM4U 1.2.190, backend compiles. |
| All four together | 6000.3.13f1 and 2022.3.62f2 | One OpenUPM registry with two scopes, one AppLovin registry, one EDM4U (1.2.190) next to Unity's EDM (from Google Mobile Ads). Every kinatraa backend compiles with no errors. On 2022.3, IAP stays at 5.5.0 and uGUI at 1.0.0. |
| Repeated install | all of the above | "Nothing to install" and `Packages/manifest.json` unchanged, byte for byte. |
| Repair | 2022.3.62f2 | After Google Mobile Ads and Firebase Analytics were removed from the manifest and the OpenUPM scope deleted, Install put them back; the project compiles with no errors. |
| MAX imported as `.unitypackage` (Assets/MaxSdk 8.7.0, Assets/ExternalDependencyManager 1.2.186) plus Firebase | 6000.3.13f1 | MAX in Assets reused; the EDM4U conflict reported and Firebase held back, manifest unchanged. After the Assets copy was removed, Firebase was installed and a single EDM4U remained. |
| Fix actions | 6000.3.13f1 | Add templates added only the missing template and replaced nothing; a second run did nothing. Set to 24 set the minimum API level. Remove... refused in batch mode (no confirmation possible) and kept the folder. |
| Configuration rows | 6000.3.13f1 and 2022.3.62f2 | Missing Firebase config files, Gradle templates, AdMob app IDs, the SDK key and minimum API level 22 (the 2022.3 default) are reported. |

With Unity's EDM and EDM4U both installed in batch mode, Unity's EDM disabled itself (`UNITY_EDM_DISABLED` on the
active build target) and EDM4U stayed active. Nothing blocked.

## Not verified

| Area | What is not verified | Why |
|---|---|---|
| Window | The window's layout and buttons, the confirmation dialog, the download progress bar, and the window opening once per session. | Only batch mode was run; the window code compiles and calls the same functions the command line does. |
| Builds | Android and iOS builds after installation. | The installer never builds. The SDKs were built with the kinatraa packages earlier, set up by hand. |
| Firebase `.unitypackage` installs | Detecting Firebase imported under `Assets/Firebase`. | Detection uses the Version Handler marker files that the tarballs also contain; it was not run on a real import. |
| Google Mobile Ads `.unitypackage` installs | The same, for `Assets/GoogleMobileAds`. | Same. |
| Unity EDM selection prompt | Unity's dialog choosing between Unity's EDM and EDM4U in the interactive Editor. | Batch mode only. |
| Network failures | Proxies, offline Editors, a registry that is down. | The download errors are handled, but these cases were not reproduced. |

## Known limitations

- **Two or more of the Firebase, AdMob and AppLovin MAX packages at 0.1.0 in one project recompile endlessly.** Each
  package's define sync moved its own defines to the end of the list, so every reload reordered the other packages'
  defines and started another compilation: 21 define rewrites in one open, in testing. Fixed in 0.1.1 of those
  packages: no rewrite on reopen. The installer reports the older versions.
- When a kinatraa SDK backend no longer compiles (for example its SDK was removed by hand while its define is still
  set), Unity in batch mode stops before running any editor code. Add `-ignorecompilererrors` to the command line to
  repair; the Editor window is not affected.
- Configuration is reported, not filled in: Firebase config files, AdMob app IDs, the AppLovin SDK key, Jetifier.
- SDKs imported as `.unitypackage`s are never updated or deleted by the installer.
