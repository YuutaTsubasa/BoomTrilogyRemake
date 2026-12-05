#!/usr/bin/env bash
set -euo pipefail

usage() {
    echo "Usage: $0 --bundle <path/to/local.boomassets> [--bundle-sha256 <64-hex>] [--moltenvk <path/to/libMoltenVK.dylib>] [--moltenvk-license <path/to/LICENSE>]" >&2
}

resolve_moltenvk() {
    local requested="$1"
    if [ -n "$requested" ]; then
        printf '%s\n' "$requested"
        return 0
    fi
    if [ -n "${BOOM_MOLTENVK:-}" ]; then
        printf '%s\n' "$BOOM_MOLTENVK"
        return 0
    fi
    for candidate in \
        /opt/homebrew/lib/libMoltenVK.dylib \
        /usr/local/lib/libMoltenVK.dylib \
        "${VULKAN_SDK:+${VULKAN_SDK}/lib/libMoltenVK.dylib}"; do
        if [ -n "$candidate" ] && [ -f "$candidate" ]; then
            printf '%s\n' "$candidate"
            return 0
        fi
    done
    return 1
}

resolve_moltenvk_license() {
    local requested="$1"
    local moltenvk_real="$2"
    local moltenvk_dir
    moltenvk_dir="$(dirname "$moltenvk_real")"
    if [ -n "$requested" ]; then
        printf '%s\n' "$requested"
        return 0
    fi
    if [ -n "${BOOM_MOLTENVK_LICENSE:-}" ]; then
        printf '%s\n' "$BOOM_MOLTENVK_LICENSE"
        return 0
    fi
    for candidate in \
        "$moltenvk_dir/../LICENSE" \
        "$moltenvk_dir/../LICENSE.txt" \
        "$moltenvk_dir/../../LICENSE" \
        "$moltenvk_dir/../share/doc/molten-vk/LICENSE" \
        "${VULKAN_SDK:+${VULKAN_SDK}/../LICENSE.txt}"; do
        if [ -n "$candidate" ] && [ -f "$candidate" ]; then
            printf '%s\n' "$candidate"
            return 0
        fi
    done
    return 1
}

report_moltenvk_version() {
    local moltenvk_real="$1"
    local brew_version=""
    if command -v brew >/dev/null 2>&1; then
        brew_version="$(brew list --versions molten-vk 2>/dev/null || true)"
    fi
    if [ -n "$brew_version" ] && printf '%s' "$moltenvk_real" | grep -q 'molten-vk'; then
        echo "Bundling MoltenVK ($brew_version) from $moltenvk_real" >&2
    else
        echo "Bundling MoltenVK from $moltenvk_real" >&2
    fi
}

ensure_rpath() {
    local binary="$1"
    local rpath="$2"
    if ! otool -l "$binary" | grep -A2 'cmd LC_RPATH' | grep -Fq "path $rpath "; then
        chmod u+w "$binary"
        install_name_tool -add_rpath "$rpath" "$binary" >&2
    fi
}

bundle=""
bundle_sha256=""
moltenvk=""
moltenvk_license=""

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
        --moltenvk)
            if [ "$#" -lt 2 ] || [ -z "$2" ]; then usage; exit 2; fi
            moltenvk="$2"
            shift 2
            ;;
        --moltenvk-license)
            if [ "$#" -lt 2 ] || [ -z "$2" ]; then usage; exit 2; fi
            moltenvk_license="$2"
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

if ! moltenvk_source="$(resolve_moltenvk "$moltenvk")"; then
    echo "Could not find libMoltenVK.dylib. Install molten-vk (for example, 'brew install molten-vk') or pass --moltenvk <path> / BOOM_MOLTENVK." >&2
    exit 1
fi

if [ ! -f "$moltenvk_source" ]; then
    echo "Expected libMoltenVK.dylib at $moltenvk_source." >&2
    exit 1
fi

moltenvk_real="$(realpath "$moltenvk_source")"
if ! moltenvk_license_source="$(resolve_moltenvk_license "$moltenvk_license" "$moltenvk_real")"; then
    echo "Could not find the MoltenVK Apache-2.0 LICENSE file. Pass --moltenvk-license <path> or BOOM_MOLTENVK_LICENSE." >&2
    exit 1
fi

if [ ! -s "$moltenvk_license_source" ]; then
    echo "Expected a non-empty MoltenVK LICENSE file at $moltenvk_license_source." >&2
    exit 1
fi

report_moltenvk_version "$moltenvk_real"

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
    mkdir -p "$staged_app/Contents/MacOS" "$staged_app/Contents/Frameworks" "$staged_app/Contents/Resources/Licenses"
    dotnet publish src/Boom.Player -c Release -r osx-arm64 --self-contained true -o "$staged_app/Contents/MacOS" >&2
)

if [ ! -f "$staged_app/Contents/MacOS/libSDL3.dylib" ]; then
    echo "Expected libSDL3.dylib in $staged_app/Contents/MacOS." >&2
    exit 1
fi

moltenvk_target="$staged_app/Contents/Frameworks/libMoltenVK.dylib"
cp -L "$moltenvk_real" "$moltenvk_target"
chmod u+w "$moltenvk_target"
cp -L "$moltenvk_license_source" "$staged_app/Contents/Resources/Licenses/MoltenVK-LICENSE.txt"

if ! lipo -archs "$moltenvk_target" | tr ' ' '\n' | grep -qx 'arm64'; then
    echo "Expected an arm64 Mach-O binary at $moltenvk_source." >&2
    exit 1
fi

install_name_tool -id @rpath/libMoltenVK.dylib "$moltenvk_target" >&2

if otool -arch arm64 -L "$moltenvk_target" | tail -n +2 | awk '{print $1}' | grep -Ev '^(/System/Library/|/usr/lib/|@rpath/libMoltenVK\.dylib$)' >&2; then
    echo "Bundled libMoltenVK.dylib links against non-system libraries." >&2
    exit 1
fi

ensure_rpath "$staged_app/Contents/MacOS/Boom.Player" "@executable_path/../Frameworks"
ensure_rpath "$staged_app/Contents/MacOS/libSDL3.dylib" "@loader_path/../Frameworks"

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
find "$staged_app/Contents/Frameworks" "$staged_app/Contents/MacOS" -type f -name '*.dylib' -print0 \
    | xargs -0 -I{} codesign --force --sign - "{}" >&2
codesign --force --sign - "$staged_app" >&2
codesign --verify --deep --strict "$staged_app" >&2

mv "$staging" "$destination"
printf '%s\n' "$destination/$app_name"
