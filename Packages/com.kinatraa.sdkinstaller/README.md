# kinatraa SDK Installer

An Editor-only tool that installs the third-party SDKs the kinatraa mobile packages need, and tells you what is still
missing in the project's configuration.

- Detects the kinatraa packages in the project: `com.kinatraa.firebase`, `com.kinatraa.inapppurchase`,
  `com.kinatraa.admob`, `com.kinatraa.applovinmax`.
- Installs or updates their SDKs from the official sources, in one step: one `Packages/manifest.json` write, one
  Package Manager resolve, one recompile.
- Reuses what is already there when it is compatible. Never installs a second copy, never downgrades, never deletes a
  package or a dependency file without asking.
- Keeps a single EDM4U (External Dependency Manager for Unity) for Firebase and AppLovin MAX.
- Reports missing configuration: Firebase config files, Android Gradle templates, Android minimum API level, AdMob app
  IDs, the AppLovin SDK key.
- **No third-party file is bundled.** Nothing runs in builds: the package has a single Editor assembly.

Package: `com.kinatraa.sdkinstaller`. Namespace: `kinatraa.SdkInstaller.Editor`. Unity 2022.3 or newer.

## Install

Package Manager > **+** > *Add package from git URL*:

```
https://github.com/kinatraa/com.kinatraa.sdkinstaller.git#0.1.2
```

Then add the kinatraa packages you use. You do not need to install their SDKs yourself.

## Use

**Tools > kinatraa > SDK Installer > Open.** The window also opens by itself, once per Editor session, when a kinatraa
package is missing an SDK. It never installs anything by itself.

| Part | What it shows |
|---|---|
| Each kinatraa package | Its SDKs (required version, found version and where it comes from) and the configuration it needs. |
| Shared | EDM4U, the dependency managers, other Firebase packages. |
| **Install / Repair** | Installs every missing SDK and updates outdated ones. Disabled when there is nothing to do. |
| **Fix** buttons | Add the Gradle templates, set the minimum API level, remove a duplicate EDM4U (after you confirm). |
| Notes | What only you can do, and where (for example the AppLovin SDK key). |

Statuses: OK, Info, Missing, Outdated, Conflict. Conflicts are never changed automatically.

From the command line or CI:

```
Unity -batchmode -projectPath <project> -executeMethod kinatraa.SdkInstaller.Editor.SdkInstaller.InstallFromCommandLine
Unity -batchmode -projectPath <project> -executeMethod kinatraa.SdkInstaller.Editor.SdkInstaller.CheckFromCommandLine
```

`InstallFromCommandLine` exits with 0 (installed, or nothing to do) or 1 (failed). Open the project again afterwards
so the Package Manager resolves and compiles the new packages. `CheckFromCommandLine` logs the report and exits with 0
when no SDK is missing, outdated or in conflict, 2 otherwise. Configuration rows don't change the exit code. If the
project does not compile (for example an SDK was removed by hand), add `-ignorecompilererrors` so the repair can run.

## Supported SDK versions

| kinatraa package | SDK | Version | Source |
|---|---|---|---|
| `com.kinatraa.firebase` | Firebase App, Analytics, Crashlytics, Remote Config | 14.2.0 | Tarballs from Google's archive (`dl.google.com/games/registry/unity`), checked against their SHA-256, saved to `KinatraaSDKs/` and added with `file:` |
| `com.kinatraa.inapppurchase` | Unity IAP (`com.unity.purchasing`) | 5.6.0 on Unity 6, 5.5.0 on Unity 2022.3 | Unity registry |
| `com.kinatraa.admob` | Google Mobile Ads (`com.google.ads.mobile`) | 11.7.0 | OpenUPM, as Google documents |
| `com.kinatraa.applovinmax` | AppLovin MAX (`com.applovin.mediation.ads`) | 8.7.0 | AppLovin's registry, as the AppLovin plugin's own "Migrate to UPM" step sets it up |
| Firebase, AppLovin MAX | EDM4U (`com.google.external-dependency-manager`) | 1.2.190 | OpenUPM, as the AppLovin plugin sets it up. Firebase 14.2.0 needs 1.2.190, MAX 8.7.0 needs 1.2.182: one copy serves both. |
| AdMob, AppLovin MAX | uGUI (`com.unity.ugui`) | built in (2.0.0 on Unity 6, 1.0.0 on 2022.3) | Unity |

Google Mobile Ads 11.7.0 brings Unity's External Dependency Manager (`com.unity.external-dependency-manager` 2.1.1)
with it from the Unity registry.

