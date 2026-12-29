#!/usr/bin/env bash
# Builds dist/Spruce_v.<version>-x86_64.AppImage. Needs the .NET 10 SDK and appimagetool in PATH.
set -euo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"
project="$root/src/Spruce.Linux/Spruce.Linux.csproj"
version="$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' "$project")"
[ -n "$version" ] || { echo "Keine <Version> in $project" >&2; exit 1; }

appdir="$(mktemp -d)"
trap 'rm -rf "$appdir"' EXIT

dotnet publish "$project" -c Release -r linux-x64 --self-contained -o "$appdir/usr/bin"

install -m 755 "$root/build/linux/AppRun" "$appdir/AppRun"
cp "$root/build/linux/de.mertinkat.spruce.desktop" "$appdir/"
cp "$root/docs/preview/icon.png" "$appdir/spruce.png"
mkdir -p "$appdir/usr/share/doc/spruce"
cp "$root/LICENSE.txt" "$root/NOTICE.txt" "$root/THIRD-PARTY-NOTICES.txt" "$appdir/usr/share/doc/spruce/"
cp "$root/src/Spruce.Linux/Assets/Fonts/Selawik-LICENSE.txt" "$appdir/usr/share/doc/spruce/"
chmod -R a+rX "$appdir"

mkdir -p "$root/dist"
target="$root/dist/Spruce_v.$version-x86_64.AppImage"
ARCH=x86_64 appimagetool "$appdir" "$target"
echo "Fertig: $target"
