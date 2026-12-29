# Linux-Fassung: Machbarkeitsversuch (29.12.2026)

Entscheidungen: Avalonia/C# mit `Spruce.Core`, Auslieferung als AppImage, Vorlage 1.3.0 plus Schritt-Änderungen
(Zweig `linux`). Die frühere Rust-Fassung (`spruce-rs`) wurde lokal gelöscht.

System: CachyOS, KDE Plasma, Wayland; beim Versuch nur eDP-1 angeschlossen (3000×1877, Skalierung 1,6).
.NET SDK 10.0.405 in `~/.dotnet`.

| Prüfpunkt | Ergebnis |
|---|---|
| Kern und Tests unter Linux | 623 von 637 grün. 14 erwartete Fehlschläge: Windows-Pfade (5), Dateisperren (5), erlaubte Namenszeichen (4) |
| Avalonia 12.2.2 mit SkiaSharp 4.156.0 | zeichnet (Bildschirm-unabhängig und im AppImage) |
| Aufnahme über das Portal (`interactive=false`) | 3000×1877 in etwa 0,4 s, auch aus dem AppImage und ohne App-Kennung |
| Überlagerung | XWayland meldet Skalierung 1 (vermutlich unscharf). Mit `UseWayland()` (`SPRUCE_WAYLAND=1`) Skalierung 1,6 |
| Ziehen, Zuschnitt, Zwischenablage, Infobereich, zweiter Start | **noch nicht geprüft** (Handprüfung) |
| Globale Taste (Portal `GlobalShortcuts`) | Ohne App-Kennung landet sie unter dem startenden Terminal. Mit `.desktop`-Datei richtige Zuordnung; **eine wirksame Taste ist noch nicht nachgewiesen** |
| Mehrere Monitore | **noch nicht geprüft** |

## Folgen für den Entwurf
- Für die globale Taste braucht Spruce eine `.desktop`-Datei in `~/.local/share/applications` (außerhalb von
  `SpruceData`, noch mit Bastian zu entscheiden).
- `SpruceData` liegt neben der AppImage-Datei (`$APPIMAGE`).
- Die Portal-Aufnahme legt eine Datei in `~/Bilder` ab; Spruce muss sie nach dem Lesen löschen.
- `WorkspaceRegistry.NameProblem` braucht eine feste Liste der unter Windows verbotenen Zeichen.

## Frühere KWin-Messung (01.12.2026, aus `spruce-rs`, drei Monitore 2560×1440 @1, 3440×1440 @1, eDP @1,6)
- `CaptureWorkspace(native-resolution)` liefert ein Bild in der höchsten Skalierung aller Monitore (12600×2512);
  Monitore mit Skalierung 1 werden hochgerechnet. Ob das Portal sich genauso verhält, ist zu prüfen.
- `CaptureScreen` je Monitor wäre der KWin-Weg zu echten Pixeln; ein KWin-Skript liefert Fensterrahmen in rund 2 ms.

## Handprüfung durch Bastian (29.12.2026, nur eDP-1)
- Globale Taste: KDE-Dialog beim ersten Mal, danach wirksam (`Strg+Umschalt+S`); nach Neustart ohne Dialog neu gebunden
  (nach dem Neustart nicht erneut gedrückt).
- Zwei Aufnahmen über die Taste: erste 5,6 s (Ursache offen), zweite 0,3 s.
- Ausschnitte in echten Bildpunkten (482×224 Fensterpunkte → 771×359).
- Im Protokoll nicht vorhanden: zweiter Start bei laufender Instanz, Linksklick und Menü im Infobereich.
- Drei Monitore weiterhin ungeprüft.
- `--aufraeumen` entfernt nur die `.desktop`-Datei, nicht die Tastenbelegung bei KDE (von Hand abgemeldet).
  Spruce muss beides zurücknehmen können.
- Nachtrag: Symbol im Infobereich laut Bastian sichtbar und reagiert auf Klick (kein Linksklick-Eintrag im Protokoll).
  Einfügen aus der Zwischenablage noch nicht geprüft. `.desktop`-Datei für die globale Taste: von Bastian erlaubt.

## Ersatztest mit drei virtuellen Monitoren (29.12.2026, verschachteltes KWin, je 1920×1080, Skalierung 1)
| Darstellung | Vollbild je Monitor |
|---|---|
| natives Wayland (`UseWayland()`) | **gescheitert:** alle drei Fenster landen auf dem ersten Monitor |
| X11 über XWayland | richtig: jedes Fenster auf seinem Monitor, volle Größe |

Gemessen: Avalonias `ScreenFromWindow` (kein Bildpunktvergleich, das Portal fehlt in der verschachtelten Sitzung).
Wayland-Protokoll (`WAYLAND_DEBUG=1`): dreimal `set_fullscreen(nil)`, alle Flächen betreten denselben Ausgang;
Vollbild vor `Show()` ändert nichts. X11 mit Virtual-1 auf 1,6: jedes Fenster auf seinem Monitor in voller Größe.
Auf den echten drei Monitoren noch nicht bestätigt. Folge nach Plan Task 1 Step 4: Entscheidung von Bastian nötig.

