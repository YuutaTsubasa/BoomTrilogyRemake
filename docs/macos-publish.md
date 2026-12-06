# Publishing the macOS Apple Silicon `.app`

`tools/publish-macos.sh` builds a self-contained `osx-arm64` `BoomTrilogy.app` bundle from an existing verified `.boomassets` local bundle, includes `libSDL3.dylib` from `ppy.SDL3-CS` and `libMoltenVK.dylib` in `Contents/Frameworks/` so Vulkan runs on Apple Silicon Metal without a system Vulkan loader or Homebrew environment, validates `Contents/Info.plist`, and applies an ad-hoc signature (`codesign --force --deep --sign -`) for local execution on Apple Silicon.

## Prerequisites

- macOS on Apple Silicon with .NET 11 SDK and Xcode Command Line Tools (`codesign`, `plutil`, `install_name_tool`, `lipo`, `otool`).
- `arm64` `libMoltenVK.dylib` (for example via `brew install molten-vk`, the LunarG Vulkan SDK, or an explicit path via `--moltenvk` / `BOOM_MOLTENVK`).

## Usage

Run on macOS from any working directory:

```sh
./tools/publish-macos.sh --bundle /path/to/boom.boomassets
```

To verify the input bundle against a known SHA-256 and/or point to a specific `libMoltenVK.dylib` and Apache-2.0 `LICENSE` file:

```sh
./tools/publish-macos.sh \
  --bundle /path/to/boom.boomassets \
  --bundle-sha256 <64-hex-sha256> \
  --moltenvk /opt/homebrew/lib/libMoltenVK.dylib \
  --moltenvk-license /opt/homebrew/opt/molten-vk/LICENSE
```

When `--moltenvk` is omitted, the script checks `BOOM_MOLTENVK`, `/opt/homebrew/lib/libMoltenVK.dylib`, `/usr/local/lib/libMoltenVK.dylib`, and `$VULKAN_SDK/lib/libMoltenVK.dylib` in order. The MoltenVK Apache-2.0 license is located automatically next to the resolved library (or via `--moltenvk-license` / `BOOM_MOLTENVK_LICENSE`) and bundled at `Contents/Resources/Licenses/MoltenVK-LICENSE.txt`.

The script logs the MoltenVK version/path, copies the input bundle to a staging snapshot, verifies the optional whole-bundle SHA-256 and per-item `verify-local` checks, publishes `Boom.Player` as self-contained `osx-arm64`, embeds `libMoltenVK.dylib` into `Contents/Frameworks/` (verifying `arm64` architecture, system-only dynamic dependencies, and `@rpath` search paths on `Boom.Player` and `libSDL3.dylib`), copies the MoltenVK license into `Contents/Resources/Licenses/MoltenVK-LICENSE.txt`, ad-hoc signs and verifies the bundle, and moves the finished release into `artifacts/publish/osx-arm64/<build-id>/BoomTrilogy.app`. Failed runs clean up their staging directory without modifying previous releases.

## Running the published bundle

Play a bundled image and sound:

```sh
"<published>/BoomTrilogy.app/Contents/MacOS/Boom.Player" \
  "<published>/BoomTrilogy.app/Contents/Resources/boom.local.boomassets" \
  fi.title.sonic-logo fi.music.title
```

Render an offscreen Vulkan (MoltenVK → Metal) frame from a Rise of Lyric opening bundle:

```sh
SDL_AUDIO_DRIVER=dummy SDL_VIDEO_DRIVER=offscreen \
"<published>/BoomTrilogy.app/Contents/MacOS/Boom.Player" capture-lyric \
  "<published>/BoomTrilogy.app/Contents/Resources/boom.local.boomassets" \
  1500 chase.png
```

Play Rise of Lyric interactively in a window:

```sh
"<published>/BoomTrilogy.app/Contents/MacOS/Boom.Player" play-lyric \
  "<published>/BoomTrilogy.app/Contents/Resources/boom.local.boomassets"
```

- Never commit `.boomassets` bundles, game images, or keys to Git or CI.
- Ad-hoc signing is for local execution only; Developer ID signing and notarization are handled separately outside Git/CI.
- MP4 video and audio playback on macOS uses Apple's built-in AVFoundation (`Boom.Remake.Display.Media.AppleMovieDecoder`, shared with iOS), so `BoomTrilogy.app` does not bundle or require `ffmpeg`.
- Launching `BoomTrilogy.app` without arguments (including Finder `-psn_*`) automatically opens `Contents/Resources/boom.local.boomassets` in the trilogy menu.
