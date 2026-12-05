# Publishing the macOS Apple Silicon `.app`

`tools/publish-macos.sh` builds a self-contained `osx-arm64` `BoomTrilogy.app` bundle from an existing verified `.boomassets` local bundle, includes the `libSDL3.dylib` runtime from `ppy.SDL3-CS`, validates `Contents/Info.plist`, and applies an ad-hoc signature (`codesign --force --deep --sign -`) for local execution on Apple Silicon.

## Usage

Run on macOS from any working directory:

```sh
./tools/publish-macos.sh --bundle /path/to/boom.boomassets
```

To verify the input bundle against a known SHA-256 before verification and publishing:

```sh
./tools/publish-macos.sh --bundle /path/to/boom.boomassets --bundle-sha256 <64-hex-sha256>
```

The script copies the input bundle to a staging snapshot, verifies the optional whole-bundle SHA-256 and per-item `verify-local` checks, publishes `Boom.Player` as self-contained `osx-arm64`, assembles `BoomTrilogy.app`, ad-hoc signs and verifies the bundle, and moves the finished release into `artifacts/publish/osx-arm64/<build-id>/BoomTrilogy.app`. Failed runs clean up their staging directory without modifying previous releases.

## Running the published bundle

```sh
"<published>/BoomTrilogy.app/Contents/MacOS/Boom.Player" \
  "<published>/BoomTrilogy.app/Contents/Resources/boom.local.boomassets" \
  fi.title.sonic-logo fi.music.title
```

- Never commit `.boomassets` bundles, game images, or keys to Git or CI.
- Ad-hoc signing is for local execution only; Developer ID signing and notarization are handled separately outside Git/CI.
- Bundling `ffmpeg` and the Apple GPU backend choice (MoltenVK vs Metal) are tracked separately in #257.