The Package Manager shows EDM4U 1.2.190 as deprecated, in favour of Unity's External Dependency Manager. It is still
needed: Firebase 14.2.0 and AppLovin MAX 8.7.0 declare it as a dependency.

**Commit `KinatraaSDKs/`** (the Firebase tarballs) with the project, so teammates and CI resolve the same files.

## How it decides

For each SDK a kinatraa package needs:

| The project has | The installer |
|---|---|
| Nothing | Installs the version above. |
| The same major version, same or newer | Reuses it. |
| An older version installed as a package | Updates it. |
| An older version imported under `Assets` (.unitypackage) | Reports it: update it the way you installed it, or delete its folder and press Install / Repair. |
| A newer major version | Reports a conflict and leaves it alone. |
| Two copies (under `Assets` and as a package) | Reports a conflict. |

Scoped registries: a registry that already serves a package (for example Google's documented OpenUPM registry with the
`com.google` scope) is reused; a registry with the same URL gets the missing scope; otherwise one registry is added. The
narrow scopes it adds (`com.google.ads.mobile`, `com.google.external-dependency-manager`) never capture the Firebase
packages.

**EDM4U under `Assets`.** The AppLovin MAX `.unitypackage` imports EDM4U into `Assets/ExternalDependencyManager`.
Firebase and the MAX package need EDM4U as a package, which would make two copies. When both would be there, the
installer installs neither Firebase nor MAX and shows a conflict with a **Remove...** button. It moves the folder to the
trash, but only after you confirm.

**Two dependency managers.** Google Mobile Ads 11.7.0 depends on Unity's External Dependency Manager, while Firebase and
AppLovin MAX depend on EDM4U. Each is a dependency of an SDK package, so both stay installed. Unity's EDM keeps one of
them active and asks which one when it finds the other (Assets > External Dependency Manager). Unity documents this
setup. The window shows an Info row when it applies.

Before writing the manifest, the installer copies it to `Library/kinatraa.SdkInstaller/manifest.json.backup`.

## Configuration it checks

| kinatraa package | Check | Fix |
|---|---|---|
| Firebase | `google-services.json` and `GoogleService-Info.plist` anywhere under `Assets`, named exactly so | You: download them from the Firebase console. |
| Firebase, AdMob, MAX | Custom main Gradle, Gradle properties and Gradle settings templates in `Assets/Plugins/Android` (needed on Unity 6 for the dependency managers) | **Add templates**: copies Unity's own templates, as the Publishing Settings check boxes do. Never replaces a file. |
| Firebase, AdMob | Android minimum API level 24 or higher | **Set to 24**. |
| AdMob | AdMob app IDs for Android and iOS (`Assets > Google Mobile Ads > Settings...`). Android builds fail without them. | You. |
| AppLovin MAX | The AppLovin SDK key (`AppLovin > Integration Manager`) | You. |
| AppLovin MAX | Jetifier (`Assets > External Dependency Manager > Android Resolver > Settings`), which AppLovin asks for | You (not detected). |

Android checks are skipped when Android Build Support is not installed. Nothing else in the project settings is
changed, and the installer never builds the project.

## Still manual

- Firebase config files, AdMob app IDs, the AppLovin SDK key and mediated networks (AppLovin's Integration Manager),
  Jetifier.
- iOS: CocoaPods on the Mac that builds the Xcode project.
- Choosing the active dependency manager when Unity asks (AdMob together with Firebase or MAX).
- Removing an SDK imported as a `.unitypackage` when a newer version is wanted.

## Use 0.1.1 of the Firebase, AdMob and AppLovin MAX packages

Version 0.1.0 of `com.kinatraa.firebase`, `com.kinatraa.admob` and `com.kinatraa.applovinmax` has a bug: with two or
more of them in one project, their define syncs reorder each other's scripting defines, so every reload starts another
compilation. 0.1.1 fixes it. When the installer finds two or more of them with any older than 0.1.1, it shows an
Outdated row for each, under Shared, and Install / Repair asks before going on.

## Tests

Add the package to `testables` in `Packages/manifest.json`:

```json
"testables": [ "com.kinatraa.sdkinstaller" ]
```

Edit Mode tests cover the planner (install, reuse, update, conflicts, EDM4U, registries, idempotence, configuration)
and the manifest JSON round trip. See [Documentation~/Unverified.md](Documentation~/Unverified.md) for what was tested
in real projects.

## License

[MIT](LICENSE). Each SDK keeps its own license.
