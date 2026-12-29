# Herkunft der Lizenztexte (geholt am 29.12.2026, unverändert)

Ein Ordner je Paket **und Version**: Bei einer neuen Version fehlt er, und der Bau bricht ab. Dann die Texte am neuen
Stand holen (Commit aus der `.nuspec` des Pakets) und hier eintragen.

| Datei | Quelle |
|---|---|
| `avalonia-12.2.2/licence.md`, `NOTICE.md` | github.com/AvaloniaUI/Avalonia, Commit 544998eebf83ef4682b3201b40118a5554f9a69d |
| `avalonia-12.2.2/MS-PL.txt`, `Apache-2.0.txt` | github.com/spdx/license-list-data, `text/` |
| `microcom.runtime-0.11.7/LICENSE` | github.com/kekekeks/MicroCom, Commit cd2fa3c89525fbe7b46bd13f9ec8c77bd829e815 |
| `nwayland-0.11.0/LICENSE` | github.com/kekekeks/NWayland, Commit 2c37c6f84c45e2e0428221b24ff486187e8ae873 (`licence.md`) |
| `tmds.dbus.protocol-0.94.1/LICENSE` | github.com/tmds/Tmds.DBus, Commit b4a7fed0b878f74cb54f7cca84d2889af4e596ba (`COPYING`) |
| `type2-runtime-20251108/type2-runtime-LICENSE` | github.com/AppImage/type2-runtime, Commit dd6cebedcbddde9c82f89b011e8e1d40b6e43868 |
| `type2-runtime-20251108/musl-COPYRIGHT` | github.com/kraj/musl (Spiegel), Tag v1.2.5 (Alpine 3.21) |
| `type2-runtime-20251108/libfuse-LICENSE`, `libfuse-LGPL2.txt` | github.com/libfuse/libfuse, Tag fuse-3.15.0 |
| `type2-runtime-20251108/squashfuse-LICENSE` | github.com/vasi/squashfuse, Tag 0.5.2 |
| `type2-runtime-20251108/zstd-LICENSE` | github.com/facebook/zstd, Tag v1.5.6 |
| `type2-runtime-20251108/zlib-LICENSE` | github.com/madler/zlib, Tag v1.3.1 |
| `type2-runtime-20251108/mimalloc-LICENSE` | github.com/microsoft/mimalloc, Tag v2.1.7 (fehlt in der Liste der Runtime selbst) |

Die Texte zu .NET, SkiaSharp und HarfBuzzSharp liegen den NuGet-Paketen bei; `build/linux/notices.py` liest sie dort.
