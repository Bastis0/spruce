#!/usr/bin/env bash
# Builds dist/Spruce_v.<version>-x86_64.AppImage. Needs the .NET 10 SDK, appimagetool, python3 and curl in PATH.
set -euo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"
project="$root/src/Spruce.Linux/Spruce.Linux.csproj"
version="$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' "$project")"
[ -n "$version" ] || { echo "Keine <Version> in $project" >&2; exit 1; }

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
appdir="$work/AppDir"
mkdir -p "$appdir" "$root/dist"
target="$root/dist/Spruce_v.$version-x86_64.AppImage"
# a failed build must not leave an earlier file that looks like its result
rm -f "$target" "$root/dist/THIRD-PARTY-NOTICES-Linux.neu.txt"

. "$root/build/linux/runtime.env"
runtime="$(bash "$root/build/linux/fetch_runtime.sh" "$root/build/cache")" # before the long publish

dotnet publish "$project" -c Release -r linux-x64 --self-contained -o "$appdir/usr/bin"

# The start program is part of the file that is passed on: its texts belong in as well.
extra=(--extra "Schrift Selawik – Selawik-LICENSE.txt=$root/src/Spruce.Linux/Assets/Fonts/Selawik-LICENSE.txt")
for name in $RUNTIME_TEXTS; do
    extra+=(--extra "AppImage-Startprogramm $RUNTIME_TAG – $name=$root/build/notices/linux/type2-runtime-$RUNTIME_TAG/$name")
done

# License texts: generated from exactly what was just published, and the checked-in file must match it.
python3 -B "$root/build/linux/notices.py" "$work/third-party.txt" --deps "$appdir/usr/bin/spruce.deps.json" \
    --cache "${NUGET_PACKAGES:-$HOME/.nuget/packages}" --texts "$root/build/notices/linux" \
    "${extra[@]}"
# names the part that changed, before the whole file is compared
python3 -B "$root/build/linux/check_notices.py" "$appdir/usr/bin/spruce.deps.json" "$root/NOTICE.txt" \
    "$work/third-party.txt" "$RUNTIME_TAG"
if ! cmp -s "$work/third-party.txt" "$root/THIRD-PARTY-NOTICES-Linux.txt"; then
    cp "$work/third-party.txt" "$root/dist/THIRD-PARTY-NOTICES-Linux.neu.txt"
    echo "THIRD-PARTY-NOTICES-Linux.txt ist veraltet. Neue Fassung prüfen und übernehmen: dist/THIRD-PARTY-NOTICES-Linux.neu.txt" >&2
    exit 1
fi

install -m 755 "$root/build/linux/AppRun" "$appdir/AppRun"
cp "$root/build/linux/de.mertinkat.spruce.desktop" "$appdir/"
cp "$root/docs/preview/icon.png" "$appdir/spruce.png"
mkdir -p "$appdir/usr/share/doc/spruce"
cp "$root/LICENSE.txt" "$root/NOTICE.txt" "$root/docs/linux/anleitung.md" "$appdir/usr/share/doc/spruce/"
cp "$root/THIRD-PARTY-NOTICES-Linux.txt" "$appdir/usr/share/doc/spruce/THIRD-PARTY-NOTICES.txt"
cp "$root/src/Spruce.Linux/Assets/Fonts/Selawik-LICENSE.txt" "$appdir/usr/share/doc/spruce/"
chmod -R a+rX "$appdir"

ARCH=x86_64 appimagetool --runtime-file "$runtime" "$appdir" "$target"
echo "Fertig: $target"
