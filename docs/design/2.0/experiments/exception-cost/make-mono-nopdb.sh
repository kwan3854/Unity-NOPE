#!/usr/bin/env bash
# Derives the 6000.0.85f2-mono-nopdb player from the built 6000.0.85f2-mono player: the same app with every .pdb
# file removed from Contents/Resources/Data/Managed, re-signed ad hoc so macOS still starts it. Unity release
# Mono players ship those .pdb files; this variant shows what they cost when an exception's stack trace is
# captured with file information (ExceptionDispatchInfo.Capture, the X1 row). No Unity process is started.
# Usage: make-mono-nopdb.sh [unity-version]   (default 6000.0.85f2)
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
VER="${1:-6000.0.85f2}"
BUILD="$HERE/work/u$VER/Build"
SRC="$BUILD/$VER-mono/Bench.app"
DST_DIR="$BUILD/$VER-mono-nopdb"
[ -d "$SRC" ] || { echo "no Mono player at $SRC (run ./build.sh $VER mono first)" >&2; exit 1; }
rm -rf "$DST_DIR"; mkdir -p "$DST_DIR"
cp -R "$SRC" "$DST_DIR/"
removed=$(find "$DST_DIR/Bench.app" -name '*.pdb' -print -delete | wc -l | tr -d ' ')
codesign --force --deep -s - "$DST_DIR/Bench.app"
echo "$DST_DIR/Bench.app: removed $removed .pdb files, re-signed ad hoc"
