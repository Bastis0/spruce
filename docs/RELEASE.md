# Eine neue Version von Spruce veröffentlichen (Windows)

Diese Anleitung gilt für **jeden** neuen Build, der veröffentlicht werden soll. Das Ergebnis ist ein ZIP
`Spruce_v.<Version>.zip` mit genau vier Dateien im Wurzelordner:

| Datei | Inhalt |
|---|---|
| `Spruce.exe` | das Programm (eine Datei, braucht keine Installation) |
| `LICENSE.txt` | die GNU General Public License, Version 3, im unveränderten Wortlaut |
| `NOTICE.txt` | Urheberhinweis, Zusatzbedingung zur Namensnennung, Zusatzerlaubnis für die .NET-Laufzeit und Liste der gebündelten Komponenten Dritter |
| `THIRD-PARTY-NOTICES.txt` | vollständige Lizenztexte von .NET und SkiaSharp samt der darin enthaltenen Bibliotheken |

Ohne die drei Textdateien darf das ZIP nicht hinaus: .NET und SkiaSharp (MIT) sowie die in SkiaSharp enthaltenen
Bibliotheken (BSD, Apache 2.0, zlib, libpng, IJG) verlangen, dass ihre Lizenztexte beiliegen; die GPL verlangt es für Spruce selbst
und dazu den Quellcode: Jedes Release gehört zu einem Tag im öffentlichen Repository.
`build/publish.ps1` prüft das selbst und bricht ab, wenn etwas nicht passt.

**Voraussetzungen (einmalig):** Windows 10/11, [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0),
PowerShell 7 (`pwsh`), Git. Alle Befehle laufen in PowerShell **im Repository-Stamm** (dem Ordner mit `Spruce.slnx`).

---

## Schritt 1 – Stand holen und Version festlegen

```powershell
git pull
git status            # sollte nichts Unerwartetes zeigen
```

Version wählen (`MAJOR.MINOR.PATCH`): neue Funktion → mittlere Stelle (1.3.0 → 1.4.0), nur Korrekturen oder
Auslieferung → letzte Stelle (1.3.0 → 1.3.1).

Dann **in einem Commit**:

1. `src/Spruce.App/Spruce.App.csproj`: `<Version>1.3.0</Version>` auf die neue Nummer setzen.
2. `CHANGELOG.md`: oben einen Abschnitt `## X.Y.Z – JJJJ-MM-TT` mit „Neu“ / „Behoben“ anlegen (die Punkte
   unter „Unveröffentlicht“ dorthin verschieben).
3. `ARCHITECTURE.md`: „Stand: Version …“ ganz oben und `<Version>…</Version>` in Kapitel 9 nachziehen.

```powershell
git commit -am "chore: Version X.Y.Z"
```

## Schritt 2 – Lizenzdateien prüfen (nur nötig, wenn SkiaSharp oder .NET neuer ist)

`NOTICE.txt` (Abschnitt „Drittanbieter-Komponenten“) und `THIRD-PARTY-NOTICES.txt` nennen die Versionen, die im Build stecken
(Stand der ersten GitHub-Fassung: **SkiaSharp 4.156.0**, **.NET 10.0.16**). Ob sie noch stimmen, sagt dir Schritt 3: `publish.ps1`
bricht dann mit „License files are out of date“ ab und nennt die neue Version. In dem Fall:

1. In `NOTICE.txt` die Versionen unter „Drittanbieter-Komponenten“ ändern (`Microsoft .NET X.Y.Z mit …`,
   `SkiaSharp X.Y.Z und SkiaSharp.NativeAssets.Win32 X.Y.Z`). Bei einem großen SkiaSharp-Sprung auch die Liste
   der enthaltenen Bibliotheken prüfen (etwa an den Zeichenketten in `libSkiaSharp.dll`).
