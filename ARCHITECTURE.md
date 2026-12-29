# Spruce — Projekthandbuch

Dieses Dokument erklärt Spruce so, dass ein Mensch **oder eine KI ohne jedes Vorwissen** das Projekt
verstehen, nachbauen und gezielt erweitern kann. Es beschreibt den Code, **wie er ist** (Stand:
Version 1.3.0; was sich je Version geändert hat, steht in [`CHANGELOG.md`](CHANGELOG.md)). Wo der Code vom ursprünglichen Design-Dokument
(`docs/superpowers/specs/2026-11-13-spruce-design.md`) abweicht, steht das in Kapitel 11.2; die Gründe für das Gebaute
stehen in Kapitel 8. Die Rezepte zum Erweitern stehen in [`docs/ERWEITERN.md`](docs/ERWEITERN.md).

Alle Pfade sind relativ zum Repository-Stamm. Bezeichner im Code sind Englisch, alles, was der
Nutzer liest, ist Deutsch. Ein falsches Handbuch ist schlimmer als keines: ändert sich ein hier genannter Fakt, ändert sich dieses
Dokument im selben Commit.

> **Wenn du nur drei Dinge liest**
>
> 1. **Die harten Regeln in [`CLAUDE.md`](CLAUDE.md)** (jede mit ihrem Grund in diesem Handbuch). Wer sie bricht, bricht
>    das Projekt — vor allem: nichts erscheint ungefragt mitten auf dem Bildschirm, Annotationen werden nie ins Bild gebrannt, nur
>    zwei Registrywerte werden geschrieben.
> 2. **[Kapitel 6 (Koordinatenräume)](#6-koordinatenräume) und [2.2 (Hauptablauf)](#22-hauptablauf)**: Annotationen liegen im Raum des
>    *zugeschnittenen* Bildes, ein Dokument ändert man nur über `EditorViewModel.Mutate`. Fast jeder Fehler kommt von einem dieser beiden Punkte.
> 3. **[Kapitel 8 (Entscheidungen)](#8-entscheidungen-und-ihre-gründe) vor jedem „Verbessern"** und **[`docs/ERWEITERN.md`](docs/ERWEITERN.md) vor jeder
>    Erweiterung** (dort auch, wie man ein Werkzeug testet). Was ein Mensch von Hand prüfen muss, steht in [Kapitel 12](#12-handprüfliste).

**Inhalt**

1. [Was Spruce ist und warum es existiert](#1-was-spruce-ist-und-warum-es-existiert) — Ziele, Nicht-Ziele, Anti-Ziele
2. [Aufbau in einem Bild](#2-aufbau-in-einem-bild) — [Hauptablauf](#22-hauptablauf)
3. [Ordner- und Dateilandkarte](#3-ordner--und-dateilandkarte) — [Core](#32-srcsprucecore), [App](#33-srcspruceapp), [Werkzeuge](#34-werkzeuge-im-editor), [Tastenkürzel](#35-tastenkürzel-des-editors)
4. [Datenablage](#4-datenablage) — [wann welche Datei entsteht](#41-wann-welche-datei-entsteht), [Umbenennen/Löschen](#42-umbenennen-und-löschen-immer-alle-dateien), [Atomares Schreiben](#43-atomares-schreiben--und-was-nicht-atomar-ist), [Einstellungen](#44-einstellungen-settingsjson)
5. [Das Annotationsformat](#5-das-annotationsformat) — [Beispiel](#51-vollständiges-beispiel-aus-dem-code-erzeugt), [Formatnummer](#55-die-formatnummer), [Schritt-Nummern](#56-nummern-werden-abgeleitet-nie-gespeichert)
6. [Koordinatenräume](#6-koordinatenräume)
7. [So erweiterst du Spruce](#7-so-erweiterst-du-spruce) — Wegweiser; die Rezepte in [`docs/ERWEITERN.md`](docs/ERWEITERN.md)
8. [Entscheidungen und ihre Gründe](#8-entscheidungen-und-ihre-gründe) — R1–R30 und was es kostet, wenn sie falsch sind
9. [Bauen, Testen, Veröffentlichen](#9-bauen-testen-veröffentlichen)
10. [Sichtprüfung ohne Bildschirm](#10-sichtprüfung-ohne-bildschirm)
11. [Bekannte Grenzen und Ideen für später](#11-bekannte-grenzen-und-ideen-für-später) — [Zukunft](#111-vom-besitzer-vorgemerkte-zukunftsfunktionen), [Abweichungen vom Design](#112-abweichungen-vom-design-dokument-der-code-gilt), [Kleinigkeiten](#113-bekannte-kleinigkeiten-nach-bereichen)
12. [Handprüfliste](#12-handprüfliste) — ein Rundgang von zehn bis fünfzehn Minuten

---

## 1. Was Spruce ist und warum es existiert

Spruce ist ein portables Screenshot-Werkzeug für Windows, mit dem technische Anleitungen entstehen:
Bildschirmausschnitt aufnehmen, mit Pfeilen, nummerierten Schritten und Kästen versehen, in ein
Word-Dokument einfügen. Es ist ein Nachbau der Teile von Screenpresso, die der Besitzer täglich
braucht — ohne Videoaufnahme, KI, Cloud und ohne das Hinweis-Popup, das mitten auf dem Bildschirm
auftaucht.

**Der eigentliche Grund für den Nachbau ist Eigentum:** ein kleines, überschaubares Projekt, das
der Besitzer gemeinsam mit einer KI weiterentwickelt — möglicherweise in Jahren und mit einer
anderen KI als heute. Deshalb gilt: *Wenig Code, der verstanden wird, schlägt Funktionsgleichheit
um jeden Preis.* Dieses Handbuch ist Teil des Produkts, nicht Beiwerk.

### 1.1 Ziele

1. **Aufnahme in einer Zehntelsekunde.** Taste, Bereich wählen, fertig. Kein Dateiname, kein Dialog.
2. **Zwei gleichwertige Wege auf je einem Hotkey:** schnell (Bereich → Sammlung → Zwischenablage,
   kein Fenster) und mit Nachbearbeitung (zusätzlich öffnet sich der Editor; **Übernehmen** speichert,
   ersetzt die Zwischenablage und schließt). Danach ist der nächste Handgriff immer `Strg+V` in Word.
3. **Vollwertiger Vektor-Editor:** Pfeile, nummerierte Schritte, Kästen, Ellipsen, Text, Sprechblasen,
   Hervorhebung, Unkenntlichmachen, Lupe, Störer, Zuschnitt, Bildeffekte, Pipette.
4. **Dauerhafte Nachbearbeitbarkeit.** Jedes jemals bearbeitete Bild lässt sich später wieder öffnen
   und weiter ändern. **Annotationen werden nie ins Pixelbild eingebrannt** (außer im fertigen,
   flachen PNG, das daneben liegt).
5. **Die Sammlung (Arbeitsbereich) als Nachschlagewerk:** scrollen, finden, kopieren, ziehen, öffnen.
6. **Portabel:** eine einzige EXE, Daten in `SpruceData/` daneben, keine Installation, keine Registry-Pflicht.
7. **Erweiterbar zu zweit (Mensch + KI):** dieses Handbuch, offene Formate (JSON), ein Werkzeug = eine Datei.

### 1.2 Nicht-Ziele (bewusst weggelassen — nicht „vergessen")

| Weggelassen | Grund |
|---|---|
| Videoaufnahme, Webcam, Mikrofon, Untertitel | vom Besitzer ausdrücklich ausgeschlossen |
| Generative KI / Bildgenerierung | vom Besitzer ausdrücklich ausgeschlossen |
| Teilen auf Cloud-Dienste (S3, Drive, Dropbox …) | der Weg führt nach Word, nicht ins Netz |
| Dokumentgenerator (PDF/DOCX/HTML aus Bildern) | das Word-Dokument baut der Besitzer selbst |
| Android-Aufnahme | nicht benötigt |
| MSI-Paket, Gruppenrichtlinien, Mehrbenutzer-Verwaltung | Einzelplatz-Werkzeug |
| Automatisches Erkennen sensibler Daten | nicht benötigt; **manuelles** Unkenntlichmachen ist dagegen Pflicht |
| macOS | nicht benötigt (Linux entsteht seit 12/2026 als `src/Spruce.Linux`, siehe `docs/superpowers/specs/2026-12-29-spruce-linux-design.md`) |
| Übernahme des Screenpresso-Altbestands | der Besitzer startet bewusst leer |
| Titel und Schlagworte für Aufnahmen | der Zeitstempel im Dateinamen ist der einzige Bezeichner; Pflege lohnt nicht |
| UI Automation zur Erkennung einzelner Bedienelemente | zu langsam für „Zehntelsekunde", bei Browsern unzuverlässig; erkannt werden nur (Kind-)Fenster über Win32 |

### 1.3 Anti-Ziele — das Projekt ist gescheitert, wenn …

- … **irgendetwas ungefragt mitten auf dem Bildschirm auftaucht** und den Nutzer stört. Das ist der konkrete
  Grund für den Nachbau. Folge: Fehler und Rückmeldungen gehen in `SpruceData/spruce.log` und höchstens
  als kleiner Hinweis unten rechts am Infobereich (eigenes, nicht aktivierendes Fensterchen, `Tray/ToastNotifier.cs`), **nie** als Meldungsfenster. „Ungefragt" ist das Stichwort: was der
  Nutzer selbst ausgelöst hat, darf ein Fenster zeigen — der Editor (Hotkey 2, Doppelklick), Rückfragen im eigenen Fenster (Löschen,
  „Speichern/Verwerfen") und der Standard-Dateidialog von „Speichern unter" (`F12`).
- … die Aufnahme spürbar verzögert startet.
- … ein bearbeitetes Bild nicht mehr vollwertig editierbar ist.
- … das Projekt so groß wird, dass eine Änderung ohne tiefes Einlesen nicht mehr möglich ist.

Weitere feste Leitplanken (aus den Anforderungen des Besitzers): **kein Netzwerkverkehr, keine
Telemetrie, keine Update-Prüfung**; Akzentfarbe ist **Tannengrün `#1F5C3A`, nie Rot**; in die Registry schreibt Spruce
**genau zwei Werte, beide nur auf ausdrückliches Ankreuzen in den Einstellungen**: den Autostart-Eintrag und den Windows-Schalter für
die Druck-Taste — sonst nichts (`CLAUDE.md` Regel 13).

---

## 2. Aufbau in einem Bild

### 2.1 Zwei Projekte — und warum

```
Spruce.slnx
├─ src/Spruce.Core            net10.0            reine Logik, KEIN WPF/WinForms
├─ src/Spruce.App             net10.0-windows    WPF-Oberfläche + Win32 (-> Spruce.exe)
├─ tests/Spruce.Core.Tests    net10.0            Tests der Logik
└─ tests/Spruce.App.Tests     net10.0-windows    Tests von Werkzeugen, Einstellungen, Bildoperationen
```

**`Spruce.Core`** enthält alles, was man ohne Fenster prüfen kann: das Annotationsmodell und sein
JSON-Format, das Zeichnen mit SkiaSharp (Maler, Bildeffekte), Ablage (`SpruceData/`), Einstellungen,
Hotkey-Modell, Rückgängig/Wiederholen, Treffertest und Größenänderung, Geometrie. Core darf **nie**
WPF, WinForms oder Win32-Aufrufe referenzieren — das hält die Logik testbar (Tests laufen ohne
Bildschirm) und verhindert, dass UI-Typen ins Datenmodell sickern. Core kennt SkiaSharp (`SKBitmap`,
`SKCanvas`), aber keine WPF-Bitmaps.

**`Spruce.App`** ist alles, was Windows braucht: Fenster (WPF), Infobereich (WinForms `NotifyIcon`),
Bildschirmaufnahme und Hotkeys (Win32), Zwischenablage (Win32), Registry. Es verbindet Core mit dem
Betriebssystem. Der WPF-Teil zeichnet **keine Annotationen selbst**: Das Bild im Editor wird von Core mit
SkiaSharp gerendert und nur als WPF-Bitmap angezeigt (`Imaging/BitmapInterop.cs`). Ergebnis: Was man im
Editor sieht, ist exakt das, was im PNG und in der Zwischenablage landet.

**Zwei Testprojekte:** `Spruce.Core.Tests` läuft auf plain `net10.0`. `Spruce.App.Tests` braucht
`net10.0-windows` (WPF-Typen wie `Key`, `Cursor` in den Werkzeugen) und testet die Teile der App, die
sich ohne sichtbares Fenster prüfen lassen (Werkzeuge, Einstellungs-ViewModel, Bildoperationen).

### 2.2 Hauptablauf

```
Hotkey / Tray-Menü
  │  HotkeyService (Hotkeys/)  --RegisterHotKey-->  App.OnHotkey (App.xaml.cs)
  ▼
CaptureFlow.RunAsync (Capture/CaptureFlow.cs)       eine Aufnahme zur Zeit (Sperre)
  │  ScreenCapturer.CaptureVirtualScreen            ganzer virtueller Bildschirm, physische Pixel
  │  [Bereich] CaptureOverlayWindow.Show            eingefrorenes Bild, Fadenkreuz, Lupe, Fenstererkennung
  │  ScreenCapturer.Crop                            gewählter Ausschnitt = die Aufnahme
  ▼
WorkspaceStore.Add (Core/Storage)                   schreibt NUR das PNG (96 dpi) nach SpruceData/Workspaces/<Name>/
  ▼
ClipboardService.SetCapture (Clipboard/)            PNG + CF_DIBV5 + CF_DIB + CF_HDROP
  │                                                   (scheitert das Speichern, kommt das Bild trotzdem hierher, ohne CF_HDROP)
  ▼
  ├─ Hotkey 1 („schnell"):    kleiner Hinweis am Infobereich (ToastNotifier)  -> fertig
  └─ Hotkey 2 („mit Editor", nur wenn die Aufnahme gespeichert wurde): EditorLauncher.Open -> EditorWindow
        │  (schlug die Zwischenablage fehl: Hinweis „Zwischenablage nicht verfügbar – Bild ist gespeichert" in der Statuszeile, `CaptureFlow.EditorNote`)
        │  EditorViewModel.Load -> WorkspaceStore.GetOrCreateSidecar   (jetzt entstehen .src.png + .json)
        │  Werkzeuge ändern das Dokument NUR über EditorViewModel.Mutate -> EditSession (Core)
        │  Anzeige: SkiaAnnotationRenderer.Render + ImageEffectsRenderer.Apply -> BitmapInterop -> CanvasView
        ▼
     Übernehmen (EditorViewModel.Commit):
        Flatten (Annotationen + Bildeffekte) -> WorkspaceStore.SaveEdited (JSON, dann PNG; jede Datei atomar, 4.3)
        -> ClipboardService.SetCapture -> Fenster schließt
```

Der **Arbeitsbereich** (`Workspace/`) zeigt die Aufnahmen, öffnet den Editor per Doppelklick, kopiert
(`Strg+C`), benennt um, löscht (in den Papierkorb) und zieht Dateien per Drag & Drop nach Word. Er hört über
`WorkspaceEvents.RaiseChanged()` auf neue Aufnahmen und gespeicherte Bearbeitungen.
Die **Einstellungen** (`Settings/`) ändern `AppSettings` (Core) und speichern sofort; `SettingsEvents`
sagt anderen offenen Fenstern Bescheid.

Prozess-Bausteine: `App.xaml.cs` (Start, Verdrahtung, Beenden), `AppServices.cs` (Pfade, Einstellungen,
aktiver Arbeitsbereich), `SingleInstance.cs` (eine Instanz pro EXE-Ordner), `AppLog.cs`
(`SpruceData/spruce.log`), `Tray/TrayIcon.cs` (einzige dauerhafte Präsenz).

---

## 3. Ordner- und Dateilandkarte

### 3.1 Stamm

| Pfad | Zweck |
|---|---|
| `Spruce.slnx` | Lösung (neues XML-Format der .NET-10-SDK) mit den sechs Projekten |
| `README.md` | Projektbeschreibung: was, wie starten, Tasten, Fehlersuche |
| `KI-Anleitung.md` | Einstieg für neue Mitwirkende, Mensch oder KI: Einrichten, Überblick, Regeln, erste Änderung |
| `CHANGELOG.md` | Änderungen je Version |
| `LICENSE.txt` | GNU General Public License, Version 3 (Originalwortlaut); liegt im Download-ZIP neben der EXE |
| `NOTICE.txt` | Urheberhinweis, Zusatzbedingung zur Namensnennung, Zusatzerlaubnis für die .NET-Laufzeit und Liste der gebündelten Komponenten Dritter; liegt ebenfalls im ZIP |
| `THIRD-PARTY-NOTICES.txt` | vollständige Lizenztexte der gebündelten Komponenten, unverändert aus den NuGet-Paketen von SkiaSharp und der .NET-Laufzeit zusammengesetzt, ergänzt um den dort fehlenden Hinweis zu Wuffs; liegt ebenfalls im ZIP |
| `CLAUDE.md` | knappe Arbeitsanweisung für KI-Agenten (Befehle, harte Regeln) |
| `ARCHITECTURE.md` | dieses Handbuch |
| `docs/RELEASE.md` | Anleitung für jeden Build, der hinausgeht: Version, Lizenzdateien, bauen, ZIP prüfen, ablegen, taggen |
| `docs/ERWEITERN.md` | die Rezepte zum Erweitern (Werkzeug, Effekt, Hotkey, Einstellung, Arbeitsbereich-Befehl) und der Testaufbau |
| `build/notices/wuffs-LICENSE.txt` | Lizenzhinweis zu Wuffs, der in den NuGet-Paketen fehlt; Baustein für `THIRD-PARTY-NOTICES.txt` |
| `THIRD-PARTY-NOTICES-Linux.txt`, `build/notices/linux/`, `build/linux/` | Linux-Fassung: erzeugte Lizenztexte des AppImage, ihre Quelltexte (`QUELLEN.md`) und die Skripte, die beides beim Bauen prüfen (`notices.py`, `check_notices.py`, `fetch_runtime.sh`) |
| `build/publish.ps1` | erzeugt `publish/Spruce.exe` und das Download-Paket `dist/Spruce_v.<Version>.zip` |
| `src/Spruce.Linux/`, `tests/Spruce.Linux.Tests/` | Linux-Fassung (Avalonia), im Aufbau; `AppLocation.cs` bestimmt den Ordner für `SpruceData/`, `Capture/` Ablauf, Überlagerung und den X11-Helfer (`spruce --helper`: Überlagerung und Zwischenablage), `Platform/` Aufnahme (`KWinScreenSource`, sonst Portal) und die kurzlebigen Bilder im Laufzeitordner, `SingleInstance.cs`, `Resident.cs` (die laufende App), `SharedSettings.cs` (die eine Kopie der Einstellungen), `Theme/` (Aussehen), `Tray/` Symbol und Hinweise; `Editor/` die aus `Spruce.App/Editor` übertragenen Werkzeuge und ViewModels samt Editorfenster (`EditorWindow`, `PropertyBar`, `EffectsPanel`, `GridOptionsPanel`, `OpenEditors` hält je Aufnahme ein Fenster; Änderungen dort in beiden Fassungen nachziehen; bisher nur unter Linux: „Speichern unter" auch auf `Strg+Umschalt+S`, Einrasten auch beim Verschieben und Größe ändern), `Workspace/` das Arbeitsbereich-Fenster (virtualisierte Zeilen mit eigener Auswahl: `TileRows`, `TileSelection`), `Settings/` das Einstellungsfenster (die Tasten vergibt das System, `IGlobalKeys`), `Info/` das Info-Fenster, `Manual/` das Handbuch-Fenster (zeigt das eingebettete `docs/linux/anleitung.md`; `ManualDocument` versteht nur Überschriften, Absätze, Listen, Tabellen, fett und Code, `ManualTests` hält die Datei darin); globale Tasten und ihre Desktop-Datei in `Platform/{GlobalHotkeys,DesktopEntry}.cs` (unter KDE ändert die Einstellungsseite eine Taste direkt über KGlobalAccel: `KdeShortcuts`, `QtKeys`; das Portal bindet weiterhin), Monitore für scharfe Ausschnitte in `Platform/KWinOutputs.cs` (`Shot.Extract` schneidet aus dem Bild des einzelnen Monitors), Autostart in `Platform/DesktopAutostart.cs`, Papierkorb in `Platform/TrashFileRemover.cs`, Dateimanager in `Platform/FileManager.cs` |
| `build/appimage.sh`, `build/linux/` | baut `dist/Spruce_v.<Version>-x86_64.AppImage` |
| `docs/linux/` | Messergebnisse und Handprüfliste der Linux-Fassung |
| `docs/superpowers/specs/2026-11-13-spruce-design.md` | Design-Dokument (Absicht, Ziele; Autorität für das *Warum*) |
| `docs/preview/*.png` | Vorschaubilder der Oberflächen (aus den `--debug-render-*`-Schaltern), des Hinweises (`hinweis.png`) und des Symbols (`icon.png`) |
| `Website/` | öffentliche Produktseite: `index.html` (Kurzbeschreibung), `anleitung.html` (Anwenderhandbuch), `stil.css`, `icon.png`/`favicon.ico` (aus `src/Spruce.App/Assets/spruce.ico`), `screenshots/*.png` (aus den `--debug-render-*`-Schaltern). Reine statische Dateien, ohne Abhängigkeiten aus dem Netz — Ordner auf einen Webserver kopieren, fertig. |
| `.claude/launch.json` | Startbefehl `website` für die Vorschau der Seite (`python -m http.server 8777 --directory Website`) |
| `publish/`, `dist/`, `SpruceData/`, `bin/`, `obj/`, `.superpowers/` | von Git ignoriert |

### 3.2 `src/Spruce.Core`

| Pfad | Verantwortung |
|---|---|
| `Annotations/AnnotationDocument.cs` | Dokument (`Format`, `Source`, `Crop`, `NumberingStart`, `Effects`, `Objects`), `CropRect`, `ImageEffects`, `WatermarkSettings`, `UnsupportedFormatException` |
| `Annotations/AnnotationObject.cs` | Basisklasse aller Objekte (`Id`, `Color`, `Width`, `Dash`, `Shadow`, `Opacity`, `RotationDegrees`, abstrakt `Translate`) |
| `Annotations/Objects/*.cs` | **ein Objekttyp pro Datei**: Arrow, Line, Rect, Ellipse, Freehand, Step, Text, Callout, Highlight, Obfuscate (JSON `blur`), Redact, Magnifier |
| `Annotations/ObjectCapabilities.cs` | `[Capabilities(...)]`: welche Regler der Eigenschaften-Leiste für einen Typ gelten |
| `Annotations/AnnotationJson.cs` | JSON lesen/schreiben, **die eine Typabbildung** `ObjectTypes` (Name → Klasse), Format-Prüfung |
| `Annotations/StepNumbering.cs`, `StepOrder.cs` | Schritt-Nummern **ableiten** (nie speichern); Schritte in der Folge verschieben (`Move`, `MoveToNumber`, `NumberOf`) |
| `Annotations/CropOperation.cs` | Zuschnitt anwenden/zurücksetzen; verschiebt alle Objekte mit |
| `Rendering/SkiaAnnotationRenderer.cs` | **die eine Maler-Liste** `DefaultPainters()`; `Render(source, doc)` = zugeschnittenes Bild + Objekte |
| `Rendering/IAnnotationRenderer.cs` | `IObjectPainter`, `RenderContext` (zugeschnittenes `Source`, `StepNumbers`) |
| `Rendering/Painters/*.cs` | `FramedPainter` (Deckkraft/Schatten/Drehung), `ShapePainters`, `TextPainters`, `RegionPainters` (Unkenntlich, Störer, Lupe) |
| `Rendering/ImageEffectsRenderer.cs` | bildweite Effekte (Rahmen, Schatten, Ecken, Rand, Spiegelung, Wasserzeichen, Größe, Drehen) |
| `Rendering/ColorParser.cs`, `PixelColor.cs` | `"#RRGGBB"` ⇄ Farbe; Farbe eines Pixels |
| `Editing/EditSession.cs` | **einziger Weg, das Dokument zu ändern** (`Mutate`), Rückgängig/Wiederholen, Gesten, Auswahl, Dirty, Schreibschutz |
| `Editing/UndoStack.cs` | Rückgängig über Komplettkopien des Dokuments (JSON-Rundlauf), `MaxDepth = 50` |
| `Editing/HitTesting.cs` | Treffertest, Griffe (`Handle`), Rahmen/Grenzen eines Objekts, Drehung |
| `Editing/ObjectResize.cs` | Größenänderung über einen Griff, Drehgriff |
| `Editing/ObjectProperties.cs` | Fähigkeiten aus `[Capabilities]`, abstrakte „Farbe"/„Füllung"/„Rahmen" → konkrete Felder |
| `Editing/ToolDefaults.cs` | gemerkte Eigenschaften je Werkzeug (Prototyp-Objekt), `DefaultSeed` |
| `Editing/ToolDefaultsStore.cs` | `tool-defaults.json` lesen/schreiben: je Werkzeug ein Objekt im Annotationsformat, also **jede** Eigenschaft ohne Liste zu pflegen; unlesbare Datei oder Einträge → Startwerte, wirft nie |
| `Geometry/*.cs` | `Point`/`Rect` (Bildraum, `double`), `PixelPoint`/`PixelRect` (Bildschirm-/Bitmap-Pixel, `int`), `PixelRectMath`, `VirtualScreen`, `DragGeometry` (Umschalt-15°, Strg-Achsensperre `AxisLock`/`LineConstraint`), `GridGeometry` (Zeichenraster: Einrasten, Linienlage, Grenzen), `PathSimplifier`, `MagnifierPlacement`/`MagnifierTarget`, `WindowTree`/`WindowPicker` (Fenster-Schnappschuss samt Kindfenstern und die Auswahl dazu, Mausrad) |
| `Imaging/PngExporter.cs`, `PngMetadata.cs` | **der eine PNG-Schreiber** (atomar, 96 dpi via `pHYs`), PNG-Chunk-Zugriff |
| `Imaging/DibEncoder.cs`, `JpegExporter.cs` | Bytes für `CF_DIBV5`/`CF_DIB`; JPEG für „Speichern unter" |
| `Storage/PathLayout.cs` | **alle Pfade unter `SpruceData/`** (reine Pfadrechnung) |
| `Storage/WorkspaceStore.cs`, `CaptureItem.cs` | Aufnahmen eines Arbeitsbereichs (`Add`, `List`, `GetOrCreateSidecar`, `SaveEdited`, `Rename`, `Delete`, `ThumbnailPath`) und `WorkspaceRegistry` (Arbeitsbereiche, Namensprüfung); `CaptureItem` ist ein Listeneintrag; `Duplicate` legt eine eigenständige Kopie (Bild, Original, Annotationen) als „…_2“ daneben |
| `Storage/IFileRemover.cs` | wie `Delete` Dateien entfernt: `PermanentFileRemover` (Core, Tests), in der App `RecycleBinFileRemover` |
| `Storage/CaptureId.cs`, `CaptureNames.cs` | Zeitstempel-Namen, Eindeutigkeit (`_2`, `_3`), Umbenennen-Prüfung |
| `Storage/FileWriter.cs`, `ThumbnailCache.cs` | atomares Schreiben; JPEG-Vorschau (längste Kante 480 px, Qualität 80) |
| `Storage/DateGroups.cs`, `CaptureFilter.cs`, `DeleteConfirmation.cs`, `ExportTargetGuard.cs` | Datumsgruppen („Heute" …), Suche, zweistufiges Löschen, Schutz der Spruce-Dateien bei „Speichern unter" |
| `Settings/AppSettings.cs` | **alle Einstellungen** mit Vorgaben |
| `Settings/SettingsStore.cs` | `settings.json` lesen (wirft nie → Vorgaben) / atomar schreiben, Werte begrenzen (`Sanitize`) |
| `Settings/Hotkey.cs`, `HotkeyBindings.cs`, `HotkeyPlan.cs` | Hotkey-Wert („Ctrl+PrintScreen"), die acht Aktionen, Rückfall-Entscheidung |
| `Settings/AutostartService.cs`, `WorkspaceWindowBounds.cs` | Run-Schlüssel-Logik (hinter `IRunKey`), Fensterposition speichern |

### 3.3 `src/Spruce.App`

| Pfad | Verantwortung |
|---|---|
| `App.xaml(.cs)` | Start (Fehlerbehandlung, DEBUG-Schalter, Einzelinstanz, Dienste, Tray, Hotkeys), `OnHotkey`, Arbeitsbereich/Einstellungen/Info öffnen, Beenden |
| `AppServices.cs` | `Layout`, `Settings`, `SettingsStore`, `Workspace`; `ReloadWorkspace`; Autostart-Pfad reparieren |
| `AppLog.cs`, `SingleInstance.cs` | Protokoll; Einzelinstanz (benanntes Event + Pipe, Name aus dem EXE-Ordner) |
| `app.manifest` | **Per-Monitor-DPI-Aware v2** |
| `Assets/spruce.ico` | das Symbol (16–256 px), eingebettete Ressource; `Assets/IconGenerator.cs` (nur DEBUG) erzeugt es |
| `Tray/TrayIcon.cs` | `NotifyIcon`, Menü, Tooltip |
| `Tray/TrayIcon.cs` → `IconClicked` | Linksklick aufs Symbol: öffnet die Sammlung beim Symbol oder schließt sie, wenn sie gerade vorn war; die Regel (inkl. Doppelklick-Schutz) steckt getestet in `Spruce.Core.Geometry.TrayToggle` |
| `Tray/TrayAnchor.cs` | setzt ein Fenster in die Ecke des Arbeitsbereichs beim Infobereich (Hinweis, und der Arbeitsbereich beim Klick aufs Symbol); die Rechnung steckt in `Spruce.Core.Geometry.TrayCorner` |
| `Tray/ToastNotifier.cs`, `ToastWindow.cs` | kleiner Hinweis unten rechts am Infobereich statt Tray-Ballon (nie aktivierend, klick-durchlässig, ca. 1,2 s, Fehler ca. 4 s; `HideNow()` blendet ihn vor jeder Aufnahme und Farbaufnahme sofort aus, damit er nie im Bild landet) |
| `Hotkeys/` | `HotkeyRegistration` (rohes `RegisterHotKey` auf einem Nachrichtenfenster), `HotkeyService` (Rückfälle, `Effective`), `IHotkeyHost`, `IHotkeyRegistrar` (Naht für Tests) |
| `Capture/CaptureFlow.cs` | die Aufnahme-Abläufe (siehe 2.2), `CaptureSource` |
| `Capture/ScreenCapturer.cs`, `Native.cs`, `WindowDetector.cs`, `MonitorInfo.cs` | Win32: Bildschirm in physischen Pixeln, Monitore, Fenstererkennung (Schnappschuss als `WindowTree`: Z-Reihenfolge, Kindfenster per `EnumChildWindows`, kein UI Automation) |
| `Capture/CaptureOverlayWindow.xaml(.cs)`, `FrozenScreenOverlayWindow.cs`, `MagnifierView.cs`, `CaptureResult.cs` | Auswahl-Überlagerung; gemeinsame Sicherheitslogik aller Vollbild-Überlagerungen (`FrozenScreenOverlayWindow`, `ScreenOverlayGate`) |
| `Clipboard/ClipboardService.cs` | Zwischenablage über Win32 (`PNG`, `CF_DIBV5`, `CF_DIB`, `CF_HDROP`) |
| `Editor/EditorWindow.xaml(.cs)` | Editor-Fenster, Tastatur, Schließen-Schutz; `EditorWindow.Open`, `TryCloseAll` |
| `Editor/ToolListClicks.cs` | wählt ein Werkzeug beim Klick auf seinen Knopf aus: die Knöpfe nehmen absichtlich keinen Fokus (damit die Kürzel beim Bild bleiben), und WPF wählt nicht fokussierbare Listeneinträge sonst gar nicht aus |
| `Editor/EditorShortcuts.cs` | **die eine Tabelle** der Tastenkürzel mit Modifikatoren (`EditorCommand`, `Find`), gegen die globalen Hotkeys getestet (3.5) |
| `Editor/EditorViewModel*.cs` | Zustand/Befehle des Editors: `Mutate`/`BeginGesture`, Speichern/Kopieren/`Commit`, Eigenschaften-Leiste, Bildoperationen |
| `Editor/CanvasView.cs`, `SelectionAdorner.cs`, `ICanvasMode.cs` | Zeichenfläche (Zoom, Pan, **die eine Stelle für Ansicht→Bild-Umrechnung**), Auswahlrahmen/Griffe, Modi (Zuschnitt, Pipette) |
| `Editor/GridOptions.cs`, `GridOptionsPanel.xaml(.cs)`, `EditorInput.cs` | Zeichenraster: gemeinsame Optionen aller Editor-Fenster (an `AppSettings`, Speichern gebündelt nach 400 ms, `PointForTool` = **die eine Stelle des Einrastens**), das Klappfeld neben dem „Raster"-Knopf; `EditorInput` = die Modifikatortasten der Zeichenhilfen (Umschalt/Strg/Alt) mit Test-Naht `Fake`. Das Raster selbst zeichnet `CanvasView.DrawGrid`, nie in ein Bild |
| `Editor/Tools/*.cs` | **ein Werkzeug pro Datei** + `ToolRegistry` (die eine Werkzeugliste), `ITool`, `ToolBase`, `DragTool<T>`, `SelectTool` |
| `Editor/CropMode.cs`, `EyedropperMode.cs`, `PolygonMode.cs` | Zuschnitt-, Pipetten- und Polygon-Modus der Zeichenfläche (Modi übernehmen Maus und Tasten von den Werkzeugen, `ICanvasMode`; `PolygonMode` ist der Ablauf des Polygon-Werkzeugs, siehe `docs/ERWEITERN.md` 3) |
| `Editor/ColorPicker*.cs` | Farbwähler-Knopf; Bildschirm-Farbaufnahme (`ColorPickerOverlay`, `ColorPickerWindow`) |
| `Editor/EffectsPanel*.cs/.xaml` | Seitenleiste „Bildeffekte" |
| `Editor/PropertyBar.xaml(.cs)`, `TextEditOverlay.cs`, `SessionDefaults.cs`, `EditorLauncher.cs`, `Freezables.cs` | Eigenschaften-Leiste, Texteingabe direkt im Bild, Sitzungs-Vorgaben (+ Rückschreiben in die Einstellungen), Nähte zum Rest der App (`EditorLauncher.Open` mit optionalem Statuszeilen-Hinweis, `IsOpen`, `Notify`, `PickScreenColor`), eingefrorene Pinsel |
| `Workspace/` | Arbeitsbereich-Fenster: `WorkspaceWindow`, `WorkspaceViewModel` (Befehle), `CaptureViewModel` (Kachel), `ThumbnailLoader`, `DateGrouping`, `RelayCommand`, `WorkspaceEvents`, `RecycleBinFileRemover` (Löschen in den Papierkorb) |
| `Info/` | Info-Fenster (Tray-Menü „Info"): `InfoWindow`; `AppInfo` = die Texte dazu, Version und Copyright kommen aus der `.csproj` |
| `Settings/` | Einstellungsfenster: `SettingsWindow`, `SettingsViewModel`, `HotkeyBox` (Tastenkombination aufzeichnen), `HotkeyKeyMap`, `PrintScreenPolicy`, `RegistryRunKey`, `SettingsEvents` |
| `Theme/Colors.xaml`, `Styles.xaml` | **zentrale Farben und Stile** (Akzent `#1F5C3A`; ein dunkles Erscheinungsbild ließe sich ohne Umbau nachrüsten) |
| `Windows/WindowPlacement.cs`, `Imaging/BitmapInterop.cs` | Fensterposition merken/begrenzen; SkiaSharp ⇄ WPF-Bitmap |
| `*DebugRender.cs` | nur DEBUG: Fenster ohne Anzeige in PNG rendern (Kapitel 10) |

### 3.4 Werkzeuge im Editor

| Id | Beschriftung | Taste | Objekt (JSON-`type`) |
|---|---|---|---|
| `select` | Auswahl | V | — (zeichnet nichts) |
| `arrow` | Pfeil | A | `ArrowObject` (`arrow`) |
| `line` | Linie | L | `LineObject` (`line`) |
| `rect` | Rechteck | R | `RectObject` (`rect`) |
| `ellipse` | Ellipse | E | `EllipseObject` (`ellipse`) |
| `freehand` | Freihand | F | `FreehandObject` (`freehand`), offen, vereinfacht |
| `polygon` | Polygon | P | `FreehandObject` (`freehand`) mit `closed: true`, gerade Kanten (Ecken per Klick, `PolygonMode`) |
| `step` | Schritt | N | `StepObject` (`step`) |
| `text` | Text | T | `TextObject` (`text`) |
| `callout` | Sprechblase | B | `CalloutObject` (`callout`) |
| `highlight` | Hervorhebung | H | `HighlightObject` (`highlight`) |
| `obfuscate` | Unkenntlich | U | `ObfuscateObject` (`blur`) |
| `redact` | Störer | S | `RedactObject` (`redact`) |
| `magnifier` | Lupe | M | `MagnifierObject` (`magnifier`) |

Daneben, ohne Werkzeugleisten-Eintrag: `C` Zuschnitt, `G` Bildeffekte, `I` Pipette (`EditorWindow.xaml.cs`,
`TryImageShortcut`). Beachte: **Werkzeug-Id und JSON-Name können verschieden sein** (`obfuscate` ⇄ `blur`).

### 3.5 Tastenkürzel des Editors

Alle Kürzel mit Strg/Alt (und `F12`) stehen in **einer** Tabelle, `EditorShortcuts.All`; `EditorWindow.OnPreviewKeyDown` fragt sie ab, die
Modifikatoren müssen **genau** stimmen (`Strg+Umschalt+C` kopiert nicht). Einfache Tasten (Buchstaben der Werkzeuge, `Entf`, Pfeile,
`Esc`, `Leertaste`) behandelt `EditorWindow` direkt.

| Taste | Wirkung |
|---|---|
| `Strg+Eingabe` | Übernehmen (speichern, kopieren, schließen) |
| `Strg+S` · `F12` | Speichern · **Speichern unter** |
| `Strg+Z` · `Strg+Y` / `Strg+Umschalt+Z` | Rückgängig · Wiederholen |
| `Strg+C` · `Strg+D` · `Strg+A` | Kopieren · Duplizieren · Alles auswählen |
| `Strg+Bild↑/↓` (auch `Strg+]` / `Strg+[`), mit `Umschalt` ganz | Ebene nach vorn/hinten |
| `Strg+Alt+↑/↓` | Schritt früher/später (nur bei einem gewählten Schritt) |
| `Strg+R` | Raster ein-/ausblenden (`EditorCommand.ToggleGrid`) |
| `Strg+0` · `Strg+1` · `Strg++` / `Strg+-` | Zoom: einpassen · 100 % (ein Gerätepixel) · vergrößern/verkleinern |
| `Entf` · Pfeile (`Umschalt` = 10 px) · `Esc` · `Leertaste` | löschen · bewegen · abbrechen · Bild schieben |

**Zeichenhilfen beim Ziehen** (Modifikatoren, keine Tastenkürzel; `EditorInput`): `Umschalt` rastet Pfeil, Linie und die nächste
Polygon-Kante auf 15°, **`Strg` legt sie exakt waagerecht oder senkrecht** (die Achse, die dem Zeiger näher ist; bei Gleichstand
waagerecht) und gewinnt vor `Umschalt` (`DragGeometry.AxisLock`, `LineConstraint`). Das **Raster** (Knopf „Raster" mit ▾ in der oberen
Leiste, `Strg+R`) liegt über dem Bild in **Bildpixeln** (haftet also beim Zoomen), eine Gerätepixel-Linie in neutralem Grau
`#8A918C` in der eingestellten Sichtbarkeit, nur über dem Bild, unter der Auswahl; unter 4 Gerätepixeln Abstand wird es nicht
gezeichnet. Es ist **nie Teil eines gespeicherten, kopierten oder exportierten Bildes** (es lebt nur in `CanvasView.OnRender`).
„Am Raster einrasten" (Vorgabe aus) rastet Start-, Zwischen- und Endpunkt der **Zeichenwerkzeuge** und die Polygon-Ecken auf den
nächsten Rasterpunkt, an genau einer Stelle (`CanvasView.ToToolPoint` → `GridOptions.PointForTool`); die Auswahl (Verschieben,
Größe ändern) rastet nie; **`Alt` gehalten setzt das Einrasten kurz aus**. `Strg`/`Umschalt` wirken nach dem Einrasten des Startpunkts.
Strg-Klick der Auswahl (Mehrfachauswahl) und Strg+Mausrad (Zoom) bleiben unberührt.

**Regel:** Ein Editor-Kürzel darf **nie** einer Spruce-eigenen globalen Hotkey-Kombination gleichen (Vorgaben und die Rückfälle
`Strg+Umschalt+S`/`Strg+Umschalt+D`): der globale Hotkey gewinnt immer, das Kürzel käme nie an. Darum ist „Speichern unter" `F12`. Ein
Test (`EditorShortcutTests`) prüft das.

---

## 4. Datenablage

Alles liegt in `SpruceData/` **neben der EXE** (`PathLayout(AppContext.BaseDirectory)`). Das Entpackverzeichnis
für native Bibliotheken unter `%TEMP%\.net\Spruce\…` enthält ausgelieferten Programmcode, keine Nutzerdaten
(Kapitel 8).

```
Spruce.exe
SpruceData/
  settings.json                       Einstellungen (Hotkeys, Farben, Fensterpositionen, letzter Bereich …)
  settings.json.bak                   nur wenn settings.json unlesbar war: die kaputte Datei wird hierhin gerettet
  tool-defaults.json                  zuletzt benutzte Einstellungen jedes Editor-Werkzeugs (Farbe, Ecken, Füllung, Pfeilenden, Schrift …)
  spruce.log                          Protokoll (angehängt, nie ein Dialog); ab ca. 1 MiB wird daraus spruce.log.1
  spruce.log.1                        das vorherige Protokoll (nur eine Generation, wird überschrieben)
  Workspaces/
    Standard/                         Standard-Arbeitsbereich (immer vorhanden)
      2026-11-13_14h22_31.png         das fertige, flache Bild  (das, was nach Word wandert)
      .spruce/                        (versteckt)
        2026-11-13_14h22_31.json      die Vektor-Ebene (Kapitel 5)
        2026-11-13_14h22_31.src.png   das unveränderte Originalbild
      .thumbs/                        (versteckt)
        2026-11-13_14h22_31.jpg       Vorschaucache
    Kunde-Müller/                     weiterer Arbeitsbereich (optional)
```

### 4.1 Wann welche Datei entsteht

| Ereignis | Wirkung |
|---|---|
| erster Start | `SpruceData/`, `Workspaces/Standard/` (+ versteckte `.spruce`, `.thumbs`), `settings.json`, `spruce.log` |
| Aufnahme | **nur** das PNG (`WorkspaceStore.Add`). Name = lokale Zeit `yyyy-MM-dd_HH'h'mm_ss`; bei Kollision `_2`, `_3` … (`CaptureId.MakeUnique`). Als belegt gilt ein Name, sobald **irgendeine** seiner Dateien existiert (PNG, `.src.png` oder JSON, wie bei `Duplicate`): eine neue Aufnahme übernimmt nie ein liegengebliebenes Sidecar. Eine Vorschau unter dem Namen wird verworfen |
| Arbeitsbereich öffnet sich / Arbeitsbereich wechselt | **einmal** `WorkspaceStore.RemoveOrphans` vor dem ersten Einlesen (`WorkspaceViewModel.RefreshAsync`): `.src.png` und JSON, deren PNG fehlt (im Explorer gelöscht oder umbenannt), gehen über den `IFileRemover` in den **Papierkorb**, ihre Vorschau wird gelöscht; Eintrag in `spruce.log`, keine Meldung (4.2) |
| Arbeitsbereich zeigt die Aufnahme | `.thumbs/<id>.jpg` entsteht beim ersten Anzeigen (`WorkspaceStore.ThumbnailPath`) und wird neu erzeugt, wenn das PNG neuer ist |
| **erstes Öffnen im Editor** | `.spruce/<id>.src.png` (Kopie des dann noch unberührten PNG) und `.spruce/<id>.json` (leeres Dokument) — `GetOrCreateSidecar` |
| Speichern / Übernehmen | `.src.png` (falls noch nicht da), dann das **JSON**, dann das PNG **unter gleichem Namen überschrieben**, zuletzt die Vorschau gelöscht (`SaveEdited`, 4.3). Keine Versionskette. |
| Speichern einer Aufnahme scheitert (Platte voll, Ordner gesperrt) | Das Bild kommt **trotzdem in die Zwischenablage** (ohne Dateiverweis `CF_HDROP`); der Hinweis lautet „Nicht gespeichert, aber kopiert – Details in spruce.log"; der Editor öffnet sich nicht (`CaptureFlow.Conclude`) |
| Einstellung ändern | `settings.json` neu (im Einstellungsfenster gebündelt nach ~400 ms) |
| Werkzeug-Eigenschaft im Editor ändern | `tool-defaults.json` neu (gebündelt nach ~700 ms, spätestens beim Schließen des Editors oder Beenden); Farbe und Strichstärke zusätzlich in `settings.json` als Startwerte nie benutzter Werkzeuge |

Warum so? Die meisten Aufnahmen werden nie bearbeitet; sie kosten deshalb nur ein PNG. Sobald ein Bild
bearbeitet wurde, bleibt es dauerhaft editierbar (Ziel 4), weil das Original (`.src.png`) und die
Vektor-Ebene (JSON) daneben liegen. Fehlt das JSON, ist das PNG trotzdem ein ganz normales Bild.

### 4.2 Umbenennen und Löschen: immer alle Dateien

`WorkspaceStore.Rename` und `Delete` fassen **immer alle vier zusammengehörigen Dateien** an
(`Companions`: `.src.png`, JSON, PNG — in dieser Reihenfolge; dazu die Vorschau). Das ist eine Regel des Ablagemodells, keine
Implementierungslaune — eine Datei allein zu bewegen würde Bild und Vektor-Ebene voneinander trennen.
Namen werden gegen Pfadtricks geprüft (`WorkspaceRegistry.NameProblem`: kein führender Punkt, kein `..`,
keine Trennzeichen/ungültigen Zeichen, keine reservierten Windows-Namen). `Rename` bricht ab, wenn eine
der Zieldateien schon existiert, und ist alles-oder-nichts (Nebendateien zuerst, PNG zuletzt, Rückbau bei Fehler; die
Vorschau wird verworfen und neu erzeugt). Löschen im Arbeitsbereich ist zweistufig (`DeleteConfirmation`) und verschiebt
die Dateien **in den Windows-Papierkorb** (`RecycleBinFileRemover` über den `IFileRemover` von `WorkspaceStore`; die
Vorschau wird endgültig gelöscht); die Reihenfolge ist Original, JSON, **PNG zuletzt** (ein Fehler dazwischen hinterlässt nie ein
Sidecar, das aussieht wie eine fehlende Aufnahme). Auf Laufwerken ohne Papierkorb löscht Windows endgültig (11.2). Eine im Editor geöffnete Aufnahme wird weder gelöscht noch umbenannt.

**Verwaiste Begleitdateien.** Löscht oder benennt jemand ein PNG **außerhalb** von Spruce (Explorer), bleiben `.src.png` und
JSON unter dem alten Namen liegen; die Sammlung sieht sie nicht (`List` geht nur über die PNGs). `WorkspaceStore.RemoveOrphans`
räumt sie auf: einmal, wenn der Arbeitsbereich geöffnet oder gewechselt wird, nicht bei jedem Neuladen. Original und JSON gehen wie
beim Löschen über den `IFileRemover` (Papierkorb, also wiederherstellbar; auf Laufwerken ohne Papierkorb endgültig), die Vorschau
wird gelöscht. Angefasst werden nur Dateinamen, die Spruce selbst schreibt (`<id>.json`, `<id>.src.png`, `<id>.jpg` mit gültigem
Namen); temporäre Dateien (führender Punkt) und Fremdes bleiben. Wer ein PNG im Explorer umbenennt, verliert damit die Bearbeitbarkeit
(die Annotationen liegen dann im Papierkorb); umbenennen gehört in die Sammlung (F2).

**Sperre.** Alle Operationen, die Dateien einer Aufnahme anlegen, verschieben oder entfernen (`Add`, `GetOrCreateSidecar`,
`SaveEdited`, `Duplicate`, `Rename`, `Delete`, `RemoveOrphans`), laufen unter **einer** prozessweiten Sperre (`WorkspaceStore.Gate`,
statisch): die App hält mehrere `WorkspaceStore` auf denselben Ordner (Sammlung, Aufnahme, Editor) und arbeitet auf
Hintergrund-Tasks. Ohne sie könnte das Aufräumen die Begleitdateien erwischen, die `Duplicate` oder `Rename` gerade geschrieben
haben und deren PNG noch fehlt. `List` und `ThumbnailPath` laufen ohne Sperre (nur lesen bzw. Cache).

### 4.3 Atomares Schreiben — und was *nicht* atomar ist

**Jede einzelne Datei**, die Spruce schreibt, geht über „temporäre Datei im Zielordner, dann `File.Move(overwrite)`":
`Storage/FileWriter.WriteAtomic` (JSON, Einstellungen, Vorschau, `.src.png`, PNG) und `Imaging/PngExporter.Write` (das ruft
`WriteAtomic`). Ein Absturz mitten im Schreiben hinterlässt daher nie eine halbe Datei.

**Das Paar aus JSON und PNG ist nicht atomar.** `WorkspaceStore.SaveEdited` arbeitet in dieser Reihenfolge:

| Schritt | Was | Wenn es hier scheitert |
|---|---|---|
| 1 | `.src.png` anlegen, falls es fehlt (atomare Kopie des aktuellen PNG; **nie überschrieben**) | nichts hat sich geändert |
| 2 | **JSON** schreiben (die Quelle der Wahrheit) | nichts hat sich geändert |
| 3 | **PNG** überschreiben (das, was Word bekommt) | das Bild ist **editierbar**, das JSON beschreibt den neuen Stand, nur das flache PNG ist **veraltet**; der Editor meldet „Speichern fehlgeschlagen" und bleibt „nicht gespeichert", der nächste Versuch holt es nach |
| 4 | Vorschau (`.thumbs`) löschen (Cache, Fehler egal) | die Vorschau wird beim nächsten Anzeigen neu erzeugt |

Die Reihenfolge ist Absicht: sie lässt nie ein PNG zurück, dessen Annotationen das JSON nicht kennt (das wäre ein Bild mit
eingebrannten, nicht mehr editierbaren Markierungen — Anti-Ziel „ein bearbeitetes Bild ist nicht mehr vollwertig editierbar"). **Umbenennen und Löschen** sind dagegen alles-oder-nichts (4.2). Eine unlesbare Sidecar-Datei wird
**nie** überschrieben: der Editor zeigt dann das **fertige** PNG schreibgeschützt mit dem Grund (`EditorViewModel.Load`); fehlt das
Original (`.src.png`), ebenfalls schreibgeschützt.

### 4.4 Einstellungen (`settings.json`)

camelCase, Aufzählungen als Text, Hotkeys als Text („Ctrl+PrintScreen", „None" = nicht belegt).
Quelle der Wahrheit für Felder und Vorgaben: `src/Spruce.Core/Settings/AppSettings.cs`. `Load()` wirft nie:
fehlende Datei → Vorgaben; kaputte Datei → Vorgaben und Sicherung als `.bak`; unsinnige Werte werden
begrenzt (`Sanitize`: Vorschaugröße 60–600, Strichstärke 1–40, Verzögerung 0–30 s, Rasterabstand 5–100 px, Rastersichtbarkeit 10–100 %, ungültige Farbe/ungültiger Name → Vorgabe).

---

## 5. Das Annotationsformat

Die JSON-Datei `.spruce/<id>.json` ist die Vektor-Ebene eines Bildes. Zuständig: `Annotations/AnnotationJson.cs`.
Das Format ist offen, lesbar und bewusst flach; ein Fremder versteht es in Minuten.

### 5.1 Vollständiges Beispiel (aus dem Code erzeugt)

Das folgende Dokument wurde mit dem echten Code erzeugt: ein `AnnotationDocument` mit **einem Objekt jedes
Typs**, serialisiert mit `AnnotationJson.Serialize` und wieder eingelesen (Rundlauf identisch). Einzige
Änderung für dieses Handbuch: Zahlenlisten stehen in einer Zeile (der Serialisierer schreibt jede Zahl in
eine eigene Zeile). Die Werte sind frei gewählt, um jedes Feld zu zeigen. Bei jeder Formatänderung neu erzeugen (ein Wegwerf-Test,
das ein Objekt jedes Typs serialisiert und das Ergebnis mit dem Beispiel vergleicht); zuletzt im Handbuch-Durchgang geprüft: **identisch**.

```json
{
  "format": 1,
  "source": "2026-11-13_14h22_31.src.png",
  "crop": {
    "x": 40,
    "y": 30,
    "w": 1200,
    "h": 700
  },
  "numberingStart": 1,
  "imageEffects": {
    "border": "shadowed",
    "borderColor": "#D8DCD9",
    "borderWidth": 1,
    "shadow": false,
    "cornerRadius": 6,
    "tornEdges": false,
    "reflection": false,
    "margin": 12,
    "marginColor": "#FFFFFF",
    "watermark": null,
    "rotateDegrees": 0,
    "flipHorizontal": false,
    "flipVertical": false,
    "resizeWidth": null
  },
  "objects": [
    {
      "type": "arrow",
      "from": [120, 300],
      "to": [400, 180],
      "startHead": "none",
      "endHead": "filled",
      "curved": false,
      "id": "a1",
      "color": "#1F5C3A",
      "width": 4,
      "dash": "solid",
      "shadow": false,
      "opacity": 1,
      "rotationDegrees": 0
    },
    {
      "type": "line",
      "from": [50, 60],
      "to": [220, 60],
      "startHead": "none",
      "endHead": "none",
      "id": "l1",
      "color": "#1F5C3A",
      "width": 4,
      "dash": "dashed",
      "shadow": false,
      "opacity": 1,
      "rotationDegrees": 0
    },
    {
      "type": "rect",
      "bounds": [100, 150, 320, 180],
      "fill": null,
      "cornerRadius": 4,
      "id": "r1",
      "color": "#1F5C3A",
      "width": 3,
      "dash": "solid",
      "shadow": false,
      "opacity": 1,
      "rotationDegrees": 0
    },
    {
      "type": "ellipse",
      "bounds": [500, 120, 160, 90],
      "fill": "#FFFFFF",
      "id": "e1",
      "color": "#1F5C3A",
      "width": 4,
      "dash": "solid",
      "shadow": false,
      "opacity": 1,
      "rotationDegrees": 0
    },
    {
      "type": "freehand",
      "points": [
        [700, 400],
        [730, 380],
        [770, 410]
      ],
      "closed": false,
      "id": "f1",
      "color": "#1F5C3A",
      "width": 4,
      "dash": "solid",
      "shadow": false,
      "opacity": 1,
      "rotationDegrees": 0
    },
    {
      "type": "step",
      "at": [410, 170],
      "size": 32,
      "fill": "#1F5C3A",
      "textColor": "#FFFFFF",
      "id": "s1",
      "color": "#1F5C3A",
      "width": 4,
      "dash": "solid",
      "shadow": false,
      "opacity": 1,
      "rotationDegrees": 0
    },
    {
      "type": "text",
      "bounds": [330, 240, 190, 40],
      "text": "Hier klicken",
      "fontFamily": "Segoe UI",
      "fontSize": 18,
      "background": null,
      "borderColor": null,
      "id": "t1",
      "color": "#1F5C3A",
      "width": 4,
      "dash": "solid",
      "shadow": false,
      "opacity": 1,
      "rotationDegrees": 0
    },
    {
      "type": "callout",
      "bounds": [600, 500, 220, 70],
      "text": "Dann speichern",
      "tail": [560, 450],
      "fontSize": 18,
      "fill": "#FFFFFF",
      "id": "c1",
      "color": "#1F5C3A",
      "width": 4,
      "dash": "solid",
      "shadow": false,
      "opacity": 1,
      "rotationDegrees": 0
    },
    {
      "type": "highlight",
      "bounds": [90, 420, 260, 28],
      "id": "h1",
      "color": "#F9AB00",
      "width": 4,
      "dash": "solid",
      "shadow": false,
      "opacity": 0.4,
      "rotationDegrees": 0
    },
    {
      "type": "blur",
      "bounds": [20, 20, 200, 40],
      "mode": "pixelate",
      "strength": 12,
      "id": "b1",
      "color": "#1F5C3A",
      "width": 4,
      "dash": "solid",
      "shadow": false,
      "opacity": 1,
      "rotationDegrees": 0
    },
    {
      "type": "redact",
      "bounds": [560, 445, 150, 28],
      "fill": "#000000",
      "id": "x1",
      "color": "#1F5C3A",
      "width": 4,
      "dash": "solid",
      "shadow": false,
      "opacity": 1,
      "rotationDegrees": 0
    },
    {
      "type": "magnifier",
      "sourceBounds": [215, 50, 80, 50],
      "targetBounds": [580, 20, 180, 90],
      "zoom": 2,
      "id": "m1",
      "color": "#1F5C3A",
      "width": 4,
      "dash": "solid",
      "shadow": false,
      "opacity": 1,
      "rotationDegrees": 0
    }
  ]
}
```

Auffälligkeiten, die man am Beispiel sieht:

- Reihenfolge der Felder je Objekt: erst `type`, dann die **typspezifischen** Felder, dann die
  **gemeinsamen** (`id`, `color`, `width`, `dash`, `shadow`, `opacity`, `rotationDegrees`).
- Die gemeinsamen Felder werden **immer** geschrieben, auch wenn der Typ sie nicht nutzt (der
  Störer ignoriert `opacity`, der Schritt `width` …). Maßgeblich dafür, was wirkt, ist der Maler (5.4).
- Punkte sind `[x, y]`, Rechtecke `[x, y, w, h]` (`PointConverter`/`RectConverter`).
- Aufzählungswerte sind camelCase-Text (`"pixelate"`, `"shadowed"`, `"bottomRight"`).
- Der Typ `blur` ist die Klasse `ObfuscateObject` (Werkzeug-Id `obfuscate`).

### 5.2 Dokument-Felder

| Feld | Typ | Bedeutung |
|---|---|---|
| `format` | Zahl | Formatnummer, derzeit **1** (5.5) |
| `source` | Text | Dateiname des Originals in `.spruce/` (`<id>.src.png`) |
| `crop` | `{x,y,w,h}` | Zuschnitt in Pixeln des **Originals**. `w`/`h` = 0 (oder Feld fehlt) bedeutet „nicht zugeschnitten" |
| `numberingStart` | Zahl | Startwert der Schritt-Nummerierung (Vorgabe 1) |
| `imageEffects` | Objekt | bildweite Effekte (5.3) |
| `objects` | Liste | die Objekte; **die Reihenfolge ist die Zeichenreihenfolge** (hinten in der Liste = oben) |

### 5.3 `imageEffects`

| Feld | Typ / Werte | Wirkung |
|---|---|---|
| `border` | `none` · `simple` · `shadowed` · `torn` | Rahmenstil. `simple` = Rahmen; `shadowed` = Rahmen + Schlagschatten; `torn` = zerrissene Kanten + Schatten |
| `borderColor`, `borderWidth` | `#RRGGBB`, Zahl | Rahmenfarbe/-breite (außen angesetzt, Bild wächst) |
| `shadow` | Wahrheitswert | Schlagschatten, unabhängig vom Stil |
| `cornerRadius` | Zahl | abgerundete Ecken |
| `tornEdges` | Wahrheitswert | zerschlissene Kanten, unabhängig vom Stil |
| `reflection` | Wahrheitswert | Spiegelung unten |
| `margin`, `marginColor` | Zahl, `#RRGGBB` | Rand/Abstand um das Bild |
| `watermark` | `null` oder `{text, color, opacity, position, fontSize}` | Wasserzeichen; `position`: `topLeft` · `topRight` · `bottomLeft` · `bottomRight` · `center` |
| `rotateDegrees` | Zahl (Vielfache von 90) | Drehung des Gesamtbildes |
| `flipHorizontal`, `flipVertical` | Wahrheitswert | Spiegeln |
| `resizeWidth` | `null` oder Zahl | Zielbreite (skaliert das Gesamtbild) |

Reihenfolge der Anwendung (`ImageEffectsRenderer.Apply`): Größe, Drehen, Spiegeln, zerrissene Kanten,
Ecken, Rahmen, Rand, Schatten, Spiegelung, Wasserzeichen.

### 5.4 Objekte: gemeinsame und typspezifische Felder

**Gemeinsam (`AnnotationObject`):** `id` (Text, im Dokument eindeutig, 8 Zeichen), `color` (`#RRGGBB`,
Vorgabe `#1F5C3A`), `width` (Linienstärke, Vorgabe 4), `dash` (`solid` · `dashed` · `dotted`), `shadow`
(Wahrheitswert), `opacity` (0–1), `rotationDegrees` (Grad, im Uhrzeigersinn um die Mitte).

Welche davon ein Typ **wirklich** nutzt, steht als `[Capabilities(...)]` an der Klasse und in den Malern:

| `type` | Klasse | Typspezifische Felder | Besonderheiten |
|---|---|---|---|
| `arrow` | `ArrowObject` | `from`, `to` (Punkte), `startHead`/`endHead` (`none`·`filled`·`open`·`line`), `curved` | Vorgabe: Kopf nur am Ende, gefüllt |
| `line` | `LineObject` | `from`, `to`, `startHead`, `endHead` | Vorgabe: keine Köpfe |
| `rect` | `RectObject` | `bounds`, `fill` (`#RRGGBB` oder `null`), `cornerRadius` | `fill: null` = nur Rahmen |
| `ellipse` | `EllipseObject` | `bounds`, `fill` (oder `null`) | |
| `freehand` | `FreehandObject` | `points` (Liste von Punkten), `closed` | `closed: true` setzt das Polygon-Werkzeug (gerade Kanten, Schlusskante vom letzten zum ersten Punkt, nur Umriss – keine Füllung); das Freihand-Werkzeug lässt es `false` |
| `step` | `StepObject` | `at` (Mittelpunkt), `size` (Durchmesser, im Editor 16–96), `fill`, `textColor`, `continueAt` (nur wenn gesetzt) | **keine Nummer gespeichert** (5.6) |
| `text` | `TextObject` | `bounds`, `text`, `fontFamily`, `fontSize`, `background`, `borderColor` | `background`/`borderColor` dürfen `null` sein; `borderColor` setzt der Regler „Rahmen" der Eigenschaften-Leiste („kein" = `null`) |
| `callout` | `CalloutObject` | `bounds`, `text`, `tail` (Zeigerspitze), `fontSize`, `fill` | Sprechblase hat immer eine Füllung |
| `highlight` | `HighlightObject` | `bounds` | Vorgabe `opacity` 0,4 (halbtransparenter Marker) |
| `blur` | `ObfuscateObject` | `bounds`, `mode` (`pixelate`·`blur`), `strength` | liest die Pixel des Bildes darunter; ignoriert Drehung |
| `redact` | `RedactObject` | `bounds`, `fill` | deckt **immer** vollständig ab (ignoriert Deckkraft, Schatten, Drehung) |
| `magnifier` | `MagnifierObject` | `sourceBounds`, `targetBounds`, `zoom` | zeigt `sourceBounds` des Bildes vergrößert in `targetBounds`; `zoom` ist nur ein Hinweis für die Oberfläche; ignoriert Drehung |

### 5.5 Die Formatnummer

`AnnotationJson.CurrentFormat = 1`. `Deserialize` lehnt jedes andere `format` (auch ein fehlendes) mit
`UnsupportedFormatException` ab — ebenso einen unbekannten oder fehlenden `type`. Der Editor öffnet das
Bild dann **schreibgeschützt** und fasst die Datei nicht an. **Regel für Änderungen:** Neue, optionale
Felder mit sinnvoller Vorgabe und neue Objekttypen brauchen **keine** neue Formatnummer (unbekannte Felder
werden beim Lesen ignoriert, fehlende bekommen ihre Vorgabe). Eine **neue Formatnummer** ist nur nötig,
wenn sich die Bedeutung eines bestehenden Feldes ändert oder eines entfällt; dann muss `Deserialize` die
alte Nummer migrieren, statt sie abzulehnen, und ein Test beide Fassungen lesen. (Nebeneffekt: eine ältere
Spruce-Fassung kann eine Datei mit einem neuen Objekttyp nicht öffnen — sie meldet „unbekannter Typ" und
zeigt das Bild schreibgeschützt.)

### 5.6 Nummern werden abgeleitet, nie gespeichert

Die angezeigte Schritt-Nummer ergibt sich aus der Position des `step`-Objekts unter allen `step`-Objekten
in `objects` plus `numberingStart` (`StepNumbering.Assign`, Ergebnis in `RenderContext.StepNumbers`).
Folge: Löscht man Schritt 2 von 5, rücken 3–5 nach; ein eingefügter Schritt nimmt die Position seines
Platzes ein; die Reihenfolge lässt sich ändern, ohne Zahlen zu korrigieren. Die Reihenfolge ändern „Schritt früher/später" (`StepOrder.Move`) und das Feld „Nummer" (`StepOrder.MoveToNumber`): Schritte tauschen
nur untereinander die Plätze, alle anderen Objekte bleiben, wo sie in der Liste stehen.

**Sprünge (`continueAt`, Feld „Weiter mit"):** Trägt ein Schritt `continueAt: 5`, zählt die Folge ab ihm mit 5 weiter
(1, 2, 3, **5**, 6 …), etwa weil die 4 schon in einem anderen Bild steckt. Der Sprung gehört zur **Stelle in der Folge**, nicht zum
Schritt: Umsortieren und Ebenenwechsel lassen ihn dort (`StepOrder.KeepJumps`), beim Löschen übernimmt ihn der nächste Schritt
(`StepOrder.Remove`), eine Kopie (`Strg+D`) bekommt ihn nicht. Doppelte Nummern sind damit möglich und erlaubt. Eine ältere
Spruce-Fassung ignoriert das Feld, zeigt also durchgehende Nummern, und verliert es beim Speichern. **Es gibt kein Feld `number`;**
ein solches in einer Datei wird ignoriert. Objekt-`id`s müssen eindeutig bleiben (Schritte mit gleicher `id`
würden sich in der Abbildung überschreiben).

---

## 6. Koordinatenräume

Das ist die häufigste Fehlerquelle. Es gibt **drei** Räume; ein Wert gehört immer genau zu einem.

| Raum | Einheit | Ursprung | Wo gültig |
|---|---|---|---|
| **Bildschirm** (screen) | physische Pixel des jeweiligen Monitors | Primärmonitor links oben; kann **negativ** sein | nur in `Spruce.App/Capture/` (Überlagerung, Win32); Typ `PixelPoint`/`PixelRect` |
| **Bitmap des virtuellen Bildschirms** | Pixel | links oben des Gesamtbildes aller Monitore | nur kurz im `CaptureFlow`; `VirtualScreen.ToBitmapRect` rechnet um |
| **Bild** (image) | Pixel des **zugeschnittenen** Bildes | links oben des (zugeschnittenen) Bildes | **alles ab der Aufnahme**: Annotationen, Editor, Treffertest, Maler; Typ `Point`/`Rect` (`double`) |

### 6.1 Grundregeln

1. **Spruce meldet sich als Per-Monitor-DPI-Aware v2 an** (`src/Spruce.App/app.manifest`) und nimmt in
   **physischen Pixeln** auf. Ein Ausschnitt von einem 150-%-Monitor ist also entsprechend größer und scharf.
   Die Bildschirmskalierung existiert danach nirgends mehr: **Annotationen kennen keine Skalierung.**
2. Das PNG trägt **96 dpi** (`pHYs`-Chunk, 3780 Pixel/Meter; `PngExporter`), damit Word es ohne
   eigenmächtige Umrechnung in 1:1-Größe einfügt.
3. **Bildschirmkoordinaten existieren nur innerhalb der Aufnahme-Überlagerung** und werden **einmal** beim
   Zuschneiden in Bildpixel umgerechnet (`CaptureFlow.Capture`: `VirtualScreen.ToBitmapRect` →
   `ScreenCapturer.Crop`).
4. Im Editor werden Mauspositionen **genau einmal** in Bildpixel umgerechnet: `CanvasView.ToImage`
   (Gegenstück `ToView`). Werkzeuge und `HitTesting` bekommen nur Bildkoordinaten. Toleranzen (Treffer,
   Griffe) werden in DIPs gedacht und durch `EditorViewModel.ViewScale` geteilt (`HitTolerance`,
   `HandleTolerance`), damit sie auf dem Bildschirm konstant groß bleiben. **Zoom 100 % = ein Gerätepixel** je Bildpixel
   (`ViewScale = Zoom / PixelsPerDip`, gesetzt von `CanvasView`, auch beim Wechsel auf einen Monitor mit anderer Skalierung).
5. **Zuschnitt-Konvention:** Objekte liegen im Raum des **zugeschnittenen** Bildes. Beim Zuschneiden
   verschiebt `CropOperation.Apply` alle Objekte um den negativen neuen Ursprung und rechnet `crop` in
   Original-Koordinaten (`Combine`); `Reset` verschiebt sie zurück. Der Maler (`SkiaAnnotationRenderer.Render`)
   schneidet die Quelle zu und zeichnet die Objekte **ohne zusätzliche Verschiebung** an ihren gespeicherten
   Koordinaten. Das gilt auch für `RenderContext.Source`: es ist das **zugeschnittene** Bild.
   Objekte außerhalb des neuen Bildes bleiben erhalten (der Zuschnitt ist nicht destruktiv).

### 6.2 Durchgerechnetes Beispiel

Zwei Monitore: **A** primär, 1920×1080 bei 100 %, Ursprung (0, 0). **B** links daneben, 2560×1440 bei 150 %
(physische Pixel), 180 px höher: Ursprung (−2560, −180).

1. Virtueller Bildschirm = kleinstes Rechteck um beide: `VirtualScreen.Bounds` = `(X −2560, Y −180, W 4480, H 1440)`.
   Die Bitmap von `CaptureVirtualScreen` hat diese Größe; ihr Pixel (0, 0) liegt auf Bildschirmposition (−2560, −180).
2. Der Nutzer zieht in der Überlagerung auf Monitor B einen Bereich bei Bildschirm `(−2000, 100)`, 400×300.
   Umrechnung in die Bitmap: `ToBitmapRect` = `(−2000 − (−2560), 100 − (−180))` = **(560, 280, 400, 300)**.
3. `ScreenCapturer.Crop` schneidet dort aus. Die Aufnahme ist ein **400×300-Pixel-PNG**, egal wie die
   Skalierung von B ist. In Word erscheint sie mit 96 dpi als 400 px breit. Ab jetzt gibt es nur noch den
   Bildraum, Ursprung links oben **im PNG**.
4. Im Editor legt der Nutzer einen Schritt auf den Bildpunkt `(410, 170)` (Mausposition → Bild über
   `CanvasView.ToImage`, bei Zoom 2, also zwei Gerätepixeln je Bildpixel, ist es die Mausposition in Gerätepixeln geteilt durch 2 plus Scroll-Versatz). Gespeichert wird
   `"at": [410, 170]`. (Das Beispiel nimmt ein größeres Bild an; die Zahlen dienen nur der Rechnung.)
5. Er schneidet das Bild auf `x 40, y 30, 1200×700` (bezogen auf das aktuelle Bild) zu. `CropOperation.Apply`
   verschiebt den Schritt auf `(410 − 40, 170 − 30)` = **(370, 140)** und setzt `crop` auf
   `{x:40, y:30, w:1200, h:700}` (bezogen auf das Original). Im Editor liegt der Schritt unverändert auf
   demselben Bildinhalt.
6. „Zuschnitt zurücksetzen" (`CropOperation.Reset`) verschiebt ihn wieder auf (410, 170).

**Typische Fehler:** Skalierungsfaktor auf Annotationen anwenden (falsch — die gibt es nicht); den
`crop`-Ursprung auf Objekte addieren, die schon im zugeschnittenen Raum liegen; Maus-Pixel statt Bildpixel an
`HitTesting` geben; `RenderContext.Source` für unzugeschnitten halten.

---

## 7. So erweiterst du Spruce

Die Rezepte stehen in einer eigenen Datei, **[`docs/ERWEITERN.md`](docs/ERWEITERN.md)** — jedes mit Skelett, jedes an einer Kopie des
Projekts durchgespielt. Hier nur der Wegweiser; vorher die Leitplanken aus 1.3 und die harten Regeln in `CLAUDE.md` lesen.

| Ich will … | Rezept in `docs/ERWEITERN.md` |
|---|---|
| ein Werkzeug, das per Ziehen ein **neues Objekt** aufzieht | [2. Annotationswerkzeug mit neuem Objekttyp](docs/ERWEITERN.md#2-annotationswerkzeug-mit-neuem-objekttyp-ziehwerkzeug) |
| ein Werkzeug mit **mehreren Klicks oder Tasten** (Polygon-Art) | [3. Zeichenflächen-Modus](docs/ERWEITERN.md#3-werkzeug-aus-mehreren-klicks-oder-tasten-zeichenflächen-modus) |
| ein Werkzeug für ein **vorhandenes Objekt** | [4. Vorhandenen Objekttyp wiederverwenden](docs/ERWEITERN.md#4-werkzeug-mit-vorhandenem-objekttyp) |
| ein Werkzeug **testen** (STA-Hilfe, Aufbau, was sich nicht simulieren lässt) | [5. Der Testaufbau](docs/ERWEITERN.md#5-ein-werkzeug-testen-der-testaufbau) |
| einen Effekt auf das ganze Bild | [6. Bildweiter Effekt](docs/ERWEITERN.md#6-einen-bildweiten-effekt-hinzufügen) |
| eine globale Tastenkombination | [7. Hotkey-Aktion](docs/ERWEITERN.md#7-eine-neue-hotkey-aktion-hinzufügen) |
| eine Einstellung | [8. Einstellung](docs/ERWEITERN.md#8-eine-neue-einstellung-hinzufügen) |
| einen Befehl im Arbeitsbereich | [9. Arbeitsbereich-Befehl](docs/ERWEITERN.md#9-einen-neuen-befehl-im-arbeitsbereich-fenster-hinzufügen) |

---

## 8. Entscheidungen und ihre Gründe

Dies sind die Entscheidungen aus Design und Bau, die man später sonst „verbessern" würde. **Vor einer Änderung den Grund
lesen.** Jeder Eintrag sagt, *was* entschieden wurde, *warum* — und *was es kostet, falls es falsch war*, damit der
Maintainer es bewusst wieder aufmachen kann. Die Kennungen **R1 … R30** stammen aus dem Bauprotokoll: Entscheidungen, die der
Bauleiter an Stelle des Besitzers traf (das Protokoll und der im Text gelegentlich erwähnte Umsetzungsplan sind nicht Teil des
Repositorys). Sie bleiben als Kennung stehen, weil Code und Dokumente auf sie verweisen. **Überholte**
Entscheidungen sind ausdrücklich gekennzeichnet; sie gelten nicht mehr, stehen aber da, weil man sonst die alte Fassung für die
gültige hält. Die Gliederung: [Plattform](#plattform-und-auslieferung) · [Daten](#daten) ·
[Zeichnen und Editor](#zeichnen-und-editor) · [Aufnahme, Hotkeys, System](#aufnahme-hotkeys-system) ·
[Projektstruktur und Test](#projektstruktur-und-test) · [Entscheidungen der letzten Runde](#entscheidungen-der-letzten-runde-ohne-r-nummer).

| Kennung | Thema | Stand |
|---|---|---|
| R1, R9, R10 | Bauprozess (Git-Setup, gebündelte Aufgaben, parallele Reviews) | erledigt, ohne Folgen für den Code |
| R2, R3 | Projektdatei `.slnx`; keine veralteten SkiaSharp-Aufrufe | gilt |
| R4 | eigenes Flag-Enum `HotkeyModifiers` in Core | gilt |
| R5 | Infobereich über WinForms-`NotifyIcon` | gilt |
| R6 | Arbeitsbereich ohne Fremdbibliothek | gilt |
| R7 | JSON-Feldnamen folgen dem Code, nicht dem ersten Entwurf | gilt |
| R8 | Hervorhebung: Modellvorgabe Tannengrün, Deckkraft 0,4 | gilt, vom Werkzeug durch R16 überlagert |
| R11 | Objekte liegen im Raum des zugeschnittenen Bildes | gilt |
| R12 | Bereichs-Maler ignorieren die Drehung | gilt |
| R13 | `pHYs` 3780 statt 3779 | gilt |
| R14 | „Letzter Bereich" nur nach Bereichsaufnahmen | gilt |
| R15 | „Speichern unter" als Pflichtfunktion mit Standarddialog | gilt; **Taste überholt durch R24** |
| R16 | Hervorhebungs-Werkzeug beginnt gelb | gilt |
| R17 | Eigenschaftsänderungen am gleichen Typ ändern die Vorgaben | gilt; **überholt die frühere Regel „Änderungen berühren die Vorgaben nie"** |
| R18 | Klick auf einen vorhandenen Schritt wählt ihn | gilt |
| R19 | zweites Testprojekt `Spruce.App.Tests` | gilt |
| R20 | fehlender Druck-Taste-Schalter gilt nur unter Windows 11 als „belegt" | gilt |
| R21 | zweiter Start öffnet den Arbeitsbereich | gilt |
| R22 | Polygon als geschlossenes `FreehandObject`, ohne Füllung | gilt |
| R23 | genau zwei Registrywerte, nur auf Ankreuzen | gilt |
| R24 | „Speichern unter" ist F12 | gilt; ersetzt die Taste aus R15 |
| R25 | Löschen geht in den Papierkorb | gilt; **überholt das endgültige Löschen** |
| R26 | eigener kleiner Hinweis statt Tray-Ballon | gilt; **überholt den Ballon** |
| R27 | Kindfenster-Erkennung mit Mausrad | gilt; **überholt „nur Fenster der obersten Ebene"** |
| R28 | Schritt-Reihenfolge änderbar (früher/später, „Nummer") | gilt |
| R29 | Laufwerke ohne Papierkorb: endgültiges Löschen nach der Rückfrage | gilt |
| R30 | Polygon unter drei Ecken sperrt Speichern/Kopieren/Übernehmen | gilt |

### Plattform und Auslieferung

- **C# / .NET 10 LTS, WPF, SkiaSharp** (Weg A im Design). Electron (Bildschirmaufnahme/Hotkeys bei gemischter
  Skalierung unzuverlässig, 150–200 MB) und Avalonia (die schwierige Aufnahme bliebe Win32-spezifisch) wurden
  verworfen. LTS statt „neueste": ein Werkzeug, das Jahre laufen soll, steht auf langfristig gepflegtem Grund.
- **Eine EXE, eigenständig** (`PublishSingleFile`, `SelfContained`, `win-x64`, Kompression): keine Runtime beim
  Nutzer. Das ist eine Eigenschaft von `src/Spruce.App/Spruce.App.csproj`; die EXE heißt wegen
  `AssemblyName` **`Spruce.exe`**, der Namensraum bleibt `Spruce.App`.
- **Native Bibliotheken werden nach `%TEMP%\.net\Spruce\…` entpackt** und das ist so gewollt. Das Verzeichnis
  lässt sich nur **vor** dem Prozessstart über `DOTNET_BUNDLE_EXTRACT_BASE_DIR` umlenken, nicht aus der laufenden
  Anwendung. Dort liegt ausgelieferter Programmcode, keine Nutzerdaten — **alle** Nutzerdaten bleiben unter
  `SpruceData/`. Windows räumt das Verzeichnis **nicht** auf (anders als das Design annahm); es darf jederzeit gelöscht
  werden (es wird beim nächsten Start neu angelegt).
- **Keine Debug-Symbole im Release** (`DebugType none`, Release-Bedingung in beiden `.csproj`); die 95 MB
  `libSkiaSharp.pdb`, die `dotnet publish` mitkopiert, entfernt `build/publish.ps1`.
- **DEBUG-Schalter nur in `#if DEBUG`.** Im Release-Build existiert kein einziger `--debug-…`-Text (geprüft).
- Version steht in der csproj (`<Version>1.3.0</Version>`) und erscheint in den Einstellungen („System"). Jede
  Version bekommt ein Git-Tag `vX.Y.Z` und einen Abschnitt in `CHANGELOG.md`; die csproj im selben Commit nachziehen.
- **Ausgeliefert wird ein ZIP** mit `Spruce.exe`, `LICENSE.txt`, `NOTICE.txt` und `THIRD-PARTY-NOTICES.txt` im
  Wurzelordner. Die EXE allein bleibt lauffähig; die Textdateien braucht die Weitergabe, weil .NET und SkiaSharp
  (MIT) sowie die in `libSkiaSharp.dll` gelinkten Bibliotheken (BSD, Apache 2.0, zlib, libpng, IJG) verlangen, dass
  ihre Lizenztexte der Binärdatei beiliegen, und die GPL dasselbe für Spruce.
- **R2 · `.slnx` statt `.sln`.** *Entschieden:* die Lösungsdatei bleibt im neuen XML-Format, das die SDK 10 standardmäßig anlegt.
  *Grund:* Standard der Werkzeugkette, kein Handgriff. *Kostet, falls falsch:* sehr alte Entwicklungsumgebungen öffnen die
  Datei nicht; ein Rückweg zu `.sln` ist reine Dateiarbeit ohne Wirkung auf den Code. `InvariantGlobalization` ist `false`
  (deutsche Formatierung).
- **R3 · Keine veralteten SkiaSharp-Aufrufe.** *Entschieden:* `SKSamplingOptions` statt `SKFilterQuality`, `DrawText` mit
  `SKTextAlign` usw., damit der Build warnungsfrei ist (`CLAUDE.md` Regel 9). *Grund:* eine ausgeschaltete Warnung verdeckt
  die nächste echte. *Kostet:* nichts; eine neue SkiaSharp-Hauptversion kann weitere Aufrufe veralten lassen — dann
  anpassen, nicht die Warnung unterdrücken.

### Daten

- **Drei Dateien pro bearbeiteter Aufnahme** (PNG, `.src.png`, JSON; plus Vorschau). Das PNG muss für Windows
  ein normales Bild sein; das Original macht Zuschnitt/Unkenntlich rückgängig; das JSON beschreibt, was darüber liegt.
- **Nebendateien erst beim ersten Bearbeiten** (spart Platz für die vielen nie bearbeiteten Aufnahmen).
- **Speichern überschreibt das PNG** unter gleichem Namen; keine Versionskette (Word bettet beim Einfügen eine
  eigene Kopie ein).
- **Der Dateiname ist der einzige Bezeichner** (Zeitstempel); keine Titel, keine Schlagworte.
- **Ein Arbeitsbereich = ein Unterordner.** Standardmäßig einer, Umschalter erst ab dem zweiten (Option, kein Standard).
- **R7 · JSON-Feldnamen folgen der Implementierung**, nicht dem ersten Entwurf im Design (dort stand `numbering.start`,
  `head`, eine gespeicherte Schrittnummer). *Grund:* der Entwurf stammte aus der Zeit vor „Nummern abgeleitet". Das
  Design-Dokument 5.1 wurde angepasst. *Kostet:* nichts.
- **R11 · Annotationen liegen im Raum des *zugeschnittenen* Bildes** (Kapitel 6). *Grund:* `CropOperation` verschiebt
  Objekte mit; sonst müsste jeder Maler, jeder Treffertest und jede Maus-Umrechnung den Zuschnitt kennen. Ein früher
  Review-Befund „Objekte nicht um den Zuschnitt verschoben" war ein Missverständnis; die Konvention ist in Kommentar und
  Tests (`RendererCropTests`) festgenagelt. *Kostet, falls verletzt:* jeder zugeschnittene Export setzt die Annotationen
  an die falsche Stelle — deshalb die Tests.
- **Nummern abgeleitet, nie gespeichert** (Lücken schließen sich, Reihenfolge änderbar, R28).
- **Rückgängig über Komplettkopien des Dokuments** (JSON-Rundlauf, `UndoStack`, 50 Stufen): einfach und sicher
  bei dieser Dokumentgröße; keine Befehlsobjekte pro Werkzeug, die man beim Erweitern vergessen könnte.
- **Atomar schreiben** (temp + Move) überall — **pro Datei**. Das Paar aus JSON und PNG ist nicht atomar; die Reihenfolge
  (`.src.png`, JSON, PNG) sorgt dafür, dass ein Fehler dazwischen ein editierbares Bild hinterlässt (4.3). Eine unlesbare
  Sidecar-Datei wird nie überschrieben.
- **R13 · `pHYs` 3780, nicht 3779.** `96 × 39,3701 = 3779,5`, gerundet **3780** (das schreiben auch Windows-Werkzeuge); der
  Plan hatte fälschlich 3779 (abgerundet). Das PNG trägt 96 dpi, damit Word es unverändert einfügt. *Kostet:* nichts; der Test
  prüft 3780 und `ReadDpi == 96`.

### Zeichnen und Editor

- **Ein Zeichner für alles:** der Editor zeigt, was `SkiaAnnotationRenderer` + `ImageEffectsRenderer` erzeugen,
  also exakt das exportierte Bild. Kein zweiter WPF-Zeichenweg, der abweichen könnte.
- **Der Störer deckt immer vollständig und deckend ab** (ignoriert Deckkraft, Schatten, Drehung): eine
  durchscheinende „Unkenntlichmachung" würde Inhalt verraten; das ist ein Sicherheitsmerkmal.
- **Werkzeuge halten Zustand pro Mausgeste**, deshalb bekommt **jedes Editor-Fenster eigene Instanzen**
  (`ToolRegistry.All` ist eine Liste von Fabriken, `CreateTools()` baut den Satz).
- **Fähigkeiten als Attribut** (`[Capabilities]`) statt Listen in der Oberfläche: ein neuer Typ nennt seine
  Regler an genau einer Stelle (an der Klasse).
- **`EditSession` (Rückgängig, Auswahl, Dirty, Schreibschutz) liegt in Core** und ist ohne Fenster getestet;
  `EditorViewModel` ist die dünne WPF-Hülle.
- **Zoom 100 % = ein Gerätepixel je Bildpixel**, auch bei 125/150 % Monitorskalierung (`ViewScale = Zoom / PixelsPerDip`,
  Kapitel 6.1). *Grund:* bei „100 % = ein DIP" erschien jede Aufnahme auf skalierten Monitoren vergrößert und unscharf
  nachgerechnet. *Kostet:* Toleranzen für Treffer und Griffe müssen durch `ViewScale` geteilt werden (jedes neue Werkzeug).
- **R8 · Hervorhebung: das *Modell* ist Tannengrün mit Deckkraft 0,4.** *Entschieden:* `HighlightObject` erbt die globale
  Vorgabefarbe `#1F5C3A`, hat aber `Opacity` 0,4 (ein Marker muss durchscheinen); die globale Farbregel gilt der *Farbe*.
  *Kostet:* eine von Hand geschriebene `highlight`-Datei ohne Farbfeld wäre grün; das ist die Einzeiler-Änderung in
  `HighlightObject`.
- **R16 · Das Hervorhebungs-*Werkzeug* beginnt gelb `#F9AB00`.** *Grund:* ein tannengrüner Marker über Text ist unbrauchbar. Die
  Farbe des Markers wird deshalb nicht in die Einstellungen zurückgeschrieben (`PersistsColorToSettings`, ebenso beim Störer).
  *Kostet:* nichts; die Vorgabe steht im Werkzeug (`HighlightTool`).
- **R12 · Bereichs-Maler (Unkenntlich, Störer, Lupe) ignorieren die Drehung.** *Grund:* sie lesen Pixel des Bildes bzw. decken
  Flächen ab; ein gedrehter Zeichenbereich würde die gelesenen Pixel mitdrehen. Der Editor bietet für sie keinen Drehgriff
  (`HitTesting.CanRotate`); bei der Lupe ist `zoom` nur Hinweis, maßgeblich sind `sourceBounds`/`targetBounds`. *Kostet:* man
  kann einen Weichzeichner nicht schräg legen; wer es braucht, muss den Maler so bauen, dass er den *Ausschnitt* dreht, aber
  die Pixel ungedreht liest.
- **R17 · Vorgaben folgen Änderungen am gleichen Objekttyp.** *Entschieden:* Zeichnet der Nutzer einen Pfeil und färbt ihn um,
  nimmt der nächste Pfeil diese Farbe — aber nur, wenn ein Objekt **des Typs des aktiven Werkzeugs** geändert wird; bei aktivem
  Auswahlwerkzeug bleiben die Vorgaben unberührt (`ToolDefaults.EditFromSelection`). *Überholt* die frühere Regel, Eigenschafts-
  änderungen am Objekt änderten die Vorgaben nie. *Grund:* „Pfeil zeichnen, umfärben, nächsten Pfeil in derselben Farbe
  erwarten" ist das Verhalten, das man erwartet. *Kostet:* wer *einen* Pfeil umfärbt und die anderen grün lassen will, muss
  zurückfärben; der Vergleich geht nach Objekt*typ*, nicht nach Werkzeug (`docs/ERWEITERN.md` 4).
- **R18 · Klick auf einen vorhandenen Schritt wählt/verschiebt ihn**, statt einen neuen zu setzen. *Grund:* beim Zugreifen nach einer
  vorhandenen Nummer soll nicht ungewollt eine neue entstehen (der Bauleiter übernahm diese Lesart des Implementierers). *Kostet:* auf eine vorhandene Nummer lässt sich keine zweite setzen
  (daneben klicken und verschieben, oder `Strg+D`).
- **Größe eines Schritts: vier Eckgriffe oder Regler „Größe"** (`StepObject.MinSize`–`MaxSize`). Der Mittelpunkt bleibt beim Ziehen
  stehen, damit die Nummer weiter auf ihre Stelle zeigt. Mit aktivem Schritt-Werkzeug übernimmt der nächste Schritt die gezogene
  Größe (wie beim Regler), mit dem Auswahl-Werkzeug nicht. *Kostet:* nahe an den Griffen des gewählten Schritts lässt sich kein
  neuer setzen. Die Reichweite der Griffe ist auf einen Anteil der Größe begrenzt (`HitTesting.HandleAt`), sonst ließe sich ein
  kleiner Schritt in verkleinerter Ansicht nicht mehr verschieben.
- **R22 · Polygon ist ein geschlossenes `FreehandObject`, ohne Füllung.** *Entschieden:* das Polygon-Werkzeug (`P`) erzeugt
  `FreehandObject` mit `closed: true`; der Maler zeichnet gerade Kanten und die Schlusskante, nur Umriss. *Grund:* kein neuer
  Typ, kein Format-, Maler-, Treffertest-Eingriff, alte Dateien laden unverändert. *Kostet:* **keine gefüllten Polygone**;
  ein echter Polygon-Typ mit Füllung wäre ein neuer Typ (Rezept 2) und eine Entscheidung, was mit bestehenden
  `closed`-Freihand-Objekten geschieht.
- **R30 · Ein Polygon mit weniger als drei Ecken sperrt Speichern, Kopieren und Übernehmen.** *Entschieden:* Enter/Doppelklick
  mit zu wenigen Ecken schließt nichts, das Polygon bleibt stehen, die Statusleiste sagt es; `Strg+S`, `Strg+C` und
  `Strg+Eingabe` schließen ein laufendes Polygon ab drei Ecken zuerst, darunter tun sie **nichts**, bis man weitere Ecken setzt
  oder mit `Esc` verwirft. *Grund:* sonst würde „Übernehmen" das Fenster schließen und die halbe Eingabe stumm verlieren.
  *Kostet:* wer mitten im Polygon speichern will, muss erst `Esc` drücken.
- **R28 · Schritt-Reihenfolge änderbar.** *Entschieden:* Kontextmenü „Schritt früher/später" (`Strg+Alt+↑/↓`) und das Feld
  „Nummer" in der Eigenschaften-Leiste (`StepOrder`); jeder Griff ist **eine** Rückgängig-Stufe, andere Objekte behalten ihren Platz in
  der Liste. *Grund:* Design 6.3 verlangt „in der Folge verschieben". *Kostet:* `Strg+Alt+↑/↓` ist auf deutschen Tastaturen
  `AltGr+Pfeil`, und manche Grafiktreiber drehen damit den Bildschirm (11.3).
- **R15 · „Speichern unter" ist Pflichtfunktion des Designs, mit dem Standard-Dateidialog.** *Entschieden:* der Plan hatte sie
  vergessen; sie ist nachgerüstet (Menü „Bild"). Der Dialog ist **vom Nutzer ausgelöst** und damit kein Verstoß gegen Anti-Ziel 1;
  `ExportTargetGuard` verhindert, dass er Spruce-Dateien überschreibt. *Kostet:* es ist der einzige Systemdialog im Programm;
  sollte er einmal unerwünscht sein, bliebe ein fester Exportordner. Die Taste war ursprünglich `Strg+Umschalt+S` — **überholt durch R24**.
- **R24 · „Speichern unter" ist `F12`.** *Entschieden:* `Strg+Umschalt+S` ist auf Rechnern, auf denen die Druck-Taste belegt
  ist, Spruces **eigene globale Rückfall-Kombination**; ein globaler Hotkey gewinnt immer und hätte eine Aufnahme gestartet.
  Seither stehen alle Editor-Kürzel in `EditorShortcuts`, und ein Test prüft sie gegen die globalen Hotkeys und `HotkeyPlan`.
  *Kostet:* `F12` ist ungewöhnlich; sie zu ändern ist **eine** Zeile in `EditorShortcuts.All` (darauf achten, dass der neue
  Wert kein globaler Hotkey ist).

### Aufnahme, Hotkeys, System

- **Zwischenablage über Win32 statt WPF-`Clipboard`/`DataObject`:** WPF kann kein rohes `CF_DIBV5` setzen
  (es konvertiert nur `BitmapSource` und verliert den Alphakanal; Schlagschatten/abgerundete Ecken würden in Word
  schwarz). `ClipboardService` legt vier Formate zugleich ab (`PNG`, `CF_DIBV5`, `CF_DIB`, `CF_HDROP`), jedes als
  `GlobalAlloc`-Speicher, damit der Inhalt **nach Programmende erhalten** bleibt. `CF_DIB` ist auf Weiß aufgezogen.
  Immer das **flache** Bild, nie die Vektor-Ebene.
- **Aufnahme in physischen Pixeln, Per-Monitor-DPI-Aware v2** (Kapitel 6).
- **Druck-Taste unter Windows 11:** Windows reserviert sie für das Snipping Tool, `RegisterHotKey` scheitert mit
  Fehler 1409. Spruce fällt dann **still** (nur Log) für `Druck` auf `Strg+Umschalt+S` und für `Strg+Druck`
  auf `Strg+Umschalt+D` zurück (`HotkeyPlan`) — jede der beiden Aktionen **einzeln**; `Alt+Druck` und `Umschalt+Druck` bleiben
  unbelegt, wenn belegt. Die Einstellung „Druck-Taste für Spruce übernehmen" schreibt den Windows-Schalter
  `HKCU\Control Panel\Keyboard\PrintScreenKeyForSnippingTool` (0 = frei). Der Nutzer entscheidet; Spruce drängt sich nicht auf.
  (Auf dem Entwicklungsrechner hält ein zweites Programm alle Druck-Kombinationen — der Rückfall wurde dort live bestätigt.)
- **Hotkeys sind per Anklicken und Drücken änderbar** (`HotkeyBox`), wirken sofort, Konflikte erscheinen im Feld. Hotkeys werden als
  Text („Ctrl+PrintScreen") gespeichert.
- **Eine gemeinsame Überlagerungs-Basis** (`FrozenScreenOverlayWindow`) für Aufnahme-Überlagerung und
  Bildschirm-Farbpipette: gemeinsame Sicherheitslogik (randlos, immer oben, physische Pixel, zuverlässig in den
  Vordergrund, beendet bei Fokusverlust/Esc/Rechtsklick) steht **einmal** da; `ScreenOverlayGate` verhindert zwei
  Überlagerungen zugleich.
- **Einzelinstanz pro EXE-Ordner** (benanntes Event + Pipe, Name aus dem Pfad): zwei portable Kopien in
  verschiedenen Ordnern laufen nebeneinander.
- **Kein Netzwerk, keine Telemetrie, keine Update-Prüfung.** Fehler nur ins Log / als kleiner Hinweis am Infobereich.
- **Autostart über den `Run`-Schlüssel des Nutzers**, der Pfad wird beim Start still berichtigt, wenn die EXE
  verschoben wurde (`AutostartService.RepairIfStale`; nur wenn der Eintrag schon besteht). Vorgabe: aus.
- **R4 · `HotkeyModifiers` ist ein eigenes Flag-Enum in Core** mit den Win32-`MOD_*`-Werten (`None=0, Alt=1, Ctrl=2, Shift=4,
  Win=8`), nicht WPFs `ModifierKeys`. *Grund:* Core darf WPF nicht kennen. *Kostet:* eine kleine Abbildung in der App
  (`HotkeyKeyMap`) und ein zweiter Modifikator-Typ, den man bei Änderungen im Blick halten muss.
- **R5 · Infobereich über WinForms-`NotifyIcon`.** *Grund:* WPF hat kein Tray-Symbol; die einfachste verlässliche Lösung ist
  `UseWindowsForms=true`. Das Symbol ist die einzige dauerhafte Präsenz; das Programm erscheint beim Start **nicht** in der
  Taskleiste. *Kostet:* etwas Größe und WinForms-Typen in der App (z. B. `SystemInformation.DoubleClickTime` im `PolygonTool`); der Tausch gegen
  `Shell_NotifyIcon` bliebe auf `Tray/TrayIcon.cs` beschränkt.
- **R6 · Arbeitsbereich ohne Fremdbibliothek.** *Entschieden:* ein Raster aus WPF-Bordmitteln mit träge geladenen
  Vorschaubildern statt eines Pakets für einen „VirtualizingWrapPanel" (Regel: keine neuen NuGet-Pakete ohne Absprache).
  *Kostet:* virtualisiert wird nur nach ganzen Tagesgruppen — bei Tausenden Aufnahmen an **einem** Tag wird es träge (11.3).
- **R14 · „Letzten Bereich erneut aufnehmen" meint den zuletzt von Hand gezogenen Bereich.** *Entschieden:* gespeichert wird er
  nur nach Bereichsaufnahmen (und nach „letzter Bereich" selbst), nicht nach Fenster- oder Vollbildaufnahmen, und nur, wenn er einen
  aktuellen Monitor schneidet. *Kostet:* nach einer Fensteraufnahme ist „letzter Bereich" nicht das Fenster; die Bedingung steht
  in `CaptureFlow.Capture` (`RememberRegion`), leicht zu ändern.
- **R20 · Ein fehlender Druck-Taste-Schalter gilt nur unter Windows 11 als „belegt".** *Entschieden:* fehlt der Registrywert
  `PrintScreenKeyForSnippingTool`, nimmt `PrintScreenPolicy` den Windows-Vorgabewert an — und der ist erst ab Build 22000
  „Snipping Tool hat die Taste". *Kostet:* ändert eine spätere Windows-Version den Vorgabewert, ist die Konstante
  `Windows11Build` anzupassen; im Zweifel zeigt das Einstellungsfenster einen falschen Ausgangszustand des Ankreuzfelds.
- **R21 · Ein zweiter Start öffnet den Arbeitsbereich der laufenden Instanz.** *Entschieden:* `SingleInstance.Signal` reicht den Start
  durch, `App` öffnet bzw. aktiviert das Arbeitsbereich-Fenster (Design 8: „reicht den Befehl weiter"). *Kostet:* Argumente des zweiten
  Starts werden weitergegeben, aber nicht ausgewertet; ein Kommandozeilen-Befehl („nimm auf") bräuchte eine Auswertung in
  `App.xaml.cs`.
- **R23 · Genau zwei Registrywerte darf Spruce schreiben, beide nur auf ausdrückliches Ankreuzen.** *Entschieden:* den
  Autostart-Eintrag und den Druck-Taste-Schalter (`CLAUDE.md` Regel 13). *Grund:* „portabel, keine Registry-Pflicht" und
  „drängt sich nicht auf"; beides sind sichtbare Ankreuzfelder, die der Nutzer selbst setzt. *Kostet:* ein dritter Wert
  (z. B. Dateiendung, Kontextmenü) braucht eine ausdrückliche Entscheidung des Maintainers; hier ändert man das Handbuch mit.
- **R25 · Löschen verschiebt in den Windows-Papierkorb.** *Entschieden:* `RecycleBinFileRemover` (`SHFileOperation` mit
  `FOF_ALLOWUNDO`, `FOF_NOCONFIRMATION`, `FOF_SILENT`, `FOF_NOERRORUI`) über den `IFileRemover` von `WorkspaceStore`; die Vorschau
  wird endgültig gelöscht. *Überholt* das endgültige Löschen. *Grund:* der Besitzer nutzt die Sammlung als Archiv; ein
  versehentliches Löschen soll rückholbar sein. *Kostet:* Papierkorb-Müll; und `SHFileOperation` ist **nie aufgerufen** worden
  (ein Test würde den echten Papierkorb füllen) — nur Flags und Pfadliste sind getestet, der Rest steht in der Handprüfliste.
- **R29 · Auf Laufwerken ohne Papierkorb löscht Windows endgültig.** *Entschieden:* akzeptiert (Netzlaufwerke, manche USB-Sticks);
  die zweistufige Rückfrage im Fenster („N Aufnahme(n) in den Papierkorb verschieben?" mit „Löschen") fragt schon vorher. *Grund:* die
  einzige eingebaute Alternative wäre ein Warndialog — ausgeschlossen (Anti-Ziel 1). *Kostet:* dauerhafter Verlust auf solchen
  Laufwerken nach ausdrücklicher Bestätigung; ein Schutz wäre die Prüfung des Laufwerks vor dem Löschen (Papierkorb vorhanden?)
  mit Verweigerung statt stillem Endgültig.
- **R26 · Eigener kleiner Hinweis statt Tray-Ballon.** *Entschieden:* `ToastNotifier`/`ToastWindow` (unten rechts am Rand des
  Monitors mit dem Infobereich, nie aktivierend, klick-durchlässig, ohne Ton, ca. 1,2 s, Fehler ca. 4 s; eine neue Meldung
  ersetzt die laufende). *Überholt* den Ballon. *Grund:* Windows 11 macht aus Ballons Benachrichtigungen mit Ton, die sich im
  Infocenter stapeln (rund zwanzig pro Word-Dokument). Der Hinweis ist kein Verstoß gegen Anti-Ziel 1 — solange er klein, am Rand und
  fokuslos bleibt. *Kostet:* ein eigenes Fenster, das gepflegt werden muss (DPI, mehrere Monitore); live nicht gesehen, daher in der
  Handprüfliste.
- **R27 · Fenster- und Kindfenster-Erkennung mit Mausrad, ohne UI Automation.** *Entschieden:* beim Start der Aufnahme wird ein
  Schnappschuss aller sichtbaren Fenster **und** ihrer sichtbaren Kindfenster gemacht (`WindowDetector.Snapshot`, `WindowTree`, höchstens
  2 000 Kindrechtecke, gemessen ca. 1,5 ms); beim Überfahren gilt das **tiefste** Rechteck, das Mausrad weitet es zum übergeordneten
  Fenster, zum ganzen Fenster, zum Monitor (und wieder zurück). *Überholt* „nur Fenster der obersten Ebene". *Grund:* Design 6.1
  verlangt Kindfenster; UI Automation ist zu langsam und bei Browsern unzuverlässig; die Zehntelsekunde geht vor. *Kostet:* die
  Schnappschusszeit beim Start (ab 50 ms steht eine Zeile im Log); Anwendungen mit sehr vielen Kindfenstern (Office, Explorer)
  sind unvermessen; Oberflächen ohne echte Kindfenster (Browser) liefern nur das Fenster.

### Projektstruktur und Test

- **Zwei Projekte** (Core/App) aus den Gründen in 2.1. Pflicht-Tests laut Design: JSON (Schreiben/Lesen), Nummernvergabe,
  Zuschnitt-/Koordinatenrechnung.
- **Namensraum-Kollision:** `Spruce.Core.Geometry.Point`/`Rect` heißen wie `System.Windows.Point`/`Rect`; im App-Code
  stehen deshalb Aliase (`CorePoint` u. ä.).
- **Zeilenenden:** Git warnt „LF will be replaced by CRLF"; das ist das erwartete Verhalten des Repos, kein Fehler.
- **R19 · Zweites Testprojekt `Spruce.App.Tests`.** *Entschieden:* die Werkzeuge hängen an WPF-Typen (`Key`, `Cursor`), brauchen
  also ein `net10.0-windows`-Testprojekt; die reine Logik soll auf plain `net10.0` testbar bleiben. *Kostet:* zwei Testläufe, und
  `Spruce.App` zeigt dem Testprojekt seine `internal`-Teile (`InternalsVisibleTo`); WPF-Tests brauchen einen STA-Thread
  (`docs/ERWEITERN.md` 5).
- **R1, R9, R10 · Bauprozess.** Git-Setup und SDK waren schon vorhanden (R1); kleine Aufgaben wurden gebündelt (R9) und Reviews liefen
  parallel zur nächsten Aufgabe (R10). Keine Folgen für den Code, aber: wer auf R9/R10 in alten Berichten stößt, kann sie ignorieren.

### Entscheidungen der letzten Runde (ohne R-Nummer)

Sie stammen aus der Durchsicht des ganzen Zweigs vor der ersten Nutzung; jede hat einen Test, soweit ein Test möglich war.

- **Eine Aufnahme geht nie verloren, weil das Speichern scheitert.** Volle Platte, gesperrter oder schreibgeschützter Ordner:
  das Bild kommt trotzdem in die Zwischenablage (ohne Dateiverweis), der Hinweis lautet „Nicht gespeichert, aber kopiert – Details in
  spruce.log", der Editor öffnet sich dann nicht (`CaptureFlow.Conclude`). *Kostet:* nichts; der echte Fehlerfall ist nur
  von Hand prüfbar.
- **JSON vor PNG** in `SaveEdited` (4.3): ein Fehler dazwischen lässt das Bild editierbar. *Kostet:* in diesem Fall ist das flache
  PNG (das, was Word bekommt) bis zum nächsten erfolgreichen Speichern veraltet.
- **Löschen und Umbenennen sind alles-oder-nichts** und geben dem PNG den letzten Platz (4.2): Original, JSON, dann PNG. Ein Fehler
  hinterlässt nie ein Sidecar, das aussieht wie eine fehlende Aufnahme, und nie ein editierbares Original ohne seine Annotationen.
- **Eine im Editor geöffnete Aufnahme lässt sich weder löschen noch umbenennen** („… ist im Editor geöffnet – bitte zuerst den Editor
  schließen"; `EditorLauncher.IsOpen`, `WorkspaceViewModel.RefuseWhileInEditor`).
- **Unlesbare Annotationsdatei:** der Editor zeigt das **fertige** Bild schreibgeschützt mit dem Grund (nie das unannotierte
  Original, das Kopieren/Übernehmen sonst herausgäbe) und fasst die Datei nie an.
- **Editor-Kürzel mit Modifikatoren verlangen genau diese Modifikatoren** (`EditorShortcuts.Find`): `Strg+Umschalt+C` kopiert nicht,
  `Strg+Alt+Z` macht nichts rückgängig. Folge: `Strg+Umschalt+D` dupliziert nicht (es ist ohnehin der globale Rückfall-Hotkey).
- **Die Überlagerung ignoriert einen Moment ohne Vordergrundfenster** (kurz beim Fensterwechsel) statt zu schließen;
  **das Arbeitsbereich-Fenster kommt zurück**, wenn eine daraus gestartete Aufnahme abgebrochen wird oder scheitert.
- **Das PNG wird je Aufnahme/Speichern einmal kodiert** und für Datei und Zwischenablage wiederverwendet; **`spruce.log` rollt bei
  ca. 1 MiB** nach `spruce.log.1` (eine Vorgängerdatei bleibt).

---

## 9. Bauen, Testen, Veröffentlichen

Voraussetzung: **.NET-10-SDK** (`dotnet --version` beginnt mit `10.`; eine `global.json` gibt es nicht), Windows. Befehle im
Repository-Stamm; unter PowerShell wie unter Git-Bash gleich.

| Zweck | Befehl |
|---|---|
| Alles bauen (muss **0 Warnungen, 0 Fehler** melden) | `dotnet build Spruce.slnx` |
| Alle Tests | `dotnet test Spruce.slnx` — alle grün. Die **Anzahl** steht am Ende der Ausgabe je Testprojekt („gesamt: N" bzw. englisch „Total: N"); sie steht hier absichtlich nicht, sie veraltet mit jedem Test |
| Nur Core / nur App | `dotnet test tests/Spruce.Core.Tests` · `dotnet test tests/Spruce.App.Tests` |
| Einzelne Tests | `dotnet test tests/Spruce.Core.Tests --filter "FullyQualifiedName~StepNumbering"` |
| **Portable EXE und Download-ZIP erzeugen** | `pwsh build/publish.ps1` → `publish/Spruce.exe` und `dist/Spruce_v.<Version>.zip` (das Skript gibt die Größen aus) |
| Debug-Fassung (für `--debug-…`) | `dotnet build src/Spruce.App` → `src/Spruce.App/bin/Debug/net10.0-windows/win-x64/Spruce.exe` |

`build/publish.ps1` ruft `dotnet publish src/Spruce.App/Spruce.App.csproj -c Release -r win-x64 -o publish`, löscht
mitkopierte `.pdb`-Dateien und zeigt die EXE-Größe. Die Einstellungen (Einzeldatei, eigenständig, Kompression,
Kennung, Version, Symbol) stehen in der `.csproj`, nicht im Skript. Ebenfalls in der `.csproj`: `LICENSE.txt`, `NOTICE.txt` und
`THIRD-PARTY-NOTICES.txt` aus dem Stamm werden **neben** die EXE kopiert (`CopyToPublishDirectory`,
`ExcludeFromSingleFile`). Danach packt das Skript die EXE und diese drei Dateien (nie `SpruceData/`) nach
`dist/Spruce_v.<Version>.zip`; die Version liest es aus der fertigen EXE. Das ZIP ist das Download-Paket (GitHub-Release).
Vorher prüft es, dass `NOTICE.txt` und `THIRD-PARTY-NOTICES.txt` genau die SkiaSharp- und .NET-Laufzeit-Version
dieses Builds nennen (aus `src/Spruce.App/obj/project.assets.json`), und bricht sonst ab. Der ganze Ablauf einer
neuen Version steht in [`docs/RELEASE.md`](docs/RELEASE.md).

**Lizenztexte aktuell halten.** Ändert sich die Version von SkiaSharp (`PackageReference` in beiden `.csproj`) oder
der .NET-Laufzeit (Laufzeit-Pakete der SDK, steht in `src/Spruce.App/obj/project.assets.json` unter
`downloadDependencies`), dann die Versionen im Abschnitt „Drittanbieter-Komponenten“ von `NOTICE.txt` anpassen und
`THIRD-PARTY-NOTICES.txt` neu zusammensetzen: unverändert `THIRD-PARTY-NOTICES.txt` und `LICENSE.txt` aus
`skiasharp.nativeassets.win32` bzw. `skiasharp`, `THIRD-PARTY-NOTICES.TXT` aus `microsoft.netcore.app.runtime.win-x64`
und `LICENSE` aus `microsoft.windowsdesktop.app.runtime.win-x64` (alle im NuGet-Cache `%USERPROFILE%\.nuget\packages\`), dazu `build/notices/wuffs-LICENSE.txt`.
Stand der ersten GitHub-Fassung: SkiaSharp 4.156.0, .NET 10.0.16.

**Veröffentlichung prüfen, ohne den Arbeitsplatz zu stören** (so wurde Version 1.0.0 geprüft): `Spruce.exe`
in einen **frischen leeren Ordner** unter `%TEMP%` kopieren, starten, ca. 5 Sekunden warten, dann prüfen:
Prozess läuft **ohne Fenster** (`MainWindowHandle` = 0, Symbol im Infobereich); neben der EXE sind
`SpruceData/Workspaces/Standard/` und `SpruceData/settings.json` (und `spruce.log`) entstanden, **sonst nichts**;
Prozess beenden, Ordner löschen. Dabei **nicht** aufnehmen, nicht die Zwischenablage anfassen, weder Autostart
noch Druck-Taste-Schalter einschalten. (Beim Start werden kurz Hotkeys registriert; der Rest der Handprüfung
steht in [Kapitel 12](#12-handprüfliste).)

Hinweise: Der erste Start entpackt die nativen Bibliotheken nach `%TEMP%\.net\Spruce\…` (dauert einen
Moment; danach schnell). Zwei Kopien in verschiedenen Ordnern haben je eigene `SpruceData/`.

---

## 10. Sichtprüfung ohne Bildschirm

Die KI, die Spruce erweitert, sieht den Bildschirm nicht und darf ihn nicht stören. Deshalb gibt es in
**Debug-Builds** Schalter, die ein Fenster **unsichtbar** layouten und als PNG speichern, mit künstlichen Daten
in einem Wegwerf-Ordner unter `%TEMP%\spruce-render-<guid>` (wird wieder gelöscht). Sie zeigen nie ein Fenster,
beenden den Prozess selbst und verwenden nie `SpruceData/` des Nutzers. Aufruf mit der Debug-EXE
(`src/Spruce.App/bin/Debug/net10.0-windows/win-x64/Spruce.exe`, vorher `dotnet build src/Spruce.App`):

| Schalter | Wirkung |
|---|---|
| `--debug-render-editor <aus.png> [Skalierung]` | Editor mit je einem Objekt jedes Typs (und einem Polygon), Pfeil-Werkzeug aktiv, 1100×720. Optional ein Monitor-Maßstab zum Emulieren, z. B. `1.5` (150 %): prüft „100 % = ein Gerätepixel" |
| `--debug-render-editor-effects <aus.png>` | wie oben, Effekte-Seitenleiste offen (Schatten-Rahmen, Ecken, Rand, Wasserzeichen) |
| `--debug-render-editor-step <aus.png>` | wie oben, dritter Schritt gewählt (vergrößert, zählt mit 5 weiter): Eckgriffe, Felder „Nummer" und „Weiter mit" |
| `--debug-render-editor-text <aus.png>` | wie oben, ein Text gewählt: die Leiste zeigt „Farbe · Füllung · Rahmen · Schrift …" |
| `--debug-render-editor-grid <aus.png> [Breite]` | wie oben mit Raster (Abstand 20, Sichtbarkeit 30 %) und einem waagerechten Pfeil; optionale Fensterbreite (z. B. `940` = Mindestbreite, prüft die Werkzeugleiste). Schreibt zusätzlich `<aus>-popup.png` (das Klappfeld des Raster-Knopfs) |
| `--debug-render-toast <aus.png>` | der kleine Hinweis über einer nachgestellten Taskleiste |
| `--debug-render-workspace <aus.png>` | Arbeitsbereich mit synthetischen Aufnahmen |
| `--debug-render-settings <aus.png>` | Einstellungen, vier Dateien: `<aus>-aufnahme.png`, `-arbeitsbereiche.png`, `-darstellung.png`, `-system.png` (mit Fakes, ohne Registry/Hotkeys) |
| `--debug-render-info <aus.png>` | das Info-Fenster |
| `--debug-hotkeys` | registriert die Hotkeys, schreibt die Tabelle (`effective=…`, `fallback=…`) ins Log, beendet sich (**registriert wirklich kurz Hotkeys** und legt `SpruceData/` neben der Debug-EXE an — nicht für „nur ansehen") |
| `--debug-make-icon <aus.ico> <vorschau.png>` | erzeugt das Symbol neu (Kapitel 3, `Assets/IconGenerator.cs`) |

**Der Ausgabepfad:** ein **relativer** Pfad gilt ab dem **Arbeitsverzeichnis des Aufrufers**, nicht ab der EXE (geprüft); im Zweifel einen
absoluten Pfad angeben. Die EXE ist eine Fenster-Anwendung: PowerShell wartet nur mit `Start-Process … -Wait`, sonst kehrt die
Eingabeaufforderung zurück, bevor das PNG da ist.

Beispiel (PowerShell):

```powershell
dotnet build src/Spruce.App
$exe = "src\Spruce.App\bin\Debug\net10.0-windows\win-x64\Spruce.exe"
Start-Process $exe -ArgumentList "--debug-render-editor", "$env:TEMP\editor.png" -Wait
```

**Arbeitsweise bei Oberflächenänderungen (Pflicht):** ändern → bauen → passenden Schalter ausführen → **das PNG
ansehen** (als Bild öffnen, nicht nur „Exit 0" glauben) → erst dann behaupten, die Änderung funktioniere.
Ein neues Werkzeug/Objekt gehört in `EditorDebugRender.BuildDocument()`, ein neues Fenster braucht einen
eigenen `…DebugRender` nach demselben Muster (Fenster erzeugen, nie `Show()`, `UpdateLayout`, in eine
`RenderTargetBitmap` zeichnen, als PNG speichern). Die Schalter sind in `App.xaml.cs` in `#if DEBUG` eingehängt,
**vor** der Einzelinstanz-Prüfung. Aktuelle Ergebnisse liegen in `docs/preview/*.png`.

Grenzen dieser Methode: sie zeigt Layout und Zeichnung, **nicht** Verhalten mit Maus/Tastatur, Fokus,
Mehrmonitor-Skalierung, Zwischenablage oder Hotkeys — dafür gibt es Kapitel 12.

---

## 11. Bekannte Grenzen und Ideen für später

### 11.1 Vom Besitzer vorgemerkte Zukunftsfunktionen

- **OCR** — Text aus einem Bildbereich auslesen. Ausdrücklich als Zukunftsfeature vermerkt. Passender
  Einstieg: ein Bereichs-Werkzeug im Editor (wie `ObfuscateTool`), das über die Windows-OCR-API den Text in die
  Zwischenablage legt — Achtung Kapitel 1: kein Netzwerk, also nur lokale OCR.
- **Scrollende Fenster aufnehmen** — technisch aufwendig (mehrere Aufnahmen zusammenfügen). Die
  Architektur lässt es zu: `CaptureFlow` liefert am Ende **ein** `SKBitmap`; ein neuer `CaptureSource` müsste
  nur ein zusammengesetztes Bild an `workspace.Add` übergeben.

### 11.2 Abweichungen vom Design-Dokument (der Code gilt)

Nur Abweichungen, die **heute noch bestehen**. Was das Design verlangte und inzwischen erfüllt ist (Kindfenster, Rahmen und
Hintergrund für Text, Schritt-Reihenfolge, zweiter Start, JSON-Beispiel), steht hier nicht mehr; die Gründe der Entscheidungen
stehen in [Kapitel 8](#8-entscheidungen-und-ihre-gründe).

| Design | Code | Warum / Folge |
|---|---|---|
| 6.3 „Polygon / Freihand" als **ein** Werkzeug, Rechteck und Ellipse „gefüllt oder nur Rahmen" | zwei Werkzeuge: **Freihand** (offener, vereinfachter Strich) und **Polygon** (`P`, geschlossene gerade Kanten); beide erzeugen ein `FreehandObject`. **Ein Polygon hat keine Füllung** (das Objekt kennt keine) | R22; gefüllte Polygone wären ein neuer Objekttyp |
| 6.3 Bildeffekt „drehen" | nur in 90°-Schritten (`ImageEffects.RotateDegrees` wird auf Viertelumdrehungen gerundet) | genügt für Screenshots; freie Drehung wäre ein Eingriff in den Effekt-Renderer |
| 6.3 Zuschnitt und Pipette stehen in der Werkzeugliste | sie sind Modi der Zeichenfläche (`CropMode`, `EyedropperMode`) mit eigenen Schaltflächen (`C`, `G`, `I`), nicht Einträge von `ToolRegistry` | sie ändern keine Objekte, sondern Bild bzw. Farbe; siehe `docs/ERWEITERN.md` 3 |
| 6.1 Erkennung „über `WindowFromPoint`, `GetWindowRect`, `DwmGetWindowAttribute`" | **Schnappschuss beim Start** der Aufnahme (`EnumWindows` + `EnumChildWindows`, echte Rahmen über `DwmGetWindowAttribute`, nichts wird in der Überlagerung neu abgefragt); zusätzlich Mausrad zum Erweitern/Verengen der Auswahl | R27; das Ergebnis (Fenster **und** Kindfenster) entspricht dem Design, nur die Mechanik ist anders, damit die Zehntelsekunde hält |
| 5.2/6.2 Löschen entfernt die Dateien | Löschen **verschiebt in den Windows-Papierkorb**; auf Laufwerken **ohne Papierkorb** (Netzlaufwerk, mancher USB-Stick) löscht Windows **endgültig**, nach der zweistufigen Rückfrage im Fenster | R25, R29; dauerhafter Verlust auf solchen Laufwerken ist bekannt und akzeptiert |
| 3 Das Entpackverzeichnis „räumt Windows selbst auf" | .NET legt `%TEMP%\.net\Spruce\…` an und lässt es liegen; **Windows räumt es nicht auf**. Es darf jederzeit gelöscht werden | Programmcode, keine Daten; belegt etwas Platz (Kapitel 8) |
| 8 Rechtsklickmenü des Symbols „Aufnahme, Arbeitsbereich öffnen, Einstellungen, Beenden" | zusätzlich „Aufnahme mit Editor", „Farbe vom Bildschirm aufnehmen" und „Info" | Zusatz: die zwei Wege des Designs sind so auch aus dem Menü erreichbar |
| 6.1 Hotkey „Farbpipette" | „Farbe aufnehmen" = Farbaufnahme **vom Bildschirm** (Überlagerung, Farbe als `#RRGGBB` in die Zwischenablage); die Pipette im Editor (`I`) ist ein eigener Weg ohne Hotkey | Zusatz |
| 6.3 „Speichern unter" (ohne Taste) | `F12` und Menü „Bild"; öffnet den **Standard-Dateidialog** | R15, R24; der einzige Systemdialog, vom Nutzer ausgelöst |

### 11.3 Bekannte Kleinigkeiten, nach Bereichen

Aus den Reviews der Bauphase und der Endrunde. Nichts davon blockiert die Nutzung; die Liste ist nach Bereichen geordnet, nicht
nach Gewicht. Sie wurde im Handbuch-Durchgang **Zeile für Zeile gegen den Code geprüft**: erledigte Punkte sind gestrichen, was hier
steht, stimmt zum Zeitpunkt dieses Durchgangs. Vor dem Anfassen trotzdem kurz im Code nachsehen.

**Datenmodell und JSON**
- Fehlendes `crop` wird als `CropRect(0,0,0,0)` gelesen: Verbraucher müssen `W = 0`/`H = 0` als „nicht zugeschnitten" behandeln
  (`SkiaAnnotationRenderer.CropArea` tut das).
- Die Farbe eines Schritts ist sein `Fill` (nicht `Color`); `ObjectProperties.SetColor` setzt `Fill` und eine Kontrast-`TextColor`.
  Wer „die Farbe" eines Objekts liest oder schreibt, geht über `ObjectProperties.GetColor/SetColor`, nicht über `Color`.
- Doppelte `Id` bei Schritten überschreiben sich still in der Nummernabbildung (`StepNumbering.Assign`); die Oberfläche vergibt
  eindeutige Ids, nur eine handbearbeitete Datei kann das verletzen.
- Die Maler-Abbildung vergleicht den exakten Laufzeittyp (keine Vererbung unter Objekttypen); zwei Maler für denselben Typ lassen
  den Start mit einer unhilfreichen `ArgumentException` scheitern.
- `CropOperationTests.VerschiebtAlleObjekttypen` und `AnnotationJsonTests.RoundTrip_ErhältAlleObjekttypen` führen die Typen **von
  Hand** auf (ein neuer Typ muss ergänzt werden, `docs/ERWEITERN.md` 2); `ObjectEditabilityTests` dagegen prüft per Reflexion.

**Rendern und Bildeffekte**
- `SaveLayer` ohne Grenzen belegt pro Objekt mit Schatten oder Transparenz eine Ebene in Bildgröße (Leistung bei sehr großen Aufnahmen).
- Unkenntlich und Lupe rufen `SKImage.FromBitmap` je Objekt auf; Verpixeln zeichnet ein `DrawRect` je Block.
- `BreakLong` (Textumbruch) kann ein Surrogatpaar trennen; mehrstellige Schrittnummern schrumpfen nicht in den Kreis.
- `HighlightPainter` ignoriert `Shadow` still (er steuert die Deckkraft selbst); „Störer ignoriert Schatten" ist nicht per Pixel
  **außerhalb** des Rechtecks abgesichert (`Störer_IgnoriertDeckkraftUndSchatten` prüft nur innen).
- Der Mitchell-Skalierer aliast bei starkem Verkleinern; der Test der zerrissenen Ecken hängt am festen Startwert
  `TornSeed` des Kantenverlaufs; `Rahmen_MitSehGroßemRadius_StürztNichtAb` (`CornerRadius = 500`) prüft nur die Breite.
- `PngMetadata` lehnt Daten nach dem `IEND`-Chunk ab; `DibEncoder` hält bei 4K-Aufnahmen kurz zwei Puffer.

**Ablage und Einstellungen**
- `ThumbnailCache.Ensure`: eine verwaiste Vorschau bei einem Wettlauf mit dem Löschen ist möglich (ein Cache; sie wird bei Bedarf
  ersetzt).
- `AutostartService.RepairIfStale` verliert zusätzliche Argumente des Eintrags (er schreibt nur den quotierten Pfad).
- `Hotkey` mit `with` kann die Normalisierung umgehen (die Gleichheit bleibt korrekt).

**Start, Einzelinstanz, Protokoll**
- `SingleInstance.TryAcquire` liegt außerhalb des Start-`try/catch` von `App.OnStartup`; `AppLog` fängt nur
  `IOException`/`UnauthorizedAccessException`; die Pipe-Schleife der Einzelinstanz fängt nur `IOException`,
  `OperationCanceledException` und `UnauthorizedAccessException` (eine andere Ausnahme beendet sie); ein Zeilenumbruch in einem
  Argument des zweiten Starts teilt es (die Argumente werden mit `\n` verbunden).

**Aufnahme-Überlagerung**
- `Monitors()` wird bei „ganzer Bildschirm" zweimal aufgezählt (`CaptureFlow.Capture` und `ChooseRect`).
- Der Fensterschnappschuss entsteht **nach** dem Bildschirmfoto (Millisekunden später); ein Fenster, das dazwischen springt, wird
  mit seinem neuen Rahmen erkannt, das Foto zeigt es noch am alten Platz.
- Anwendungen mit sehr vielen Kindfenstern (Office, Explorer) und Oberflächen ohne echte Kindfenster (Browser) sind nicht
  vermessen bzw. liefern nur das Fenster (R27).

**Arbeitsbereich**
- Virtualisiert wird nur nach ganzen Tagesgruppen; die Begrenzung der Fensterposition ist bei gemischter DPI nur
  näherungsweise richtig.
- `IsBusy` einer Kachel wird beim Löschen im Hintergrund nicht gesetzt (nur beim Umbenennen).

**Editor**
- Bei jeder Änderung wird das ganze Bild neu gerendert und ein neues `BitmapSource` erzeugt (Leistung bei sehr großen Aufnahmen).
- `MinWidth` des Editors ist 940, damit die Werkzeugleiste nicht abgeschnitten wird.
- Kein Test für das Zurückschreiben der `SessionDefaults` (Schließen/Entprellen) und keiner für den Standardmodus des Unkenntlich-Werkzeugs (Verpixeln).
- `Strg+Alt+↑/↓` (Schritt früher/später) ist auf deutschen Tastaturen `AltGr+Pfeil`; manche Grafiktreiber nutzen `Strg+Alt+Pfeil`
  zum Drehen des Bildschirms (R28).
- Der Hinweis (`ToastWindow`) hat einen grünen Balken mit eckigen Ecken auf einem leicht gerundeten Rand: sie ragen minimal heraus.
- Ein Core-Test schlug einmal nicht reproduzierbar fehl (Name nicht erfasst; die Temp-Ordner-Hilfsklasse `TempDirectory` mit
  Wiederholung beim Löschen sollte die wahrscheinlichste Ursache beseitigt haben). Falls es wieder passiert: den Namen notieren.

---

## 12. Handprüfliste

Beim Bau durfte nichts auf dem Bildschirm erscheinen. Deshalb hat **nie ein Mensch gesehen**, wie Spruce mit echter Maus, echtem
Fokus, mehreren Monitoren, Zwischenablage, Hotkeys und Registry umgeht — Tests und PNG-Renders (Kapitel 10) können das nicht.
Diese Liste ist ein Rundgang von **zehn bis fünfzehn Minuten**, den auch jemand ohne Entwicklerwissen abarbeiten kann. Jeder
Schritt sagt, **was zu tun ist**, **was passieren muss** und **was es bedeutet, wenn nicht**.

**Vorbereitung.** `pwsh build/publish.ps1` (oder eine fertige `publish/Spruce.exe`) in einen **frischen, leeren Ordner** kopieren
(z. B. `C:\Temp\SpruceTest`), damit die Probeaufnahmen nicht im Alltagsordner landen. Word und Paint öffnen. Falls vorhanden: ein
zweiter Monitor mit **anderer Skalierung** (z. B. 100 % und 150 %). Aufnahmen landen in `SpruceData\Workspaces\Standard\` neben der EXE.

**Welche Tasten gelten wirklich?** Das hängt davon ab, ob die Druck-Taste frei ist. Jede der ersten beiden Aktionen weicht
**einzeln** und **still** auf eine Ersatzkombination aus, wenn ihre Vorgabe von Windows (Snipping Tool, Windows 11) oder einem anderen
Programm gehalten wird. Schritt 4 zeigt, was bei dir gilt; in diesem Rundgang heißen sie **Taste 1 … Taste 4**.

| Aktion | Vorgabe | Wenn die Vorgabe belegt ist |
|---|---|---|
| **Taste 1** — Bereich aufnehmen, kein Editor | `Druck` | `Strg+Umschalt+S` |
| **Taste 2** — Bereich aufnehmen, dann Editor | `Strg+Druck` | `Strg+Umschalt+D` |
| **Taste 3** — aktives Fenster | `Alt+Druck` | kein Ersatz: bleibt ohne Wirkung, in Schritt 36 neu belegen |
| **Taste 4** — ganzer Bildschirm (Monitor unter dem Zeiger) | `Umschalt+Druck` | kein Ersatz: wie Taste 3 |

**A. Start, Symbol, Infobereich**

| Nr | Tun | Muss passieren | Wenn nicht |
|---|---|---|---|
| 1 | `Spruce.exe` im Explorer doppelklicken. | **Kein Fenster, kein Taskleisten-Eintrag.** Neben der Uhr (ggf. unter „^") erscheint die **Kamera in Tannengrün**. Neben der EXE entsteht **nur** `SpruceData`. | Kein Symbol: Ursache in `SpruceData\spruce.log` (fehlt die Datei, darf Spruce dort nicht schreiben). Ein Fenster: Anti-Ziel 1 verletzt. |
| 2 | Symbol bei 100 % (und, falls möglich, 150 %) ansehen. | Scharf, als Kamera erkennbar (kleine Größen sind vereinfacht gezeichnet). | Unscharf oder nicht erkennbar: `Assets/spruce.ico`, `--debug-make-icon`. |
| 3 | Rechtsklick auf das Symbol; dann ein Linksklick. | Menü: Aufnahme · Aufnahme mit Editor · Farbe vom Bildschirm aufnehmen · Arbeitsbereich öffnen · Einstellungen … · Info · Beenden, lesbar. „Info" öffnet ein kleines Fenster mit Name, Version, Autor, Lizenz und Quellcode-Adresse; ein zweiter Klick holt dasselbe Fenster nach vorn, `Esc` schließt es. Ein Linksklick öffnet den (leeren) Arbeitsbereich beim Symbol, **ein zweiter Linksklick schließt ihn wieder**. Ein Doppelklick lässt ihn offen. Liegt er hinter anderen Fenstern, holt ein Klick ihn nach vorn statt ihn zu schließen. | Menü unlesbar: Stile in `Theme/`. |

**B. Welche Tasten gelten?**

| Nr | Tun | Muss passieren | Wenn nicht |
|---|---|---|---|
| 4 | Menü → **Einstellungen …** → Seite **Aufnahme**. | Acht Tastenfelder. Steht neben „Bereich aufnehmen" / „… mit Editor" nichts, gilt die Vorgabe. Steht dort „von einem anderen Programm belegt; aktiv ist stattdessen: Strg + Umschalt + S", gilt der Ersatz. **Notiere Taste 1 bis 4.** | „von einem anderen Programm belegt" **ohne** „aktiv ist stattdessen": die Kombination ist unbrauchbar (bei Taste 1/2 sind auch die Ersatzkombinationen belegt) — in Schritt 36 eine freie Kombination aufzeichnen. |

**C. Aufnahme (Taste 1)**

| Nr | Tun | Muss passieren | Wenn nicht |
|---|---|---|---|
| 5 | **Taste 1** drücken. | **Sofort** erscheint die abgedunkelte Überlagerung mit Fadenkreuz, sonst nichts. | Nichts: Taste belegt (Schritt 4). Erst nach spürbarer Pause: Anti-Ziel „Aufnahme startet verzögert". |
| 6 | Überlagerung ansehen, dann `Esc`. | Deckt **alle Monitore lückenlos** (auch den mit 150 %); Bild scharf (1:1); `Esc` schließt sofort. | `Esc` wirkt nicht: der Tastaturfokus liegt nicht in der Überlagerung. Lücke/Unschärfe: DPI-Behandlung (Kapitel 6). |
| 7 | Taste 1; Zeiger über ein Fenster, dann über einen Teil darin (Knopf, Leiste, Seitenbereich); **Mausrad hoch**, dann **runter**; Klick. | Das Fenster wird **tannengrün** umrandet (auch maximiert/angedockt mit richtigem Rahmen); über einem Teil wird das **kleinere** Rechteck umrandet. Mausrad hoch weitet über das übergeordnete Teil, das ganze Fenster bis zum Monitor; runter verengt wieder. Klick nimmt das Umrandete auf. | Nur Fenster, nie Teile: Kindfenster-Erkennung (R27) — Browser und manche Programme **haben** keine Kindfenster, dann ist das normal; im Explorer sollte es gehen. Mausrad ohne Wirkung: `CaptureOverlayWindow.OnMouseWheel`. |
| 8 | Taste 1; im freien Bereich **ziehen**. | Auswahl pixelgenau; die **Lupe** unten rechts springt weg, wenn der Zeiger näher als ca. 200 px kommt, und zeigt am Bildschirmrand richtige Pixel; ihre Größenangabe (z. B. 381 × 39) stimmt mit dem Ergebnis überein. | Lupe verdeckt die Auswahl oder zeigt falsche Pixel: `MagnifierView`, `MagnifierPlacement`. |
| 9 | Taste 1; `Leertaste`, Pfeiltasten (`Umschalt` = 10 px), `Eingabe`; dann abbrechen mit `Esc` und mit Rechtsklick. | `Leertaste` wechselt Fenster-/Bereichsmodus; Pfeile verschieben um 1 px bzw. 10 px; `Eingabe` bestätigt. `Esc` **und** Rechtsklick brechen ab: **nichts** gespeichert, kein Hinweis. | Abbruch hinterlässt eine Datei oder einen Hinweis: `CaptureFlow`. |
| 10 | Eine Aufnahme zu Ende führen. | Ein **kleiner Hinweis „Aufnahme kopiert"** unten rechts über dem Infobereich: **ohne Ton**, verschwindet nach gut einer Sekunde, **nimmt nicht den Fokus** (im vorher aktiven Fenster weitertippen geht), nichts im Benachrichtigungscenter. **Kein Fenster.** Das PNG liegt im Ordner. **Macht man sofort die nächste Aufnahme (auch eine Farbaufnahme), darf der Hinweis nicht im Bild sein.** | Ballon oder Ton: es läuft der alte Weg (R26). Fokus weg oder Klick wird verschluckt: `ToastWindow` (`WS_EX_NOACTIVATE`/`WS_EX_TRANSPARENT`). Hinweis an falscher Stelle (anderer Monitor, bei 150 %): `ToastNotifier`. Hinweis im Bild der Folgeaufnahme: `ToastNotifier.HideNow` (aufgerufen in `CaptureFlow.Capture` und `ColorPickerOverlay.PickAndCopyAsync`). |
| 11 | Dasselbe auf dem **150 %-Monitor**. | Die Aufnahme ist entsprechend größer und scharf (in Paint bei „100 %" 1:1). | Zu klein/unscharf: Aufnahme nicht in physischen Pixeln (Kapitel 6). |
| 12 | Menü → **Aufnahme**; währenddessen Taste 1 drücken. | Auf dem Bild sind **keine Menü-Reste**; der zweite Auslöser während der Aufnahme bewirkt nichts. | Menü im Bild: die Wartezeit in `RunFromTray` (250 ms) reicht nicht. |
| 13 | **Taste 3** (aktives Fenster) und **Taste 4** (ganzer Bildschirm), sofern belegt. | Ohne Überlagerung entsteht sofort die Aufnahme des aktiven Fensters bzw. des **Monitors unter dem Zeiger**, mit Hinweis. | Nichts: Taste belegt (Schritt 4/36). Falscher Monitor: `CaptureFlow.ChooseRect`. |

**D. Zwischenablage**

| Nr | Tun | Muss passieren | Wenn nicht |
|---|---|---|---|
| 14 | In **Word** einfügen (`Strg+V`). | Das Bild kommt in **richtiger Größe** an (96 dpi, 1:1). | Zu groß/klein: `pHYs` fehlt (`PngExporter`). |
| 15 | In **Paint** einfügen; dann in einen **Explorer-Ordner** einfügen. | Paint zeigt das Bild; im Ordner entsteht eine **PNG-Datei** (`CF_HDROP`). | Paint leer: `CF_DIB` fehlt. Keine Datei: `CF_HDROP`. |

**E. Editor** (Taste 2 und Ziehen eines Bereichs; der Editor öffnet sich, das Bild liegt schon in der Zwischenablage)

| Nr | Tun | Muss passieren | Wenn nicht |
|---|---|---|---|
| 16 | **Taste 2** drücken, Bereich wählen. | Der **Editor öffnet sich**; das Bild liegt bereits in der Zwischenablage (in Paint einfügbar). | Editor bleibt zu: Aufnahme nicht gespeichert (`CaptureFlow.Conclude`, Log). |
| 17 | Pfeil, Linie, Rechteck, Ellipse, Freihand je einmal ziehen (`Umschalt` beim Pfeil rastet auf 15°, `Strg` legt ihn waagerecht/senkrecht, beim Rechteck/Ellipse = quadratisch). `Esc` mitten im Ziehen. | Objekte entstehen live, werden ausgewählt; `Esc` bricht ohne Rückgängig-Stufe ab. | Nichts entsteht: `DragTool`-Ziehschwelle; unsichtbares Objekt: `IsDegenerate`. |
| 18 | **Polygon** (`P`): Klick = Ecke, Maus bewegen, Doppelklick / `Eingabe` / Klick auf die erste Ecke schließt; `Rücktaste` nimmt die letzte Ecke zurück; `Esc` verwirft. Dann `Eingabe` mit nur 2 Ecken. | Ein Vorschau-Segment folgt der Maus (`Umschalt` rastet auf 15°); das Polygon hat scharfe Ecken und **keine Füllung**. Mit 2 Ecken: Meldung „Ein Polygon braucht mindestens drei Ecken …", das Polygon bleibt stehen. Mit mindestens drei Ecken in Arbeit schließt `Strg+S` das Polygon zuerst. | Doppelklick auf die erste Ecke startet ein neues Polygon: `PolygonTool`. Umschalt-Rasten fehlt: von Hand zu prüfen (nicht testbar). |
| 18a | **Raster:** Knopf „Raster" (oder `Strg+R`) in der oberen Leiste → Raster erscheint; ▾ daneben: **Abstand** und **Sichtbarkeit** ändern, „Am Raster einrasten" an; dann mit **Linie/Pfeil** ziehen, einmal mit gehaltener `Strg` (exakt waagerecht/senkrecht, auch vor `Umschalt`), einmal mit gehaltener `Alt` (rastet dann nicht ein), und beim Polygon mit `Strg` die nächste Kante; Einrasten wieder aus, mit der **Auswahl** ein Objekt verschieben; Zoom ändern; Bild speichern und in Word einfügen; Editor schließen und neu öffnen. | Das Raster bleibt am Bild haften (Zoom/Scrollen), die Linien sind scharf, dünn und zurückhaltend; mit Einrasten beginnen und enden Linien/Polygon-Ecken auf Rasterpunkten (ein Rückgängig-Schritt), die Auswahl rastet nie; bei sehr kleinem Zoom verschwindet das Raster; **das Raster steht nie im gespeicherten/kopierten Bild**; Einstellungen gelten in allen offenen Editor-Fenstern und bleiben nach dem Neustart. | Raster im PNG: Verstoß (nur `CanvasView.DrawGrid` darf zeichnen). Linien unscharf: `GridGeometry.CrispLine`/Zoom bei 150 %. `Alt` öffnet ein Menü: `EditorWindow.OnPreviewKeyUp`. Einstellung geht verloren: `GridOptions.Flush` (nicht von Hand prüfbar: Maus-Modifikatoren, nur dies hier). |
| 19 | **Schritt** (`N`) dreimal setzen; Schritt 2 löschen; im Feld „Beginnen bei" 5 eintragen; einen Schritt wählen, im Feld „Nummer" eine andere Zahl eintippen; Rechtsklick → „Schritt früher/später" bzw. `Strg+Alt+↑/↓`. Den vierten Schritt wählen, bei „Weiter mit" 5 eintragen, noch einen setzen; das Feld wieder leeren. Einen gewählten Schritt an einem Eckgriff größer ziehen, danach daneben den nächsten setzen; `Esc` während des Ziehens. | Die Zahlen laufen fortlaufend; nach dem Löschen rücken die späteren nach; „Beginnen bei" verschiebt alle; „Nummer" bzw. früher/später verschiebt den Schritt in der Folge (**eine** Rückgängig-Stufe). „Weiter mit" 5 ergibt 1, 2, 3, 5, 6; leer zählt wieder durchgehend. Beim Ziehen am Griff bleibt der Mittelpunkt stehen, der Regler „Größe" läuft mit, der nächste Schritt bekommt dieselbe Größe; `Esc` stellt die alte her. | Lücken/falsche Zahlen: `StepNumbering`/`StepOrder`. Tastenkürzel ohne Wirkung (AltGr): Grafiktreiber nutzt `Strg+Alt+Pfeil` (11.3). |
| 20 | **Text** (`T`) und **Sprechblase** (`B`) setzen: tippen, `Eingabe` = neue Zeile, `Strg+Eingabe` oder Klick daneben = fertig, `Esc` = abbrechen. Beim Text die Farbe „Rahmen" wählen (auch „kein"). | Eingabe direkt im Bild; Rahmen und Hintergrund folgen der Wahl. | Eingabefeld springt/verrutscht: `TextEditOverlay` (bei 150 %: `ViewScale`). |
| 21 | **Hervorhebung** (`H`), **Unkenntlich** (`U`, verpixeln und weichzeichnen), **Störer** (`S`), **Lupe** (`M`). | Marker gelb und halbtransparent; Unkenntlich verändert nur den Bereich; der Störer deckt **vollständig** ab; bei der Lupe lassen sich Quell- und Zielrahmen verschieben. | Störer durchscheinend: Sicherheitsmangel (Kapitel 8). |
| 22 | Auswahl (`V`): Griffe, Drehgriff, mehrere Objekte wählen, Ebenen (`Strg+Bild↑/↓`; mit `Umschalt` ganz nach vorn/hinten), `Strg+Z` / `Strg+Y`, Kontextmenü, Zoom (`Strg+Mausrad`, `Strg+0` einpassen, **`Strg+1` = 100 %**), Verschieben mit `Leertaste` oder Mittelmaustaste. | **Bei 100 % ist jedes Bildpixel genau ein Bildschirmpixel** (auf dem 150 %-Monitor **nicht** vergrößert, scharf). Zieht man das Fenster auf einen Monitor mit anderer Skalierung, passt sich die Ansicht an. Treffer und Griffe sind überall gleich leicht zu greifen. | Bild bei 100 % vergrößert: `CanvasView.ApplyDpi`/`ViewScale`. Griffe schwer zu treffen: Toleranzen (`HandleTolerance`). |
| 23 | **Zuschnitt** (`C`; mit `Umschalt` seitentreu, Pfeiltasten feinjustieren, `Eingabe`), dann **„Zuschnitt zurücksetzen"**. | Die Annotationen wandern mit; nach dem Zurücksetzen liegen sie wieder am alten Platz. | Annotationen verrutschen: Koordinatenregel (Kapitel 6). |
| 24 | **Bildeffekte** (`G`): Rahmen/Schatten, Ecken, zerrissene Kanten, Spiegelung, Rand, Wasserzeichen, Größe, Drehen/Spiegeln; `Strg+Z`. | Die Vorschau folgt dem Regler; Rückgängig nimmt sie zurück. | Vorschau hängt hinterher: `EffectsPanelViewModel`. |
| 25 | **Pipette** (`I`) auf eine Farbe im Bild klicken; Menü „Bild" → „Farbe vom Bildschirm aufnehmen …" (oder Tray-Eintrag). | Cursor wird zur Pipette, eine kleine Lupe zeigt den Farbwert, der Klick übernimmt die Farbe. Bildschirmfarbe: liegt als `#RRGGBB` im Text der Zwischenablage (in Notepad einfügen), der kleine Hinweis sagt es. | Hinweis fehlt: `ColorPickerOverlay.PickAndCopyAsync`. |
| 26 | **`F12`** (auch Menü „Bild" → „Speichern unter …"). Versuche, über den Dialog das Original der Aufnahme zu überschreiben. | Der **Standard-Dateidialog** öffnet sich; PNG oder JPEG lässt sich an freiem Ort speichern; Spruce-eigene Dateien lassen sich nicht überschreiben. **`Strg+Umschalt+S` startet dagegen eine Aufnahme** (globaler Ersatz-Hotkey) — das ist richtig so. | Der Dialog erscheint nicht: Taste von einem anderen Programm besetzt. Überschreiben möglich: `ExportTargetGuard`. |
| 27 | **Übernehmen** (`Strg+Eingabe`) nach einem Bild mit Schatten/runden Ecken; danach in Word einfügen. `Strg+S` nur speichern. | Speichert, ersetzt die Zwischenablage, schließt das Fenster. In Word: **weiße (nicht schwarze) Ecken**. | Schwarze Ecken: `CF_DIB`/`CF_DIBV5` (Kapitel 8). |
| 28 | Editor mit ungespeicherter Änderung schließen. Das gespeicherte Bild später im Arbeitsbereich erneut öffnen. | Eine Rückfrage **im Fenster** („Speichern / Verwerfen / Abbrechen"), nichts geht verloren. Beim erneuten Öffnen sind **alle Objekte noch einzeln änderbar**. | Objekte sind eingebrannt: Verstoß gegen Regel 1. |

**F. Arbeitsbereich (Sammlung)**

| Nr | Tun | Muss passieren | Wenn nicht |
|---|---|---|---|
| 29 | Arbeitsbereich öffnen (Linksklick auf das Symbol). Es öffnet sich **in der Ecke beim Symbol** (Taskleiste oben/links: die Ecke wandert mit), in der zuletzt benutzten Größe. | Raster mit Datumsgruppen („Heute" …), Größenregler und Voreinstellungen (Klein … Sehr groß), Suche (`Strg+F`); Scrollen ist flüssig (bei vielen Bildern: ein paar Dutzend Aufnahmen vorher anlegen). | Ruckeln: nur ganze Tagesgruppen werden virtualisiert (11.3). |
| 30 | Bild anklicken, `Strg+C`, in Word einfügen; dann ein Bild aus dem Raster **nach Word ziehen**. | Beides fügt das Bild ein. | Nichts kommt an: `CF_HDROP`/Ziehen (`WorkspaceWindow`). |
| 31 | `F2`: umbenennen (inline, `Eingabe` bestätigt). Im Explorer prüfen (versteckte Elemente einblenden). | Der neue Name steht für PNG, `.spruce\<neu>.src.png` und `.spruce\<neu>.json`; die Kachel zeigt das Bild noch. | Eine Datei trägt den alten Namen: `WorkspaceStore.Rename` (alles-oder-nichts). |
| 32 | Ein Bild im Editor ändern und `Strg+S`, den Arbeitsbereich im Blick. Dann `F5`. | Die **Kachel aktualisiert sich** (keine veraltete Vorschau). | Alte Vorschau: `WorkspaceEvents`/`ThumbnailLoader`. |
| 33 | Bild wählen, `Entf`. `Eingabe` oder `Esc` zum Abbrechen; dann noch einmal `Entf` und den Knopf **„Löschen"**. Danach den **Windows-Papierkorb** öffnen. | Eine Zeile „1 Aufnahme in den Papierkorb verschieben?" — `Eingabe` und `Esc` brechen **ab**, nur der Knopf löscht. Meldung „… in den Papierkorb verschoben." Die Dateien liegen im Papierkorb und lassen sich dort **wiederherstellen** (nach `F5` ist die Aufnahme zurück). | Datei sofort weg: der Papierkorb-Aufruf (`RecycleBinFileRemover`) wurde nie live geprüft — hier prüfen! Auf Laufwerken **ohne** Papierkorb ist endgültig normal (R29). |
| 34 | Eine **im Editor geöffnete** Aufnahme im Arbeitsbereich löschen oder umbenennen (`Entf`/`F2`). | Meldung „… ist im Editor geöffnet – bitte zuerst den Editor schließen." | Wird gelöscht: `EditorLauncher.IsOpen`. |
| 35 | Im Arbeitsbereich **Neue Aufnahme** ▾ → „Bereich"; die Überlagerung mit `Esc` abbrechen; dann dieselbe Aufnahme zu Ende führen. | Das Arbeitsbereich-Fenster verschwindet für die Aufnahme, kommt nach dem **Abbruch** zurück und bleibt nach **erfolgreicher** Aufnahme verborgen. | Fenster bleibt weg: `WorkspaceWindow` (nie live gesehen). |
| 35a | Ein **bearbeitetes** Bild im Explorer löschen, Arbeitsbereich schließen und wieder öffnen; Windows-Papierkorb und `spruce.log` ansehen. Im Explorer `.spruce` prüfen (versteckte Elemente einblenden). | `<id>.json` und `<id>.src.png` liegen im **Papierkorb**, `spruce.log` nennt die Id; keine Meldung auf dem Bildschirm. | Dateien bleiben liegen: `WorkspaceStore.RemoveOrphans` / `WorkspaceViewModel.RefreshAsync` (`orphanCleanupDue`). |

**G. Einstellungen**

| Nr | Tun | Muss passieren | Wenn nicht |
|---|---|---|---|
| 36 | Ein Tastenfeld anklicken, eine Kombination drücken (z. B. `Strg+Alt+Umschalt+A`), sie ausprobieren; `Esc` und `Entf` im Feld; nur eine Modifikatortaste drücken. Dann Taste 3/4 bzw. unbrauchbare Tasten belegen. | Die Kombination wird aufgezeichnet und **wirkt sofort**; ein Konflikt („bereits belegt durch …" / „von einem anderen Programm belegt") erscheint am Feld; `Esc` bricht ab, `Entf` löscht die Belegung; reine Modifikatoren werden ignoriert. | Wirkt erst nach Neustart: `HotkeyService.Reregister`. Alt-Kombination lässt sich nicht aufzeichnen: `HotkeyBox`. |
| 37 | Die übrigen Hotkeys belegen und ausprobieren (letzter Bereich, verzögerte Aufnahme, Farbe aufnehmen, Arbeitsbereich öffnen); „Mauszeiger mitaufnehmen"; Verzögerung. | Die verzögerte Aufnahme zeigt im Tooltip des Symbols „Spruce – Aufnahme in N s"; „letzter Bereich" nimmt den zuletzt gezogenen Bereich; der Mauszeiger ist nur mit dem Häkchen im Bild. | Falscher Bereich: R14. |
| 38 | Seite **Arbeitsbereiche**: einen zweiten anlegen (auch einen ungültigen Namen wie `CON` oder `..` versuchen), aktivieren, „Im Explorer öffnen". | Ungültige Namen werden abgelehnt; der Umschalter erscheint im Arbeitsbereich erst ab dem zweiten; neue Aufnahmen landen im aktiven. | Aufnahme im falschen Ordner: `AppServices.ReloadWorkspace`. |
| 39 | Seite **System**: „Spruce mit Windows starten" **an**; abmelden/anmelden; dann die EXE in einen anderen Ordner verschieben und neu starten. Danach wieder **aus**, falls unerwünscht. | Nach der Anmeldung läuft Spruce von selbst; nach dem Verschieben berichtigt sich der Eintrag beim nächsten Start; „aus" entfernt den Eintrag. **Das ist einer von zwei Registrywerten (Wert `Spruce` unter `Run`), die Spruce schreibt.** | Startet nicht: `AutostartService`. Das Häkchen springt zurück: der Schreibzugriff wurde verweigert (Log). |
| 40 | „Druck-Taste für Spruce übernehmen" **an**, dann **aus** (und Spruce neu starten, evtl. abmelden). Windows-Einstellungen → Eingabehilfen → Tastatur ansehen. | Der Windows-Schalter („Druck-Taste zum Öffnen der Bildschirmaufnahme") folgt dem Häkchen; mit „an" gilt nach Neustart `Druck` für Spruce statt des Ersatzes; „aus" stellt den Zustand her. **Zweiter Registrywert**, der geschrieben wird. | Häkchen springt zurück: Schreibzugriff verweigert (Log). `Druck` gilt trotz „an" nicht: Windows hält die Taste noch (Abmelden), oder ein anderes Programm. |
| 41 | Einstellungs- und Arbeitsbereich-Fenster verschieben/vergrößern, schließen, wieder öffnen; ein Fenster auf einem später getrennten Monitor. | Die Position bleibt; auf einem getrennten Monitor landet das Fenster **sichtbar**. | Fenster unerreichbar: `WindowPlacement.Restore`. |

**H. Zweiter Start und Ende**

| Nr | Tun | Muss passieren | Wenn nicht |
|---|---|---|---|
| 42 | Dieselbe `Spruce.exe` noch einmal doppelklicken. | Kein zweites Symbol; der Arbeitsbereich der laufenden Kopie öffnet sich bzw. kommt nach vorn. Eine Kopie in **anderem** Ordner läuft dagegen daneben. | Zweites Symbol: `SingleInstance` (Name aus dem EXE-Ordner). |
| 43 | Einen Editor mit **ungespeicherter Änderung** offen lassen, im Tray **Beenden** wählen. | Spruce beendet sich **nicht**, zeigt den Editor mit der Rückfrage (Speichern/Verwerfen/Abbrechen). Nach der Entscheidung und erneutem „Beenden" verschwindet das Symbol, der Prozess endet (Task-Manager). Die Zwischenablage (aus Schritt 27) enthält das Bild weiter (einfügen). | Spruce beendet sich und verliert Änderungen: `EditorWindow.TryCloseAll`. Zwischenablage leer: `GlobalAlloc`-Besitz (Kapitel 8). |

**Optional, nur für Neugierige oder Entwickler** (beides wurde nie live ausgelöst):

| Nr | Tun | Muss passieren | Wenn nicht |
|---|---|---|---|
| 44 | Dem Ordner `SpruceData\Workspaces\Standard` das Schreiben verweigern (Eigenschaften → Sicherheit), eine Aufnahme machen, die Berechtigung zurücknehmen. | Das Bild kommt trotzdem in die Zwischenablage (in Word einfügbar); Hinweis „Nicht gespeichert, aber kopiert – Details in spruce.log"; der Editor öffnet sich auch bei Taste 2 nicht. | Aufnahme verloren: `CaptureFlow.Capture` (A1). |
| 45 | Den Arbeitsbereich auf einem Laufwerk **ohne Papierkorb** (Netzlaufwerk, USB-Stick) benutzen und löschen. | Löschen ist **endgültig**, nach der Rückfrage (R29). | — (bekannt, kein Fehler) |

Fehlerbilder bitte mit der Zeitangabe aus `SpruceData/spruce.log` melden (Fehler stehen dort, nie in einem Dialog).
