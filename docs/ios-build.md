# Building the iOS App

`src/Boom.iOS/Boom.iOS.csproj` targets `net11.0-ios` (iOS 15.0+, landscape, Metal required, no OpenGL), embeds `SDL3.xcframework` from the `ppy.SDL3-CS` NuGet package and `MoltenVK.xcframework` (Vulkan over Metal), and runs `Boom.Display`'s `VulkanDevice` directly through MoltenVK. It stays outside `BoomTrilogyRemake.slnx` so desktop builds and tests do not require the iOS workload or Xcode.

## Prerequisites (macOS)

- Xcode with iOS SDK installed
- .NET 11 SDK with the `ios` workload (`dotnet workload install ios`)
- Fetch the SHA-256-verified Khronos `MoltenVK.xcframework` (`v1.4.2`) and its Apache-2.0 license into gitignored `artifacts/moltenvk-ios/`:

```sh
bash tools/fetch-moltenvk-ios.sh
```

To use an already-downloaded `MoltenVK-all.tar` or custom framework location, pass `--archive <path>` (or `BOOM_MOLTENVK_ARCHIVE`) to `tools/fetch-moltenvk-ios.sh`, or override `-p:BoomMoltenVkXcframework=<path>` and `-p:BoomMoltenVkLicense=<path>` when calling `dotnet build`.

## Simulator build (CI / simulator verification, no Apple account required)

```sh
bash tools/fetch-moltenvk-ios.sh
dotnet build src/Boom.iOS/Boom.iOS.csproj -c Release -f net11.0-ios -r iossimulator-arm64
```

Apple Silicon iOS Simulators require ad-hoc code signatures on the app binary, embedded frameworks (`SDL3.framework`, `MoltenVK.framework`), and runtime `.dylib` libraries (`dotnet build` applies ad-hoc signing automatically for `iossimulator-arm64` with no developer certificate or provisioning profile). To compile without any signing (for example when checking compilation only), pass `-p:EnableCodeSigning=false`.

## Personal sideloading (local Mac only)

Device signing uses your local personal Apple developer identity and provisioning profile passed via MSBuild properties (`-p:CodesignKey=...`, `-p:CodesignProvision=...`, `-p:ApplicationId=...`) and is never committed to Git or CI.

- Never bundle `.boomassets`, game images, keys, provisioning profiles, or signing certificates into the app bundle, Git, or CI.
- `Boom.iOS.app` bundles `Licenses/MoltenVK-LICENSE.txt` alongside `Frameworks/MoltenVK.framework` to satisfy MoltenVK's Apache-2.0 notice requirement.
- `IosSession` configures `SDL_HINT_VULKAN_LIBRARY` to the bundled `Frameworks/MoltenVK.framework/MoltenVK` and initializes `Boom.Display`'s `VulkanDevice` first (supported on Apple4 / A11 and newer iOS devices). On real devices (`ObjCRuntime.Arch.DEVICE`), `VulkanDevice` failures are never swallowed so packaging, signing, or MoltenVK errors surface immediately. On iOS Simulator (`ObjCRuntime.Arch.SIMULATOR`), Apple's virtual Metal GPU only reports `MTLGPUFamilyApple2` (missing `imageCubeArray` and `drawIndirectFirstInstance` required by SDL3's Vulkan backend), so simulator runs verify `MoltenVK.framework` loading and `VkInstance` creation and then fall back to the Metal `SDL_Renderer` shell so simulator CI and Files-import UI testing still run; actual `VulkanDevice` rendering requires physical Apple4+ hardware.
- CI (`ios.yml`) caches and verifies `MoltenVK.xcframework`, builds the ad-hoc signed `Boom.iOS.app`, boots an available iPhone simulator via `xcrun simctl`, installs and launches the app, and verifies the process stays alive without crashing on startup.
- Touch controls wiring, remaining `System.Text.Json` source generation for AOT, real-device MoltenVK rendering verification, and shared AVFoundation video decoding are tracked in #259.