2. `THIRD-PARTY-NOTICES.txt` neu zusammensetzen – die Quelldateien liegen nach dem Build im NuGet-Cache.
   Nur der Hinweis zu Wuffs fehlt in den Paketen und kommt aus `build/notices/`; nach einem SkiaSharp-Sprung mit der
   Wuffs-Fassung aus `DEPS` im Repository `mono/skia` vergleichen:

   ```powershell
   $skia = '4.156.0'     # neue SkiaSharp-Version eintragen
   $net  = '10.0.16'     # neue .NET-Laufzeit-Version eintragen
   $pkgs = "$env:USERPROFILE\.nuget\packages"
   $bar  = '=' * 78
   $parts = @(
     @("SkiaSharp.NativeAssets.Win32 $skia – THIRD-PARTY-NOTICES.txt", "$pkgs\skiasharp.nativeassets.win32\$skia\THIRD-PARTY-NOTICES.txt"),
     @("SkiaSharp $skia – LICENSE.txt",                                 "$pkgs\skiasharp\$skia\LICENSE.txt"),
     @("Microsoft.NETCore.App.Runtime.win-x64 $net – THIRD-PARTY-NOTICES.TXT", "$pkgs\microsoft.netcore.app.runtime.win-x64\$net\THIRD-PARTY-NOTICES.TXT"),
     @("Microsoft.WindowsDesktop.App.Runtime.win-x64 $net – LICENSE",   "$pkgs\microsoft.windowsdesktop.app.runtime.win-x64\$net\LICENSE"),
     @("Wuffs – LICENSE", "$PWD\build\notices\wuffs-LICENSE.txt")
   )
   $text = "THIRD-PARTY-NOTICES – Spruce`n============================`n`n" +
           "Spruce bündelt die .NET-Laufzeit und SkiaSharp. Diese Datei enthält deren`n" +
           "Hinweise zu Komponenten Dritter unverändert, so wie sie den NuGet-Paketen`n" +
           "beiliegen, und ergänzt den dort fehlenden Hinweis zu Wuffs (Teil 5):`n`n"
   $i = 1; foreach ($p in $parts) { $text += "  Teil ${i}: $($p[0])`n"; $i++ }
   $text += "`n"
   $i = 1; foreach ($p in $parts) {
     $text += "`n$bar`nTeil ${i}: $($p[0])`n$bar`n`n" + ((Get-Content $p[1] -Raw -Encoding utf8) -replace "`r", '')
     $i++
   }
   [IO.File]::WriteAllText("$PWD\THIRD-PARTY-NOTICES.txt", $text, [Text.UTF8Encoding]::new($false))
   ```

3. Beide Dateien committen (`git commit -am "chore: Lizenztexte für SkiaSharp … / .NET …"`) und Schritt 3 wiederholen.

## Schritt 3 – Bauen, testen, packen

```powershell
dotnet build Spruce.slnx      # muss "0 Warnung(en), 0 Fehler" melden
dotnet test Spruce.slnx       # alle Tests grün
pwsh build/publish.ps1
```

`publish.ps1` meldet am Ende:

- `License files match SkiaSharp … and .NET runtime …` – Lizenzdateien passen,
- die Größe von `publish\Spruce.exe`,
- die Größe von **`dist\Spruce_v.X.Y.Z.zip`** – das ist das Paket.

Bricht es ab, steht der Grund in roter Schrift darüber (Lizenzdateien veraltet → Schritt 2).

## Schritt 4 – Paket prüfen

```powershell
$zip = Get-ChildItem dist\Spruce_v.*.zip | Sort-Object LastWriteTime | Select-Object -Last 1
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::OpenRead($zip.FullName).Entries | Select-Object FullName, Length
(Get-Item publish\Spruce.exe).VersionInfo.ProductVersion
```

Erwartet: **genau** `Spruce.exe`, `LICENSE.txt`, `NOTICE.txt`, `THIRD-PARTY-NOTICES.txt` (kein Unterordner, kein `SpruceData`),
und die Version beginnt mit der neuen Nummer.

Kurzer Probelauf: das ZIP in einen leeren Ordner entpacken, `Spruce.exe` starten → grünes Kamera-Symbol im
Infobereich, Einstellungen → „System“ zeigt die neue Version. Danach Spruce beenden und den Ordner löschen.

## Schritt 5 – Taggen, pushen, Release anlegen

1. Tag setzen und alles hochladen:

   ```powershell
   git tag -a vX.Y.Z -m "Spruce X.Y.Z – <ein Satz, was neu ist>"
   git push origin main --follow-tags
   ```

2. Auf GitHub unter „Releases“ ein Release zu diesem Tag anlegen, den Abschnitt aus `CHANGELOG.md` als Text
   einsetzen und das ZIP aus `dist\` anhängen. Nie die EXE allein anhängen.

## Kurzfassung

```
1  git pull · Version in csproj + CHANGELOG + ARCHITECTURE · commit
2  (nur bei Abbruch in 3) NOTICE.txt-Versionen + THIRD-PARTY-NOTICES.txt erneuern · commit
3  dotnet build Spruce.slnx · dotnet test Spruce.slnx · pwsh build/publish.ps1
4  dist\Spruce_v.X.Y.Z.zip: genau 4 Dateien, Version stimmt, Probestart
5  git tag -a vX.Y.Z · git push origin main --follow-tags · GitHub-Release mit dem ZIP
```

## Linux (AppImage)

Die Linux-Fassung hat eigene Versionsnummern und wird getrennt vom Windows-ZIP ausgeliefert.

1. Version in `src/Spruce.Linux/Spruce.Linux.csproj` erhöhen, `CHANGELOG.md` um „Linux X.Y.Z“ ergänzen (ein Commit).
2. Prüfen und bauen, auf Linux im Repository-Stamm:

   ```
   dotnet build Spruce.slnx -p:EnableWindowsTargeting=true
   dotnet test tests/Spruce.Core.Tests
   dotnet test tests/Spruce.Linux.Tests
   python3 -B -m unittest discover build/linux
   bash build/appimage.sh
   ```

   Bricht `appimage.sh` wegen der Lizenztexte ab, hat sich eine gebündelte Version geändert: Texte nach
   `build/notices/linux/QUELLEN.md` neu holen, `NOTICE.txt` nachführen, `THIRD-PARTY-NOTICES-Linux.txt` durch die
   erzeugte Datei unter `dist/` ersetzen. Die Prüfung nie abschwächen.
3. Handprüfliste `docs/linux/handpruefung.md` mit genau dieser Datei durchgehen.
4. Der Tag (`linux-vX.Y.Z`) muss im öffentlichen Repository auf genau den Stand zeigen, aus dem das AppImage gebaut
   ist: Das ist der Quellcode, den die GPL verlangt.
5. Hochgeladen wird nur, wenn Bastian es entscheidet. Dem Release die Quellarchive von libfuse (LGPL 2.1) und des
   Startprogramms (type2-runtime, Stand wie in `build/linux/runtime.env`) als Dateien beilegen, nicht nur verlinken.
