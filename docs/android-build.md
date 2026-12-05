# Building the Android APK

`src/Boom.Android/Boom.Android.csproj` targets `net11.0-android` for `arm64-v8a` (`android-arm64`) with Vulkan required and no OpenGL fallback. It stays outside `BoomTrilogyRemake.slnx` so desktop builds and tests do not require the Android workload or SDK.

`ppy.SDL3-CS` provides both the Java `org.libsdl.app.SDLActivity` bridge (`SDL3-CS.aar`) and the native `libSDL3.so` binary for `android-arm64`.

## Prerequisites

- .NET 11 SDK with the `android` workload (`dotnet workload install android`)
- JDK 17
- Android SDK (API 24+ minimum, target platform installed via `InstallAndroidDependencies`)

## Build a sideloadable debug APK

```sh
dotnet build src/Boom.Android/Boom.Android.csproj -t:InstallAndroidDependencies -f net11.0-android -p:AcceptAndroidSDKLicenses=true
dotnet publish src/Boom.Android/Boom.Android.csproj -c Release -f net11.0-android -r android-arm64 -p:AndroidPackageFormat=apk -p:AndroidKeyStore=false
```

The build produces a debug-signed APK under `src/Boom.Android/bin/Release/net11.0-android/android-arm64/publish/`.

- Never bundle game images, keys, or `.boomassets` files into the APK.
- `android:allowBackup="false"` prevents Android Auto Backup from uploading imported local assets to cloud storage.
- Release signing keystores stay on the local build machine and are never committed to Git or CI.

## Importing a local bundle on Android

On launch without a local bundle, tap the screen or press South (`A`) on a gamepad to open Android's Storage Access Framework document picker (`ACTION_OPEN_DOCUMENT`) and select a `.boomassets` bundle. Pressing Back (`Select`) lets you re-import a newer bundle at any time. The selected file is streamed into app-private storage, verified with `LocalBundleReader.Verify()`, and atomically moved into place only after all SHA-256 and catalog checks pass.
