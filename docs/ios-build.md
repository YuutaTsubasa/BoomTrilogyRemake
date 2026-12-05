# Building the iOS App

`src/Boom.iOS/Boom.iOS.csproj` targets `net11.0-ios` (iOS 15.0+, landscape, Metal required, no OpenGL) and embeds `SDL3.xcframework` from the `ppy.SDL3-CS` NuGet package. It stays outside `BoomTrilogyRemake.slnx` so desktop builds and tests do not require the iOS workload or Xcode.

## Prerequisites (macOS)

- Xcode with iOS SDK installed
- .NET 11 SDK with the `ios` workload (`dotnet workload install ios`)

## Simulator build (CI / simulator verification, no Apple account required)

```sh
dotnet build src/Boom.iOS/Boom.iOS.csproj -c Release -f net11.0-ios -r iossimulator-arm64
```

Apple Silicon iOS Simulators require ad-hoc code signatures on the app binary, embedded frameworks, and runtime `.dylib` libraries (`dotnet build` applies ad-hoc signing automatically for `iossimulator-arm64` with no developer certificate or provisioning profile). To compile without any signing (for example when checking compilation only), pass `-p:EnableCodeSigning=false`.

## Personal sideloading (local Mac only)

Device signing uses your local personal Apple developer identity and provisioning profile passed via MSBuild properties (`-p:CodesignKey=...`, `-p:CodesignProvision=...`, `-p:ApplicationId=...`) and is never committed to Git or CI.

- Never bundle `.boomassets`, game images, keys, provisioning profiles, or signing certificates into the app bundle, Git, or CI.
- CI (`ios.yml`) also boots an available iPhone simulator via `xcrun simctl`, installs the unsigned `Boom.iOS.app`, launches it, and verifies the process stays alive without crashing on startup.
- MoltenVK integration (matching #257 macOS), `System.Text.Json` source generation for AOT, Files app `.boomassets` import, touch controls, and shared AVFoundation video decoding are tracked in #259.
