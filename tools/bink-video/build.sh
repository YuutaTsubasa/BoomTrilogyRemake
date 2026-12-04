#!/usr/bin/env bash
set -euo pipefail
if [[ $# != 3 ]]; then
    echo "Usage: build.sh <mobipeg checkout> <build directory> <output directory>" >&2
    exit 1
fi
source_dir="$(cd "$1" && pwd)"
entry="$(cd "$(dirname "$0")" && pwd)/main.c"
revision=9be301440827cbb297bc99a5cebdfa1011df648a
if [[ "$(git -C "$source_dir" rev-parse HEAD)" != "$revision" ]]; then
    echo "Expected mobipeg revision $revision" >&2
    exit 1
fi
mkdir -p "$2" "$3"
release_dir="$(cd "$3" && pwd)"
cd "$2"
"$source_dir/configure" --enable-gpl --enable-version3 --disable-autodetect \
    --disable-programs --disable-doc --disable-debug --disable-network --disable-x86asm \
    --disable-avdevice --disable-avfilter --disable-swscale --disable-swresample \
    --disable-everything --enable-decoder=bink2 --enable-demuxer=bink --enable-protocol=file \
    --enable-static --disable-shared
make -j2 libavformat/libavformat.a libavcodec/libavcodec.a libavutil/libavutil.a
flags=()
libs=(-lm -lpthread)
target=boom-bink-video
case "$(uname -s)" in
    MINGW*|MSYS*) flags=(-municode -static); libs=(-lole32 -luser32 -lbcrypt -latomic -lm); target+=.exe ;;
    Linux*) libs+=(-ldl) ;;
esac
cc -O2 -std=c17 -Wall -Wextra -Werror "${flags[@]}" -I. -I"$source_dir" "$entry" \
    libavformat/libavformat.a libavcodec/libavcodec.a libavutil/libavutil.a \
    "${libs[@]}" -o "$release_dir/$target"
