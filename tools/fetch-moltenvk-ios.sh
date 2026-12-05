#!/usr/bin/env bash
set -euo pipefail

MOLTENVK_VERSION="v1.4.2"
MOLTENVK_ARCHIVE_NAME="MoltenVK-all.tar"
MOLTENVK_URL="https://github.com/KhronosGroup/MoltenVK/releases/download/${MOLTENVK_VERSION}/${MOLTENVK_ARCHIVE_NAME}"
MOLTENVK_SHA256="562a15a29bc358446a56a4091c5f7e08f604184187c1d34f712148b61ef17276"
EXPECTED_STAMP="${MOLTENVK_VERSION}:${MOLTENVK_SHA256}"

usage() {
    echo "Usage: $0 [--output <dir>] [--archive <path/to/MoltenVK-all.tar>]" >&2
}

sha256_file() {
    local target="$1"
    if command -v shasum >/dev/null 2>&1; then
        shasum -a 256 "$target" | awk '{print tolower($1)}'
    elif command -v sha256sum >/dev/null 2>&1; then
        sha256sum "$target" | awk '{print tolower($1)}'
    else
        echo "Neither shasum nor sha256sum is available." >&2
        exit 1
    fi
}

verify_slice_deps() {
    local binary="$1"
    if [ "$(uname -s)" != "Darwin" ]; then
        return 0
    fi
    local arch
    for arch in $(lipo -archs "$binary"); do
        if otool -arch "$arch" -L "$binary" | tail -n +2 | awk '{print $1}' | grep -Ev '^(/System/Library/|/usr/lib/|@rpath/MoltenVK\.framework/MoltenVK$)' >&2; then
            echo "MoltenVK binary $binary ($arch) links against non-system libraries." >&2
            exit 1
        fi
    done
}

is_ready() {
    local dir="$1"
    [ -f "$dir/.moltenvk-stamp" ] \
        && [ "$(cat "$dir/.moltenvk-stamp")" = "$EXPECTED_STAMP" ] \
        && [ -f "$dir/MoltenVK.xcframework/Info.plist" ] \
        && [ -f "$dir/MoltenVK.xcframework/ios-arm64/MoltenVK.framework/MoltenVK" ] \
        && [ -f "$dir/MoltenVK.xcframework/ios-arm64_x86_64-simulator/MoltenVK.framework/MoltenVK" ] \
        && [ -s "$dir/MoltenVK-LICENSE.txt" ]
}

script_dir="$(cd "$(dirname "$0")" && pwd)"
project="$(cd "$script_dir/.." && pwd)"
output="$project/artifacts/moltenvk-ios"
archive="${BOOM_MOLTENVK_ARCHIVE:-}"

while [ "$#" -gt 0 ]; do
    case "$1" in
        --output)
            if [ "$#" -lt 2 ] || [ -z "$2" ]; then usage; exit 2; fi
            output="$2"
            shift 2
            ;;
        --archive)
            if [ "$#" -lt 2 ] || [ -z "$2" ]; then usage; exit 2; fi
            archive="$2"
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

if is_ready "$output"; then
    echo "MoltenVK ${MOLTENVK_VERSION} already prepared at ${output}." >&2
    printf '%s\n' "$output"
    exit 0
fi

staging="$(mktemp -d "${TMPDIR:-/tmp}/boom-moltenvk-ios.XXXXXX")"
cleanup() {
    if [ -n "$staging" ] && [ -d "$staging" ]; then
        rm -rf "$staging"
    fi
}
trap cleanup EXIT

if [ -n "$archive" ]; then
    if [ ! -f "$archive" ]; then
        echo "Expected MoltenVK archive at $archive." >&2
        exit 1
    fi
    tarball="$archive"
else
    tarball="$staging/$MOLTENVK_ARCHIVE_NAME"
    echo "Downloading MoltenVK ${MOLTENVK_VERSION} from ${MOLTENVK_URL}..." >&2
    curl -fsSL --retry 3 --retry-delay 2 -o "$tarball" "$MOLTENVK_URL"
fi

actual_sha256="$(sha256_file "$tarball")"
if [ "$actual_sha256" != "$MOLTENVK_SHA256" ]; then
    echo "MoltenVK archive SHA-256 mismatch: expected ${MOLTENVK_SHA256}, got ${actual_sha256}." >&2
    exit 1
fi

tar -xf "$tarball" -C "$staging" \
    MoltenVK/LICENSE \
    MoltenVK/MoltenVK/dynamic/MoltenVK.xcframework

extracted_xcframework="$staging/MoltenVK/MoltenVK/dynamic/MoltenVK.xcframework"
extracted_license="$staging/MoltenVK/LICENSE"

for required in \
    "$extracted_xcframework/Info.plist" \
    "$extracted_xcframework/ios-arm64/MoltenVK.framework/MoltenVK" \
    "$extracted_xcframework/ios-arm64_x86_64-simulator/MoltenVK.framework/MoltenVK"; do
    if [ ! -f "$required" ]; then
        echo "Expected extracted MoltenVK file missing: $required" >&2
        exit 1
    fi
done

if [ ! -s "$extracted_license" ]; then
    echo "Expected non-empty MoltenVK LICENSE file." >&2
    exit 1
fi

verify_slice_deps "$extracted_xcframework/ios-arm64/MoltenVK.framework/MoltenVK"
verify_slice_deps "$extracted_xcframework/ios-arm64_x86_64-simulator/MoltenVK.framework/MoltenVK"

mkdir -p "$output"
if [ -e "$output/MoltenVK.xcframework" ]; then
    mv "$output/MoltenVK.xcframework" "$staging/previous-xcframework"
fi
mv "$extracted_xcframework" "$output/MoltenVK.xcframework"
cp "$extracted_license" "$output/MoltenVK-LICENSE.txt"
printf '%s\n' "$EXPECTED_STAMP" > "$output/.moltenvk-stamp"

echo "Prepared MoltenVK ${MOLTENVK_VERSION} (SHA-256 verified) at ${output}." >&2
printf '%s\n' "$output"
