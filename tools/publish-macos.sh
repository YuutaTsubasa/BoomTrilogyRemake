#!/usr/bin/env bash
set -euo pipefail

usage() {
    echo "Usage: $0 --bundle <path/to/local.boomassets> [--bundle-sha256 <64-hex>]" >&2
}

bundle=""
bundle_sha256=""

while [ "$#" -gt 0 ]; do
    case "$1" in
        --bundle)
            if [ "$#" -lt 2 ]; then usage; exit 2; fi
            bundle="$2"
            shift 2
            ;;
        --bundle-sha256)
            if [ "$#" -lt 2 ]; then usage; exit 2; fi
            bundle_sha256="$2"
            shift 2
            ;;
        -h|--help)
            usage
            exit 0
            ;;
        *)
            echo "Unknown argument: $1" >&2
            usage
            exit 2
            ;;
    esac
done

if [ -z "$bundle" ]; then
    usage
    exit 2
fi

if [ "$(uname -s)" != "Darwin" ]; then
    echo "tools/publish-macos.sh must run on macOS so codesign and plutil can produce a valid .app bundle." >&2
    exit 1
fi

if [ ! -f "$bundle" ]; then
    echo "Expected a bundle file at $bundle." >&2
    exit 1
fi

if [ -n "$bundle_sha256" ] && ! printf '%s' "$bundle_sha256" | grep -Eq '^[0-9a-fA-F]{64}$'; then
    echo "Expected --bundle-sha256 to be a 64-character hexadecimal SHA-256 digest." >&2
    exit 2
fi

script_dir="$(cd "$(dirname "$0")" && pwd)"
project="$(cd "$script_dir/.." && pwd)"
build_id="$(uuidgen | tr -d '-' | tr '[:upper:]' '[:lower:]')"
work="$project/artifacts/publish-work"
staging="$work/$build_id"
app_name="BoomTrilogy.app"
staged_app="$staging/$app_name"
output="$project/artifacts/publish/osx-arm64"
destination="$output/$build_id"
snapshot="$work/$build_id.boomassets"

mkdir -p "$work" "$output"

cleanup() {
    if [ -f "$snapshot" ]; then
        rm -f "$snapshot"
    fi
    if [ -d "$staging" ] && [ "$(dirname "$staging")" = "$work" ] && [ "$(basename "$staging")" = "$build_id" ]; then
        rm -rf "$staging"
    fi
}
trap cleanup EXIT

cp "$bundle" "$snapshot"

if [ -n "$bundle_sha256" ]; then
    actual_sha256="$(shasum -a 256 "$snapshot" | awk '{print tolower($1)}')"
    expected_sha256="$(printf '%s' "$bundle_sha256" | tr '[:upper:]' '[:lower:]')"
    if [ "$actual_sha256" != "$expected_sha256" ]; then
        echo "The copied bundle does not match the supplied SHA-256." >&2
        exit 1
    fi
fi

(
    cd "$project"
    dotnet run --project src/Boom.AssetLinks -c Release -- verify-local "$snapshot" >&2
    mkdir -p "$staged_app/Contents/MacOS" "$staged_app/Contents/Resources"
    dotnet publish src/Boom.Player -c Release -r osx-arm64 --self-contained true -o "$staged_app/Contents/MacOS" >&2
)

if [ ! -f "$staged_app/Contents/MacOS/libSDL3.dylib" ]; then
    echo "Expected libSDL3.dylib in $staged_app/Contents/MacOS." >&2
    exit 1
fi

cat > "$staged_app/Contents/Info.plist" <<'EOF'
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
  <key>CFBundleDevelopmentRegion</key>
  <string>en</string>
  <key>CFBundleDisplayName</key>
  <string>Boom Trilogy</string>
  <key>CFBundleExecutable</key>
  <string>Boom.Player</string>
  <key>CFBundleIdentifier</key>
  <string>com.yuutatsubasa.boomtrilogy</string>
  <key>CFBundleInfoDictionaryVersion</key>
  <string>6.0</string>
  <key>CFBundleName</key>
  <string>Boom Trilogy</string>
  <key>CFBundlePackageType</key>
  <string>APPL</string>
  <key>CFBundleShortVersionString</key>
  <string>0.1</string>
  <key>CFBundleVersion</key>
  <string>1</string>
  <key>LSMinimumSystemVersion</key>
  <string>13.0</string>
  <key>NSHighResolutionCapable</key>
  <true/>
</dict>
</plist>
EOF

plutil -lint "$staged_app/Contents/Info.plist" >&2
mv "$snapshot" "$staged_app/Contents/Resources/boom.local.boomassets"
codesign --force --deep --sign - "$staged_app" >&2
codesign --verify --deep --strict "$staged_app" >&2

mv "$staging" "$destination"
printf '%s\n' "$destination/$app_name"