Entscheidung Bastian (29.12.2026): App unter Wayland, Überlagerung als X11-Prozess.

## Phase 2, Aufgabe 1: Zwischenablage (29.12.2026, automatisch gemessen, nur eDP-1)
| Weg | Ergebnis |
|---|---|
| Wayland-App ohne Fenster | nichts kommt an, obwohl Avalonia Erfolg meldet |
| Wayland-App mit gezeigtem Fenster | Formate angeboten, Bild leer (0 Bytes) |
| X11-Prozess ohne Fenster (`image/png` + Dateiverweis über `DataFormat.File`) | bitgenau, auch nach Prozessende (KDE übernimmt) |

Haltezeit vor Prozessende: 0 ms reicht nicht, ab 50 ms in je 3 von 3 Läufen erhalten. Ein Dateiverweis als eigenes
Bytefeld `text/uri-list` bleibt leer. Kaltstart eines Prozesses bis „gesetzt“: rund 0,7 s (ohne AppImage-Einhängen),
deshalb läuft der X11-Helfer dauerhaft mit (Befehle über Standardeingabe). Erste Überlagerung aus dem Helfer:
563 ms nach Befehl, plus 273 ms Portalaufnahme. Offen: Prüfung mit Tastendruck durch Bastian (Tastatur, Writer).

### Prüfung mit Tastendruck durch Bastian (29.12.2026, 13:28)
- `Esc` kam im X11-Helfer direkt nach der globalen Taste an.
- Taste bis sichtbare Überlagerung: erstes Mal 0,70 s, danach 0,34 und 0,38 s (davon Portalaufnahme 0,23–0,28 s).
- Zwischenablage zweimal bitgenau (aus der App mit `wl-paste` geprüft).
- Linksklick aufs Symbol im Infobereich kam an.
- **Aufgabe 1 bestanden.** Folge für Aufgabe 3: ein dauerhaft laufender X11-Helfer für Überlagerung und
  Zwischenablage; beim Start vorwärmen, damit auch die erste Aufnahme schnell ist.
- Einfügen in Writer (auch nach dem Beenden) und `Esc`: laut Bastian in Ordnung.

## Phase 2, Aufgaben 2–8: echte App (29.12.2026, automatisch)
- eDP-1: Aufnahme „Letzter Bereich“ speichert, Zwischenablage bitgenau mit Dateiverweis; Portaldatei und Laufzeitbilder
  danach weg. Menü am Symbol vorhanden („einrichten“ ohne AppImage grau), Menüklick nimmt auf, „Beenden“ lässt nichts zurück.
- Zwei gleichzeitige Starts: eine Instanz, der zweite öffnet die Auswahl. Portalaufnahme 0,26 s, erste Überlagerung 0,47 s.
- Bild dekodieren: 3000×1877 31 ms, 12600×2512 145 ms (künstliches Bild; App und Helfer dekodieren je einmal).
- Verschachteltes KWin, echter Helfer: Überlagerung auf drei Monitoren bleibt stehen (kein Selbstabbruch), nach
  Abschalten eines Monitors sieht der laufende Helfer zwei.
- Ungeprüft: Ziehen, Tasten und `Esc` mit echtem Zeiger im neuen Helfer, globale Tasten, Hinweis sichtbar: `handpruefung.md`.

### Handprüfung durch Bastian (29.12.2026, eDP-1)
- Laut Bastian: Prüfliste abgearbeitet, alles funktioniert. Nur ein Monitor (laut Protokoll), drei Monitore offen.
- Protokoll: Portalaufnahme 0,24–0,43 s, ganz erste nach dem Start einmal 7,3 s (Ursache ungeprüft, möglich ist eine
  Rückfrage des Systems); Überlagerung beim ersten Mal 0,42–0,57 s, danach 0,07–0,17 s.
- Danach im System gesehen: Desktop-Datei neu geschrieben (14:10), bei KDE ist `capture` angelegt, aber **ohne aktive
  Taste** (Vorschlag `Strg+Umschalt+S` nur als Vorgabe). Offen: ob das nach „Entfernen“ und erneutem „Einrichten“
  passiert.

### Nachbesserungen nach Bastians Test (29.12.2026)
- KDE speichert eine Taste nur, wenn sein Fenster sie beim Bestätigen enthält; ohne Taste meldet Spruce jetzt keinen Erfolg.
- Das Menü am Symbol öffnete sich nach Änderungen erst beim zweiten Versuch: Es wird nach dem Start nicht mehr geändert.
  Danach laut Bastian alles wie gewünscht, `Strg+Umschalt+S` wirkte.
- Auf Bastians Wunsch ist der Vorschlag jetzt `Druck` (bei ihm von keinem Programm belegt).
- Bestätigt durch Bastian: `Druck` steht im KDE-Fenster und löst die Aufnahme aus. Phase 2 auf eDP-1 abgenommen.
