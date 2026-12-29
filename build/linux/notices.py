#!/usr/bin/env python3
"""Writes THIRD-PARTY-NOTICES-Linux.txt. Versions come from spruce.deps.json only; a missing text ends the build."""
import argparse, sys
from pathlib import Path
from shipped import shipped

DOTNET = "Microsoft.NETCore.App.Runtime.linux-x64"


def sources(name, version, cache, texts):
    package = cache / name.lower() / version
    own = texts / f"{name.lower()}-{version}"
    if name == "Avalonia" or name.startswith("Avalonia."):
        return [texts / f"avalonia-{version}" / f for f in ("licence.md", "NOTICE.md", "MS-PL.txt", "Apache-2.0.txt")]
    if name in ("MicroCom.Runtime", "NWayland", "Tmds.DBus.Protocol"):
        return [own / "LICENSE"]
    if name == "SkiaSharp":
        return [package / "LICENSE.txt", texts.parent / "wuffs-LICENSE.txt"]
    if name == "HarfBuzzSharp":
        return [package / "LICENSE.txt"]
    if name in ("SkiaSharp.NativeAssets.Linux", "HarfBuzzSharp.NativeAssets.Linux"):
        return [package / "LICENSE.txt", package / "THIRD-PARTY-NOTICES.txt"]
    if name == DOTNET:
        return [package / "LICENSE.TXT", package / "THIRD-PARTY-NOTICES.TXT"]
    sys.exit(f"Unbekanntes Paket: {name} {version} – in build/linux/notices.py eintragen, mit seinem Lizenztext.")


def read(path):
    text = path.read_text(encoding="utf-8-sig") if path.is_file() else ""
    if not text.strip():
        sys.exit(f"Lizenztext fehlt oder ist leer: {path}")
    return text.replace("\r\n", "\n").rstrip() + "\n"


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("out", type=Path)
    parser.add_argument("--deps", type=Path, required=True)
    parser.add_argument("--cache", type=Path, required=True)
    parser.add_argument("--texts", type=Path, required=True)
    parser.add_argument("--extra", action="append", default=[], metavar="TITLE=FILE")
    args = parser.parse_args()

    parts = {}  # text -> headings; the same file from several packages appears once
    for name, version in sorted(shipped(args.deps)):
        for path in sources(name, version, args.cache, args.texts):
            parts.setdefault(read(path), []).append(f"{name} {version} – {path.name}")
    for extra in args.extra:
        title, file = extra.split("=", 1)
        parts.setdefault(read(Path(file)), []).append(title)

    bar = "=" * 78
    out = ["THIRD-PARTY-NOTICES – Spruce (Linux-AppImage)", "=" * 45, "",
           "Die Lizenztexte und Hinweise der gebündelten Komponenten Dritter, unverändert.",
           "Diese Datei erzeugt build/linux/notices.py; nicht von Hand ändern.", ""]
    for number, (text, headings) in enumerate(parts.items(), 1):
        out += [bar, f"Teil {number}:", *[f"  {h}" for h in headings], bar, "", text]
    args.out.write_text("\n".join(out), encoding="utf-8", newline="\n")


if __name__ == "__main__":
    main()
