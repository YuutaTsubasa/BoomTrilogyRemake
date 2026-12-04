#!/usr/bin/env bash
set -euo pipefail

if [[ $# != 3 ]]; then
    echo "Usage: build-linux-movie-decoder.sh ffmpeg-9.1.tar.xz empty-build-dir player-directory" >&2
    exit 2
fi

archive=$(realpath "$1")
mkdir -p "$2" "$3"
build=$(realpath "$2")
player=$(realpath "$3")
script=$(realpath "$0")
if [[ -n $(ls -A "$build") ]]; then
    echo "The build directory must be empty: $build" >&2
    exit 2
fi

expected=1a4d394ae63d190a526cd052eb4415c156b5c5e2df37efab41a7de0b8fde2433
printf '%s  %s\n' "$expected" "$archive" | sha256sum --check --status
tar -xJf "$archive" -C "$build"
cd "$build/ffmpeg-9.1"
./configure \
    --disable-autodetect --disable-network --disable-doc --disable-debug \
    --disable-gpl --disable-nonfree --disable-version3 \
    --disable-everything --disable-programs --enable-ffmpeg \
    --enable-protocol=file,pipe --enable-demuxer=mov \
    --enable-parser=h264,aac --enable-decoder=h264,aac \
    --enable-encoder=wrapped_avframe,pcm_s16le --enable-muxer=yuv4mpegpipe,pcm_s16le \
    --enable-filter=scale,format,aresample,aformat
make -j2 ffmpeg

licenses="$player/licenses/ffmpeg"
mkdir -p "$licenses"
install -m 644 COPYING.LGPLv2.1 "$licenses/COPYING.LGPLv2.1"
install -m 644 LICENSE.md "$licenses/LICENSE.md"
install -m 644 "$archive" "$licenses/ffmpeg-9.1.tar.xz"
install -m 755 "$script" "$licenses/build-linux-movie-decoder.sh"
install -m 755 ffmpeg "$player/ffmpeg"
