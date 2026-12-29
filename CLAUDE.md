# CLAUDE.md — Arbeitsanweisung für KI-Agenten

**Spruce** ist ein portables Windows-Screenshot-Werkzeug für Anleitungen (C# / .NET 10 LTS, WPF, SkiaSharp):
Bereich aufnehmen, annotieren (Pfeile, nummerierte Schritte, Kästen …), in Word einfügen.
Es besteht aus **`Spruce.Core`** (reine Logik, kein WPF) und **`Spruce.App`** (WPF + Win32, wird zu `Spruce.exe`).
Es wird von Menschen gemeinsam mit KIs weiterentwickelt (Einstieg: [`KI-Anleitung.md`](KI-Anleitung.md)) — lies [`ARCHITECTURE.md`](ARCHITECTURE.md) (dort die Einleitung
„Wenn du nur drei Dinge liest"), bevor du etwas änderst, und für jede Erweiterung [`docs/ERWEITERN.md`](docs/ERWEITERN.md).

## Befehle (im Repository-Stamm)

```
dotnet build Spruce.slnx                      # muss 0 Warnungen und 0 Fehler melden
dotnet test Spruce.slnx                       # Core- und App-Tests, alle grün (die Anzahl steht am Ende der Ausgabe je Projekt)
dotnet test tests/Spruce.Core.Tests --filter "FullyQualifiedName~Name"   # einzelne Tests
pwsh build/publish.ps1                        # erzeugt publish/Spruce.exe (Einzeldatei, eigenständig, win-x64) und dist/Spruce_v.<Version>.zip
```

Sichtprüfung **ohne** Bildschirm (nur Debug-Build; zeigt nie ein Fenster, schreibt PNGs). Den Ausgabepfad **absolut**
angeben: ein relativer Pfad gilt ab dem Arbeitsverzeichnis des Aufrufers, nicht ab der EXE. In PowerShell mit
`Start-Process … -Wait` starten (die EXE ist eine Fenster-Anwendung, PowerShell wartet sonst nicht auf das PNG):

```
dotnet build src/Spruce.App
src\Spruce.App\bin\Debug\net10.0-windows\win-x64\Spruce.exe --debug-render-editor C:\temp\out.png
#   --debug-render-editor-effects | -step | -text | -grid | --debug-render-workspace | --debug-render-toast  (je <aus.png>)
#   --debug-render-info <aus.png>         (das Info-Fenster)
#   --debug-render-editor <aus.png> 1.5   (emuliert einen Monitor mit 150 %)
#   --debug-render-settings <aus.png>     (vier Dateien: <aus>-aufnahme.png, -arbeitsbereiche.png, -darstellung.png, -system.png)
```

**Linux-Fassung** (`src/Spruce.Linux`, Avalonia; im Aufbau, Entwurf in
`docs/superpowers/specs/2026-12-29-spruce-linux-design.md`). Unter Linux:

```
dotnet build Spruce.slnx -p:EnableWindowsTargeting=true   # ganze Lösung, 0 Warnungen; die App-Tests (WPF) laufen nicht
dotnet test tests/Spruce.Core.Tests
dotnet test tests/Spruce.Linux.Tests
# Sichtprüfung der Überlagerung ohne Bildschirm (Debug-Build, Ausgabepfad absolut):
src/Spruce.Linux/bin/Debug/net10.0/spruce --debug-render-overlay /tmp/overlay.png [pick]     # pick = Farbwahl
#   --debug-render-editor[-text|-step|-crop|-polygon|-effects|-grid|-pipette|-drag] /tmp/editor.png [1.5 [940]]   (Editorfenster, Skalierung, Breite;
#       prüft auch, dass bloßes Auswählen nichts ändert)
#   --debug-render-workspace /tmp/sammlung.png [1.5 [confirm|rename|empty|search|large]]   (Arbeitsbereich)
#   --debug-render-settings /tmp/einst.png [1.5]   (vier Dateien: -aufnahme, -arbeitsbereiche, -darstellung, -system)
#   --debug-render-info /tmp/info.png
#   --debug-render-manual /tmp/handbuch.png [Kapitel 0..13]   (Handbuch: docs/linux/anleitung.md, nur dessen Markdown-Formen)
#       Handprüfliste: docs/linux/handpruefung.md
# Version: jede Änderung oder Ergänzung, die zum Testen hinausgeht, bekommt eine neue Versionsnummer
#       (csproj der Linux-Fassung und Abschnitt "Linux x.y.z" in CHANGELOG.md, im selben Commit)
bash build/appimage.sh                                    # dist/Spruce_v.<Version>-x86_64.AppImage (braucht appimagetool, python3, curl)
```

**Workflow-Pflicht:** Bei jeder Änderung an der Oberfläche das Fenster mit dem passenden Schalter rendern und
**das PNG ansehen**, bevor du behauptest, sie funktioniere. „Build grün" heißt nicht „sieht richtig aus".
Verhalten mit Maus, Fokus, Zwischenablage, Hotkeys und mehreren Monitoren kann so nicht geprüft werden —
das steht als Handprüfliste in [`ARCHITECTURE.md` Kapitel 12](ARCHITECTURE.md#12-handprüfliste). Starte die Anwendung
**nicht** normal und lege nichts in Zwischenablage, Registry oder Hotkeys, wenn du nur Code änderst; `--debug-hotkeys`
registriert wirklich kurz Hotkeys.

## Harte Regeln (nicht verhandelbar)

1. **Annotationen werden nie ins Pixelbild eingebrannt.** Das Original (`.src.png`) bleibt unberührt; Annotationen
   sind Objekte im JSON. Nur das *fertige, flache* PNG und die Zwischenablage enthalten sie.
2. **Alle Nutzerdaten liegen unter `SpruceData/` neben der EXE** (`PathLayout`). Außerhalb entsteht nur der
   Entpack-Zwischenspeicher `%TEMP%\.net\Spruce\…` (Programmcode, keine Daten) und, auf Wunsch des Nutzers, die
   zwei Registrywerte aus Regel 13. **Linux:** `SpruceData/` liegt neben der AppImage-Datei (`$APPIMAGE`,
   `AppLocation`); außerhalb nur die Dateien aus Regel 13 und in `$XDG_RUNTIME_DIR` Sperrdatei, Socket und kurzlebige
   Bilder (Modus 0600, sofort gelöscht; Reste beendeter Prozesse räumt `RuntimeFiles` beim Start weg). Gelöschte Aufnahmen gehen
   in den Papierkorb nach freedesktop.org (`TrashFileRemover`: `$XDG_DATA_HOME/Trash` bzw. `.Trash-$uid` auf dem
   Laufwerk der Datei); geht das nicht, bleibt die Datei stehen.
3. **Kein Netzwerk, keine Telemetrie, keine Update-Prüfung.** Nie.
4. **Nichts ungefragt mitten auf dem Bildschirm** (das ist der Grund für den Nachbau): **keine ungefragten Dialoge,
   nie ein Meldungsfenster (`MessageBox`), keine Popups.** Fehler gehen in `SpruceData/spruce.log`, Rückmeldungen
   höchstens als kleiner Hinweis am Infobereich (`ToastNotifier`, nie aktivierend, ohne Ton). Erlaubt sind nur
   Dinge, die der Nutzer **selbst ausgelöst** hat: der Editor nach Hotkey 2, Rückfragen *im eigenen Fenster*
   (Löschen, „Speichern/Verwerfen") und der Standard-Dateidialog von „Speichern unter" (F12) — der ist Absicht.
   **Linux:** Einmalige Freigaben des Systems (Aufnahme, Tasten) nur nach einer Aktion des Benutzers auslösen.
5. **Farben:** Akzentfarbe Tannengrün `#1F5C3A`, nie Rot (hell `#2E7D52`, dunkel `#15422A`); zentral in
   `Theme/Colors.xaml`. **Vorgabefarbe neuer Annotationen ebenfalls `#1F5C3A`** (`AnnotationObject.DefaultColor`,
   `AppSettings.DefaultAnnotationColor`); nur das **Hervorhebungs-Werkzeug beginnt gelb `#F9AB00`** (Entscheidung R16, ein
   tannengrüner Marker über Text ist unbrauchbar).
6. **`Spruce.Core` referenziert nie WPF/WinForms/Win32.** (Core darf SkiaSharp.)
7. **Jede Dokumentänderung geht durch die Sitzung:** im Editor nur über `EditorViewModel.Mutate(...)` und
   Gesten (`BeginGesture`/`EndGesture`), im Kern über `EditSession.Mutate`. Nie `Document.Objects` direkt ändern —
   sonst fehlen Rückgängig, Dirty-Flag und Neuzeichnen. (Ein Zeichenflächen-Modus darf seinen Zwischenstand
   außerhalb des Dokuments halten und schreibt erst beim Abschluss in einer Geste.)
8. **UI-Texte Deutsch, Bezeichner Englisch.** Kommentare im Code Englisch (wie bestehend).
9. **Warnungsfreier Build.** Keine veralteten SkiaSharp-Aufrufe (`SKSamplingOptions` statt `SKFilterQuality`;
   `DrawText` mit `SKTextAlign`), keine neuen NuGet-Pakete ohne Absprache.
   Für Linux freigegeben: `Avalonia`, `Avalonia.Desktop`, `Avalonia.Wayland`, `Avalonia.Themes.Fluent` (12.2.2),
   `SkiaSharp.NativeAssets.Linux` (nicht im Kern), `Tmds.DBus.Protocol`.
10. **Format-Regel:** Schritt-Nummern werden **nie gespeichert** (abgeleitet aus der Reihenfolge; gespeichert werden nur der
    Startwert `numberingStart` und bewusste Sprünge `continueAt`, [`ARCHITECTURE.md` 5.6](ARCHITECTURE.md#56-nummern-werden-abgeleitet-nie-gespeichert)); neue optionale
    JSON-Felder brauchen keine neue Formatnummer; geänderte Bedeutung schon ([`ARCHITECTURE.md` 5.5](ARCHITECTURE.md#55-die-formatnummer)).
11. **Koordinaten:** Annotationen liegen im Raum des *zugeschnittenen* Bildes in Bildpixeln; Bildschirm-
    koordinaten existieren nur in `Spruce.App/Capture/`. Keine Skalierungsfaktoren auf Annotationen ([Kapitel 6](ARCHITECTURE.md#6-koordinatenräume)).
12. **Schreiben:** *Jede Datei einzeln* wird atomar geschrieben (`FileWriter.WriteAtomic`, `PngExporter.Write`; PNG immer
    96 dpi über `PngExporter`). Das **Paar** JSON + PNG ist es **nicht**: `WorkspaceStore.SaveEdited` schreibt zuerst
    `.src.png` (falls es fehlt), dann das JSON, dann das PNG und verwirft zuletzt die Vorschau. Fällt das PNG aus,
    bleibt das Bild editierbar und nur das flache PNG ist veraltet — deshalb steht das JSON, die Quelle der Wahrheit, vorn.
    Umbenennen und Löschen fassen immer alle Dateien an: Original und JSON zuerst, das PNG zuletzt.
13. **Registry: genau zwei Werte darf Spruce schreiben, beide nur auf ausdrückliches Ankreuzen in den Einstellungen:**
    den Autostart-Eintrag (`HKCU\Software\Microsoft\Windows\CurrentVersion\Run`, Wert `Spruce`) und den
    Druck-Tasten-Schalter (`HKCU\Control Panel\Keyboard\PrintScreenKeyForSnippingTool`). **Sonst nichts**, auch nicht
    lesend „auf Verdacht" an neuen Stellen. (Einzige Pflege ohne Klick: ein *schon vorhandener* Autostart-Eintrag
    wird beim Start auf den aktuellen EXE-Pfad berichtigt, `AutostartService.RepairIfStale`; er wird nie neu angelegt.)
    **Linux:** keine Registry. Nur auf ausdrücklichen Klick entstehen
    `~/.local/share/applications/de.mertinkat.spruce.desktop` (globale Tasten) und
    `~/.config/autostart/spruce.desktop` (Autostart). Unter KDE ändert ein Tastendruck in den Einstellungen die
    Tastenbelegung des Systems für Spruces eigene Kurzbefehle (`KdeShortcuts`); nie die eines anderen Programms.
14. **Aufnahme-Id = Dateiname = lokale Zeit `yyyy-MM-dd_HH'h'mm_ss`** (z. B. `2026-11-13_14h22_31`), bei Kollision
    `_2`, `_3` … (`CaptureId`). Es gibt keinen anderen Bezeichner: keine Titel, keine Schlagworte.
15. **Jeder Build, der hinausgeht, ist ein ZIP mit Lizenztexten** — Ablauf in [`docs/RELEASE.md`](docs/RELEASE.md):
    `dist/Spruce_v.<Version>.zip` aus `build/publish.ps1` mit genau `Spruce.exe`, `LICENSE.txt`, `NOTICE.txt` und
    `THIRD-PARTY-NOTICES.txt` im Wurzelordner; nie die EXE allein. Vorher Version in der csproj erhöhen und
    `CHANGELOG.md` ergänzen (ein Commit). `NOTICE.txt` und `THIRD-PARTY-NOTICES.txt` nennen genau die gebündelten
    Versionen von SkiaSharp und der .NET-Laufzeit; `publish.ps1` bricht sonst ab — dann die Dateien erneuern, **nie**
    die Prüfung abschwächen. Kommt eine neue Abhängigkeit dazu (NuGet-Paket, nativ gelinkte Bibliothek), muss ihre
    Lizenz mit der GPL-3.0 vereinbar sein (einzige Ausnahme, von Bastian erteilt: die MS-PL-Teile in Avalonia, siehe die
    Zusatzerlaubnis in `NOTICE.txt`); sie gehört mit Version und Lizenz in `NOTICE.txt` und ihr Lizenztext in
    `THIRD-PARTY-NOTICES.txt`. `LICENSE.txt` (GPL-3.0, Originalwortlaut) sowie Namensnennung und Zusatzerlaubnis für die
    .NET-Laufzeit in `NOTICE.txt` bleiben unverändert. Danach: Tag `vX.Y.Z`, `git push origin main --follow-tags`, GitHub-Release mit dem ZIP.
    **Linux:** Das AppImage trägt die Lizenztexte unter `usr/share/doc/spruce/`. Es wird erst veröffentlicht, wenn
    `NOTICE.txt` und `THIRD-PARTY-NOTICES.txt` auch Avalonia und die Linux-Bibliotheken nennen. Die Lizenztexte der
    Linux-Fassung stehen **nicht** in `THIRD-PARTY-NOTICES.txt`, sondern in `THIRD-PARTY-NOTICES-Linux.txt`; sie wird aus
    `build/notices/linux/` (Herkunft: `QUELLEN.md`) und den NuGet-Paketen erzeugt und im AppImage als
    `THIRD-PARTY-NOTICES.txt` abgelegt. `appimage.sh` bricht ab, wenn sie oder `NOTICE.txt` nicht zum Build passen.

## Wo du zuerst nachsiehst

| Aufgabe | Wo |
|---|---|
| Was darf das Projekt, was nicht (Ziele, Nicht-Ziele, Anti-Ziele) | [`ARCHITECTURE.md` 1](ARCHITECTURE.md#1-was-spruce-ist-und-warum-es-existiert) |
| Wo liegt was | [2 (Aufbau)](ARCHITECTURE.md#2-aufbau-in-einem-bild), [3 (Datei-Landkarte)](ARCHITECTURE.md#3-ordner--und-dateilandkarte) |
| Neues Werkzeug / Effekt / Hotkey / Einstellung / Arbeitsbereich-Befehl, Werkzeuge testen | **[`docs/ERWEITERN.md`](docs/ERWEITERN.md)** (Rezepte mit Skeletten) |
| Dateien unter `SpruceData/`, JSON-Format | [4](ARCHITECTURE.md#4-datenablage), [5](ARCHITECTURE.md#5-das-annotationsformat) |
| Koordinaten, Zuschnitt, DPI (häufigste Fehlerquelle) | [6](ARCHITECTURE.md#6-koordinatenräume) |
| Warum so gebaut (nicht „verbessern", ohne den Grund zu lesen) | [8](ARCHITECTURE.md#8-entscheidungen-und-ihre-gründe) |
| Build, Test, Veröffentlichen, Debug-Schalter | [9](ARCHITECTURE.md#9-bauen-testen-veröffentlichen), [10](ARCHITECTURE.md#10-sichtprüfung-ohne-bildschirm) |
| Neue Version bauen und ausliefern (Schritt für Schritt, Windows) | [`docs/RELEASE.md`](docs/RELEASE.md) |
| Bekannte Grenzen, Abweichungen vom Design, Ideen (OCR, scrollende Fenster) | [11](ARCHITECTURE.md#11-bekannte-grenzen-und-ideen-für-später) |
| Was ein Mensch von Hand prüfen muss | [12](ARCHITECTURE.md#12-handprüfliste) |

Ein neues Annotationswerkzeug berührt (Ziehwerkzeug mit neuem Objekttyp): Objektklasse + JSON-Zeile
(`AnnotationJson.ObjectTypes`) + Maler (`SkiaAnnotationRenderer.DefaultPainters`) + `HitTesting`/`ObjectResize` +
Werkzeugdatei in `Editor/Tools/` + eine Zeile in `ToolRegistry.All`. Ein Werkzeug mit mehreren Klicks/Tasten statt einer
Mausgeste ist ein Zeichenflächen-Modus (`ICanvasMode`, Muster `PolygonMode`); ein Werkzeug darf ein bestehendes Objekt
wiederverwenden (Polygon = `FreehandObject` mit `closed: true`) — beides in [`docs/ERWEITERN.md`](docs/ERWEITERN.md).
`HitTesting`, `ObjectResize`, Maler und JSON-Zeile fängt je ein Test (`ObjectEditabilityTests`, `PainterRegistryTests`);
**`CanRotate` fängt keiner** — ob der Typ einen Drehgriff bekommt, entscheidest du bewusst.

## Konventionen

- Ein Objekttyp pro Datei in `Annotations/Objects/`, ein Werkzeug pro Datei in `Editor/Tools/`.
- `Spruce.Core.Geometry.Point/Rect` kollidieren mit WPF-Typen; im App-Code Aliase benutzen (`CorePoint` …).
- Testmethoden dürfen deutsch benannt sein (so im Bestand). Tests der reinen Logik gehören nach
  `tests/Spruce.Core.Tests`, solche mit WPF-Typen nach `tests/Spruce.App.Tests` (Aufbau: [`docs/ERWEITERN.md` 5](docs/ERWEITERN.md#5-ein-werkzeug-testen-der-testaufbau)).
- Das Design-Dokument (`docs/superpowers/specs/2026-11-13-spruce-design.md`) ist die Autorität für das *Warum*;
  wo Code und Dokument abweichen, gilt der Code, und die Abweichung steht in [`ARCHITECTURE.md` 11.2](ARCHITECTURE.md#112-abweichungen-vom-design-dokument-der-code-gilt).
- Commit-Nachrichten deutsch, im Stil `feat: …` / `fix: …` / `chore: …` / `docs: …`.
- Ändert sich ein Fakt, den dieses Handbuch nennt (Pfad, Bezeichner, Verhalten, Tastenkürzel), ändere das Handbuch **im
  selben Commit**. Ein falsches Handbuch ist schlimmer als keines.
