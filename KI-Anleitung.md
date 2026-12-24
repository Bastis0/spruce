# KI-Anleitung: Spruce übernehmen und weiterentwickeln

Diese Datei ist der Einstieg für alle, die Spruce ohne Vorwissen weiterführen wollen, **Mensch oder KI**. Danach
weißt du, was das Projekt ist, wie man es baut, wo was liegt, was du nicht brechen darfst und wie du die erste Änderung
machst. Einzelheiten stehen in den verlinkten Dokumenten. Wo Dokument und Code sich widersprechen, gilt der Code;
berichtige dann das Dokument.

**Inhalt:** [In einer Minute](#1-in-einer-minute) · [Einrichten](#2-einrichten-und-prüfen) ·
[Aufbau](#3-aufbau) · [Vier Ideen](#4-vier-ideen-die-man-verstanden-haben-muss) · [Regeln](#5-regeln-und-ihre-gründe) ·
[Erste Änderung](#6-die-erste-änderung) · [Prüfen](#7-prüfen) · [Offenes](#8-stand-grenzen-offene-punkte) ·
[Dokumente](#9-welches-dokument-wofür) · [Startauftrag für eine KI](#10-startauftrag-für-eine-ki) · [Lizenz](#11-lizenz-für-mitwirkende)

---

## 1. In einer Minute

Spruce ist ein portables Screenshot-Werkzeug für Windows. Es wohnt als Symbol neben der Uhr. Ein Tastendruck friert den
Bildschirm ein, man wählt einen Bereich, das Bild liegt in der Zwischenablage. Mit einer zweiten Taste öffnet sich
zusätzlich ein Editor für Pfeile, nummerierte Schritte, Kästen, Text und mehr.

| | |
|---|---|
| Sprache, Laufzeit | C#, .NET 10 (LTS) |
| Oberfläche | WPF; WinForms nur für das Symbol im Infobereich |
| Zeichnen | SkiaSharp 4.156.0 |
| Tests | xUnit |
| Zielsystem | Windows 10/11, x64 |
| Ergebnis | eine eigenständige `Spruce.exe` |
| Sprache der Texte | Oberfläche, Dokumente, Commits deutsch; Bezeichner und Kommentare im Code englisch |

**Bewusst nicht dabei:** Video, generative KI, Cloud, Installer, Linux/macOS. Die Gründe stehen in
[`ARCHITECTURE.md` 1.2](ARCHITECTURE.md#12-nicht-ziele-bewusst-weggelassen--nicht-vergessen).

## 2. Einrichten und prüfen

Du brauchst Windows 10/11, Git, das [.NET-10-SDK](https://dotnet.microsoft.com/download/dotnet/10.0) und für das
Auslieferungspaket PowerShell 7 (`pwsh`). Beim ersten Bauen lädt NuGet die Pakete aus dem Netz. Alle Befehle laufen im
Repository-Stamm, dem Ordner mit `Spruce.slnx`:

```powershell
dotnet --version              # muss mit 10. beginnen
dotnet build Spruce.slnx      # muss 0 Warnungen und 0 Fehler melden
dotnet test Spruce.slnx       # alle Tests grün
```

Klappt das, bist du startklar. **Prüfe es vor der ersten Änderung**, damit du später weißt, welcher Fehler von dir ist.

Einzelne Tests: `dotnet test tests/Spruce.Core.Tests --filter "FullyQualifiedName~StepNumbering"`.
Fertiges Paket: `pwsh build/publish.ps1` erzeugt `publish/Spruce.exe` und `dist/Spruce_v.<Version>.zip`.

Meldet `publish.ps1` „License files are out of date“, ist das kein Baufehler: `publish/Spruce.exe` ist dann fertig, nur das
ZIP fehlt. Dein SDK bringt eine neuere .NET-Laufzeit mit, als die Lizenzdateien nennen. Abhilfe:
[`docs/RELEASE.md`](docs/RELEASE.md), Schritt 2.

**Ohne Windows:** Mit dem .NET-10-SDK lässt sich die Lösung zum Prüfen auch unter Linux übersetzen
(`dotnet build Spruce.slnx -p:EnableWindowsTargeting=true`). Starten und die App-Tests ausführen kann man dort nicht.
Die Core-Tests brauchen unter Linux zusätzlich das Paket `SkiaSharp.NativeAssets.Linux`, das absichtlich nicht
eingetragen ist; füge es nur örtlich hinzu. Rund ein Dutzend Tests in `Storage/` schlägt dort
trotzdem fehl, weil sie Windows-Verhalten prüfen (Pfade mit `\`, verbotene Zeichen, Dateisperren). Maßgeblich ist der
Lauf unter Windows.

## 3. Aufbau

```
Spruce.slnx
├─ src/Spruce.Core          reine Logik ohne Fenster: Datenmodell, JSON, Zeichnen, Ablage, Einstellungen
├─ src/Spruce.App           WPF und Win32: Aufnahme, Editor, Arbeitsbereich, Hotkeys  → Spruce.exe
├─ tests/Spruce.Core.Tests  Tests der Logik
└─ tests/Spruce.App.Tests   Tests der Werkzeuge, Einstellungen, Bildoperationen (nur Windows)
```

`Spruce.App` benutzt `Spruce.Core`, nie umgekehrt.

**Was bei einer Aufnahme passiert:**

```
Hotkey                      Hotkeys/HotkeyService        → App.OnHotkey
  → Bildschirm einfrieren,  Capture/CaptureFlow            (die Abläufe)
    Bereich wählen          Capture/CaptureOverlayWindow
  → PNG speichern           Core: Storage/WorkspaceStore
  → Zwischenablage          Clipboard/ClipboardService
  → nur Taste 2: Editor     Editor/EditorWindow, EditorViewModel
       → Übernehmen         JSON und PNG speichern, neu kopieren, schließen
```

**Wo du suchst:**

| Thema | Ort |
|---|---|
| Objekttypen (Pfeil, Schritt, Text …) | `src/Spruce.Core/Annotations/Objects/` |
| JSON lesen und schreiben | `src/Spruce.Core/Annotations/AnnotationJson.cs` |
| Zeichnen der Objekte | `src/Spruce.Core/Rendering/` |
| Rückgängig, Auswahl, Treffertest | `src/Spruce.Core/Editing/` |
| Dateien und Pfade | `src/Spruce.Core/Storage/` |
| Werkzeuge im Editor | `src/Spruce.App/Editor/Tools/` |
| Tastenkürzel im Editor | `src/Spruce.App/Editor/EditorShortcuts.cs` |
| Aufnahme, Monitore, Fenstererkennung | `src/Spruce.App/Capture/` |
| Farben und Stile | `src/Spruce.App/Theme/` |
| Name, Autor, Lizenz im Info-Fenster | `src/Spruce.App/Info/AppInfo.cs` |
| Start und Verdrahtung | `src/Spruce.App/App.xaml.cs` |

Die Landkarte aller Dateien steht in [`ARCHITECTURE.md` Kapitel 3](ARCHITECTURE.md#3-ordner--und-dateilandkarte).

## 4. Vier Ideen, die man verstanden haben muss

**1. Ein Bild besteht aus drei Dateien.** Alles liegt unter `SpruceData/` neben der EXE:

```
Workspaces/Standard/2026-11-13_14h22_31.png               fertiges Bild (landet in Word)
Workspaces/Standard/.spruce/2026-11-13_14h22_31.json      die Objekte: Pfeile, Schritte, Text
Workspaces/Standard/.spruce/2026-11-13_14h22_31.src.png   das unberührte Original
```

Die JSON-Datei ist die Quelle der Wahrheit, das fertige PNG wird daraus erzeugt. JSON und Original entstehen erst, wenn
das Bild im Editor geöffnet wird. Format: [Kapitel 5](ARCHITECTURE.md#5-das-annotationsformat).

**2. Das Dokument ändert man nur über einen Weg.** Im Editor `EditorViewModel.Mutate(...)`, beim Ziehen
`BeginGesture`/`EndGesture`, im Kern `EditSession.Mutate`. Wer `Document.Objects` direkt ändert, verliert Rückgängig, die
Anzeige „nicht gespeichert“ und das Neuzeichnen.

**3. Koordinaten sind Bildpixel des zugeschnittenen Bildes.** Bildschirmkoordinaten gibt es nur in `Capture/`.
Mauspositionen rechnet allein `CanvasView.ToImage` um. Annotationen kennen keinen Skalierungsfaktor. Fast jeder
Positionsfehler kommt von hier, deshalb vorher [Kapitel 6](ARCHITECTURE.md#6-koordinatenräume) lesen.

**4. Schrittnummern werden nie gespeichert.** Sie ergeben sich aus der Reihenfolge der Schritte. Deshalb rücken sie beim
Löschen von selbst nach. Speichere niemals ein Feld `number`.

## 5. Regeln und ihre Gründe

Die vollständige, nummerierte Fassung steht in [`CLAUDE.md`](CLAUDE.md) und ist für alle Mitwirkenden verbindlich, nicht
nur für Claude. Das Wichtigste:

| Regel | Grund |
|---|---|
| Nichts erscheint ungefragt mitten auf dem Bildschirm, nie eine `MessageBox` | Genau das störte an anderen Werkzeugen. Fehler gehen nach `SpruceData/spruce.log` |
| Kein Netzwerk, keine Telemetrie, keine Update-Prüfung | Zusage an die Nutzer |
| Annotationen nie ins Original einbrennen | Jedes Bild soll dauerhaft bearbeitbar bleiben |
| Alle Nutzerdaten unter `SpruceData/` | Das Programm ist portabel |
| Nur zwei Registrywerte, beide nur auf ausdrückliches Ankreuzen | Spruce drängt sich nicht auf |
| `Spruce.Core` kennt kein WPF, WinForms oder Win32 | Die Logik bleibt ohne Bildschirm testbar |
| Build ohne Warnungen | Eine geduldete Warnung verdeckt die nächste echte |
| Keine neuen NuGet-Pakete ohne Absprache | Größe, Lizenzpflichten, Pflegeaufwand |
| Akzentfarbe Tannengrün `#1F5C3A`, nie Rot | Erkennbarkeit; zentral in `Theme/Colors.xaml` |
| Ändert sich ein Fakt, ändert sich das Dokument im selben Commit | Ein falsches Handbuch ist schlimmer als keines |

Wirkt eine Stelle umständlich, sieh vor dem „Verbessern“ in
[`ARCHITECTURE.md` Kapitel 8](ARCHITECTURE.md#8-entscheidungen-und-ihre-gründe) nach. Dort steht zu jeder Entscheidung der
Grund.

## 6. Die erste Änderung

1. Passendes Rezept wählen, jedes enthält ein Codeskelett:

   | Ich will … | Rezept |
   |---|---|
   | ein Zeichenwerkzeug mit neuem Objekt | [2](docs/ERWEITERN.md#2-annotationswerkzeug-mit-neuem-objekttyp-ziehwerkzeug) |
   | ein Werkzeug mit mehreren Klicks | [3](docs/ERWEITERN.md#3-werkzeug-aus-mehreren-klicks-oder-tasten-zeichenflächen-modus) |
   | ein Werkzeug für ein vorhandenes Objekt | [4](docs/ERWEITERN.md#4-werkzeug-mit-vorhandenem-objekttyp) |
   | einen Effekt auf das ganze Bild | [6](docs/ERWEITERN.md#6-einen-bildweiten-effekt-hinzufügen) |
   | eine globale Tastenkombination | [7](docs/ERWEITERN.md#7-eine-neue-hotkey-aktion-hinzufügen) |
   | eine Einstellung | [8](docs/ERWEITERN.md#8-eine-neue-einstellung-hinzufügen) |
   | einen Befehl im Arbeitsbereich | [9](docs/ERWEITERN.md#9-einen-neuen-befehl-im-arbeitsbereich-fenster-hinzufügen) |

2. Einen Branch anlegen. Logik nach `Spruce.Core` mit Test, Oberfläche nach `Spruce.App`.
3. Prüfen wie in [Abschnitt 7](#7-prüfen).
4. Dokumente und `CHANGELOG.md` nachziehen und committen, auf Deutsch im Stil `feat: …`, `fix: …`, `docs: …`, `chore: …`.

**Beispiel zum Umfang:** Ein neues Ziehwerkzeug „Kreuz“ berührt sechs Stellen: Objektklasse in `Annotations/Objects/`,
Zeile in `AnnotationJson.ObjectTypes`, Maler in `SkiaAnnotationRenderer.DefaultPainters`, `HitTesting` und `ObjectResize`,
Werkzeugdatei in `Editor/Tools/`, Zeile in `ToolRegistry.All`. Vergisst du JSON, Maler, Treffertest oder
Größenänderung, meldet das ein Test. Ob das Objekt drehbar ist (`CanRotate`), prüft kein Test; das entscheidest du.

## 7. Prüfen

**Immer:** `dotnet build Spruce.slnx` ohne Warnung, `dotnet test Spruce.slnx` grün.

**Bei jeder Änderung an der Oberfläche:** Fenster als PNG rendern **und das Bild ansehen**. Dafür gibt es im Debug-Build
Schalter, die nie ein Fenster zeigen und keine Nutzerdaten anfassen:

```powershell
dotnet build src/Spruce.App
$exe = "src\Spruce.App\bin\Debug\net10.0-windows\win-x64\Spruce.exe"
Start-Process $exe -ArgumentList "--debug-render-editor", "$env:TEMP\editor.png" -Wait
```

Weitere Schalter: [`ARCHITECTURE.md` Kapitel 10](ARCHITECTURE.md#10-sichtprüfung-ohne-bildschirm). Achtung beim
Veröffentlichen: `--debug-render-settings` zeigt den Pfad des Temp-Ordners und damit den **Windows-Benutzernamen**. Vor dem
Einchecken eines solchen Bildes unkenntlich machen.

**Nur ein Mensch kann prüfen:** echte Maus, Fokus, Zwischenablage, globale Hotkeys, mehrere Monitore. Dafür gibt es die
[Handprüfliste](ARCHITECTURE.md#12-handprüfliste), zehn bis fünfzehn Minuten. Eine KI soll offen sagen, dass sie das
nicht geprüft hat, und die betroffenen Punkte nennen.

## 8. Stand, Grenzen, offene Punkte

Stand ist Version 1.3.0. Alle in der [README](README.md#was-drin-ist) genannten Funktionen sind eingebaut.

- **Handprüfliste:** Laut Handbuch wurde sie während des Baus nicht durchgeführt. Ein vollständiger Durchgang ist ein
  guter erster Beitrag.
- **Vorgemerkte Ideen:** Texterkennung (nur örtlich, ohne Netz) und das Aufnehmen scrollender Fenster, mit Einstiegspunkten in
  [`ARCHITECTURE.md` 11.1](ARCHITECTURE.md#111-vom-besitzer-vorgemerkte-zukunftsfunktionen).
- **Bekannte Kleinigkeiten:** [`ARCHITECTURE.md` 11.3](ARCHITECTURE.md#113-bekannte-kleinigkeiten-nach-bereichen).
- **Zuletzt geprüft (25.12.2026, Version 1.3.0, Windows 11):** Build ohne Warnungen, alle 847 Tests grün (626 Core, 221 App), Paket
  gebaut, Programmstart ohne Fenster.

## 9. Welches Dokument wofür

| Frage | Dokument |
|---|---|
| Was kann Spruce, wie benutze ich es? | [`README.md`](README.md), ausführlich `Website/anleitung.html` |
| Wie fange ich an? | diese Datei |
| Was darf ich nicht? | [`CLAUDE.md`](CLAUDE.md) |
| Wie baue ich X ein? | [`docs/ERWEITERN.md`](docs/ERWEITERN.md) |
| Wie und warum ist es so gebaut? | [`ARCHITECTURE.md`](ARCHITECTURE.md) |
| Was war ursprünglich beabsichtigt? | [`docs/superpowers/specs/2026-11-13-spruce-design.md`](docs/superpowers/specs/2026-11-13-spruce-design.md) (historisch) |
| Wie liefere ich eine Version aus? | [`docs/RELEASE.md`](docs/RELEASE.md) |

## 10. Startauftrag für eine KI

Claude Code liest `CLAUDE.md` von selbst. Anderen Werkzeugen gibst du diesen Text mit:

> Du arbeitest am Projekt Spruce. Lies zuerst `KI-Anleitung.md` und `CLAUDE.md` vollständig, dann die Einleitung von
> `ARCHITECTURE.md` („Wenn du nur drei Dinge liest“) und das passende Rezept in `docs/ERWEITERN.md`. Baue und teste das
> Projekt vor der ersten Änderung. Halte die harten Regeln aus `CLAUDE.md` ein. Starte die Anwendung nicht normal und
> verändere weder Zwischenablage noch Registry. Rendere bei Änderungen an der Oberfläche das Fenster als PNG und sieh es dir an.
> Sag am Ende, was du geprüft hast und was ein Mensch noch prüfen muss.
>
> Meine Aufgabe für dich: …

## 11. Lizenz für Mitwirkende

Spruce steht unter der **GPL-3.0** ([`LICENSE.txt`](LICENSE.txt)). Wer eine veränderte Fassung weitergibt, veröffentlicht ihren
Quellcode unter derselben Lizenz, kennzeichnet die Änderungen und lässt die Namensnennung in [`NOTICE.txt`](NOTICE.txt)
stehen: „Beruht auf Spruce von Bastian Mertinkat (mertinkat.de)“. Beiträge zu diesem Repository stehen unter derselben
Lizenz, einschließlich der Zusatzerlaubnis für die .NET-Laufzeit in `NOTICE.txt`. Übernimm nur Code, dessen Lizenz mit der GPL-3.0 vereinbar ist.
