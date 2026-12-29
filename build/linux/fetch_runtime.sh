#!/usr/bin/env bash
# fetch_runtime.sh <cache-dir>: prints the path of the pinned AppImage runtime, downloading it once. Nothing else is
# ever handed to appimagetool: a file with another checksum is not used and not kept.
set -euo pipefail

. "$(dirname "$0")/runtime.env"
mkdir -p "$1"
target="$1/runtime-$RUNTIME_SHA256"
matches() { [ -f "$1" ] && [ "$(sha256sum "$1" | cut -d' ' -f1)" = "$RUNTIME_SHA256" ]; }

if ! matches "$target"; then
    part="$target.part"
    trap 'rm -f "$part"' EXIT
    curl -sS -f -L -o "$part" "$RUNTIME_URL" || { echo "AppImage-Startprogramm nicht ladbar: $RUNTIME_URL" >&2; exit 1; }
    matches "$part" || { echo "AppImage-Startprogramm hat eine falsche Prüfsumme: $RUNTIME_URL" >&2; exit 1; }
    mv "$part" "$target"
fi
echo "$target"
