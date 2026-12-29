# Spruce für Linux (Avalonia, AppImage): Entwurf

Datum: 29.12.2026. Status: **wartet auf Freigabe durch Bastian.**
Grundlagen: `ARCHITECTURE.md`, `CLAUDE.md`, die Übergabe der Windows-Sitzung (`Apps/spruce/Übergabe.md`) und
`docs/linux/versuch.md`.

## 1. Absicht

Spruce soll unter Linux dasselbe leisten wie unter Windows: Ausschnitt aufnehmen, annotieren, einfügen. Zuerst für
Bastians KDE-Rechner, aber von Anfang an so gebaut, dass man die Datei an andere weitergeben kann.

**Ziele**
1. Eine AppImage-Datei, Daten in `SpruceData/` daneben, keine Installation.
2. Alle Nachbearbeitungsfunktionen: 14 Werkzeuge, Eigenschaftenleiste, Schritte, Zuschnitt, Bildeffekte, Pipette,
   Raster, Rückgängig, Tastenkürzel. Das hat Vorrang.
3. Arbeitsbereich und Einstellungen wie unter Windows.
4. Aufnahmen und Annotationen zwischen Windows und Linux austauschbar.
5. Aussehen, Texte und Bedienung wie unter Windows.

**Nicht-Ziele:** Erkennung von Teilbereichen eines Fensters; Video, Cloud, KI; Installer und Paketquellen; macOS.

**Gescheitert, wenn** etwas ungefragt auf dem Bildschirm erscheint, ein Bild nicht mehr editierbar ist, die
Windows-Fassung Schaden nimmt oder ein Test abgeschwächt wird, damit er grün ist.

## 2. Wege

| Weg | Dafür | Dagegen |
|---|---|---|
| **Avalonia/C#, `Spruce.Core` weiterverwenden (gewählt)** | Kern und Tests bleiben; Werkzeuge und Logik großteils übertragbar; spätere Windows-Änderungen leicht nachzuziehen | natives Wayland in Avalonia gilt als experimentell |
| Rust/GTK4 (`spruce-rs`) weiterführen | Kern war fertig | ganze Oberfläche neu; jede Änderung zweimal; GTK schwer ins AppImage |

Bastian hat Avalonia gewählt; `spruce-rs` ist lokal gelöscht.

## 3. Aufbau

- Gleiches Repository, Zweig `linux`, neues Projekt `src/Spruce.Linux` und `tests/Spruce.Linux.Tests`.
  Die WPF-App bleibt unverändert.
- Ordner und Dateinamen wie in `Spruce.App` (`Editor/Tools/`, `Capture/`, `Workspace/` …).
- **Werkzeuge und ViewModels werden zunächst übertragen, also kopiert** (Entscheidung des Entwurfs). Sie enthalten
  WPF-Typen; ein gemeinsames Projekt hieße, die Windows-App umzubauen, deren Tests hier nicht laufen. Ob die
  gemeinsame Logik später zusammengezogen wird, wird nach dem Editor entschieden.
- Systemanbindung hinter kleinen Schnittstellen (`IScreenSource`, `IGlobalHotkeys`, `IClipboardTarget`,
  `IFileRemover`, `IRunKey`); die Umsetzung wird einmal beim Start gewählt.
- Darstellung nativ über Wayland (`UseWayland()`), ohne Wayland über X11. Schalter zum Erzwingen von X11.
- **Die Überlagerung läuft als eigener Prozess über X11** (Entscheidung Bastian, 29.12.2026): dasselbe Programm mit
  `--overlay`, bekommt das eingefrorene Bild und meldet den gewählten Ausschnitt in Bildpunkten zurück. Grund: Unter
  nativem Wayland legt Avalonia alle Vollbildfenster auf denselben Monitor. Das Bild beim Ziehen kann dabei unschärfer
  wirken; gespeichert wird in voller Auflösung.
- Das Zeichnen bleibt allein bei `SkiaAnnotationRenderer` und `ImageEffectsRenderer`.
- Neue Pakete: `Avalonia`, `Avalonia.Desktop`, `Avalonia.Wayland`, `Avalonia.Themes.Fluent` (12.2.2),
  `SkiaSharp.NativeAssets.Linux` 4.156.0 (nur im Linux-Projekt und bedingt im Testprojekt, nicht im Kern),
  `Tmds.DBus.Protocol`. Weitere nur nach Rücksprache. **Mit der Freigabe dieses Entwurfs gelten sie als genehmigt.**

## 4. Verhalten unter Linux

**Aufnahme.** Unter KDE zuerst direkt über KWin (`org.kde.KWin.ScreenShot2.CaptureWorkspace`): Rohpixel aller Monitore
in höchster Auflösung mit Mauszeiger, wie sie auch das KDE-Portal liefert, aber ohne PNG-Umweg. (Geändert am
2026-12-29: Das Portal brauchte bei drei Monitoren 0,7 bis 3 s, der direkte Weg unter 0,3 s. Auf KWin 6.8.4 ist der
Aufruf ohne Freigabe möglich; ob andere Versionen ihn verweigern, ist ungeprüft.) Sonst, und bei jedem Fehler, Portal
`Screenshot` ohne Dialog, ganzes Bild; die vom Portal in `~/Bilder` angelegte Datei wird nach dem Lesen gelöscht. Danach je Monitor eine Vollbild-Überlagerung mit dem eingefrorenen Bild. Arten: Bereich, ganzer
Bildschirm, letzter Bereich, verzögert, Farbe aufnehmen.

**Freigabe zur Aufnahme.** Das System merkt sich die Erlaubnis je App-Kennung (im Versuch steht für
`de.mertinkat.spruce` ein „yes“ im Portal-Speicher; die erste Aufnahme dauerte 5,6 s, vermutlich wegen einer Abfrage).
„Globale Tasten einrichten“ löst deshalb gleich eine erste Aufnahme aus und verwirft sie, damit eine Abfrage beim
Einrichten erscheint und nicht beim ersten Tastendruck. „Entfernen“ nimmt auch diesen Eintrag zurück. (Seit dem direkten Weg über KWin
betrifft das nur noch den Portal-Weg: Unter KDE fragt nichts nach, solange KWin antwortet.)

**Globale Tasten.** Portal `GlobalShortcuts`. Dafür legt Spruce `~/.local/share/applications/de.mertinkat.spruce.desktop`
an, **nur** nach Klick auf „Globale Tasten einrichten“ (Einstellungen; auch im Menü am Symbol). „Entfernen“ löscht die
Datei **und** die Belegung beim System (unter KDE über `org.kde.kglobalaccel`; im Versuch blieb sie sonst stehen).
Wird die AppImage-Datei verschoben, wird ein vorhandener Eintrag beim Start berichtigt. Die Einstellungen zeigen die
wirklich geltende Kombination; vergeben wird sie vom System.
Tasten werden **nur** gebunden, wenn das System die App-Kennung angenommen hat (sonst landete die Belegung im Versuch
unter Konsole). Schlägt die Anmeldung fehl oder fehlt sie, bindet Spruce nichts und verweist auf `--capture`.

Ohne Einrichtung: Aufnahme über das Symbol, über einen zweiten Start oder über `Spruce.AppImage --capture`, das man
selbst auf eine Taste legen kann.

**Daten.** `SpruceData/` neben der AppImage-Datei (`$APPIMAGE`). Ist der Ordner nicht beschreibbar, schreibt Spruce
nirgendwo anders hin, sondern meldet es per Hinweis und auf der Fehlerausgabe.

**Übriges**
- Zwischenablage: `image/png` und `text/uri-list` zugleich.
- Hinweis „Aufnahme kopiert“: flüchtige Systembenachrichtigung ohne Ton (ein eigenes Fenster lässt sich unter
  Wayland nicht in die Ecke setzen).
- Papierkorb nach freedesktop.org. Autostart als `~/.config/autostart/spruce.desktop`, nur auf Ankreuzen.
- Einzelinstanz über einen Socket in `$XDG_RUNTIME_DIR`, je Programmpfad.
- Schriften: Selawik eingebettet als Ersatz für Segoe UI, nur wenn diese fehlt; im JSON bleibt der Name. Für die
  anderen Editor-Schriften metrisch passende Ersatzschriften. Symbole werden als Pfade gezeichnet.

**Abweichungen von Windows**

| Funktion | Linux |
|---|---|
| „Ganzer Bildschirm“ nimmt den Monitor unter dem Zeiger | nimmt alle Monitore zusammen (Wayland nennt die Zeigerposition nicht); ein einzelner Monitor: in der Auswahl klicken oder `Eingabe` |
| Auswahl über zwei Monitore ziehen | entfällt; eine Auswahl bleibt auf einem Monitor |
| Fenster unter dem Zeiger umranden, Mausrad | entfällt; nur Bereich und Bildschirm |
| „Aktives Fenster aufnehmen“ | entfällt in der ersten Fassung; später nachrüstbar (neuere Portalfassung oder KWin) |
| Mauszeiger mit aufnehmen | entfällt (das Screenshot-Portal hat dafür keine Option) |
| Pfeiltasten in der Aufnahme | bewegen ein gezeichnetes Fadenkreuz, nicht den echten Zeiger |
| Tasten frei belegen | Spruce schlägt vor, das System entscheidet |
| Vorgabe `Druck` für die Aufnahme | dieselbe Vorgabe als Vorschlag beim Einrichten; hält schon ein anderes Programm die Taste, entscheidet der Benutzer im Fenster des Systems |
| Druck-Taste freigeben (Option) | entfällt; Umlegen in den Systemeinstellungen |
| Arbeitsbereich öffnet in der Ecke | normales Fenster |

## 5. Änderungen am Kern (klein, einzeln committet)

- `WorkspaceStore.NameProblem` (die einzige Stelle): feste Liste der unter Windows verbotenen Zeichen einschließlich
  der Steuerzeichen 0–31, damit sich Windows nicht anders verhält.
- `PathLayoutTests`: Erwartungen mit `Path.Combine` bilden.
- Die fünf Dateisperr-Tests bekommen unter Linux eine gleichwertige Fehlerursache (z. B. Verzeichnis im Weg,
  fehlschlagender `IFileRemover`); unter Windows bleiben sie unverändert.
- Schriftwahl prüfen, welche Schrift Skia wirklich liefert (stiller Ersatz).

## 6. Risiken

| Risiko | Was dann |
|---|---|
| *(entschieden: X11-Hilfsprozess; an echten Monitoren noch zu bestätigen)* Unter Wayland kann ein Programm seine Fenster nicht platzieren; ob Avalonia eine Vollbild-Überlagerung gezielt auf jeden Monitor bringt, ist **ungeprüft** | **erste Aufgabe in Phase 1**, mit drei Monitoren; Ausweg X11-Darstellung nur für die Überlagerung oder Layer Shell. Bei Fehlschlag anhalten und berichten |
| Portal liefert bei gemischter Skalierung alles auf die höchste hochgerechnet | im selben Test messen; unter KDE Aufnahme je Monitor über KWin |
| Natives Wayland in Avalonia hat Lücken (Ziehen nach außen, Zwischenablage, Dialoge) | früh in Phase 2 und 3 prüfen; X11-Darstellung als Rückfall |
| Erste Aufnahme brauchte im Versuch 5,6 s | Ursache klären; Ziel unter 0,5 s ab der zweiten **und** ersten Aufnahme |
| GNOME, X11, andere Distributionen | Portalwege sollten passen, sind aber **ungeprüft** und werden nicht als unterstützt bezeichnet, bevor sie getestet sind |

## 7. Ablauf

Jede Phase endet mit einem AppImage, das Bastian ausprobiert.

| Phase | Inhalt | Fertig, wenn |
|---|---|---|
| 1 Fundament | Überlagerung auf drei Monitoren klären; Projektgerüst; Kern-Anpassungen; Projektregeln anpassen; AppImage-Bauskript | Überlagerung richtig auf allen Monitoren; alle Kern-Tests grün |
| 2 Durchstich | Symbol (mit Linksklick), zweiter Start, Aufnahme, Speichern, Zwischenablage, Tasten einrichten | Taste, ziehen, Einfügen in LibreOffice Writer |
| 3 Editor | Zeichenfläche, alle Werkzeuge, Leiste, Zuschnitt, Effekte, Raster, Pipette | entspricht den Windows-Bildern; Werkzeug-Tests grün |
| 4 Arbeitsbereich und Einstellungen | wie Windows | ebenso |
| 5 Auslieferung | Lizenztexte (`NOTICE.txt`, `THIRD-PARTY-NOTICES.txt` um Avalonia ergänzen), Handbuch, Test auf zweiter Distribution | Handprüfliste abgearbeitet |

**Projektregeln (Phase 1):** `CLAUDE.md` Regeln 2, 4, 9, 13 und 15 um Linux ergänzen, das Nicht-Ziel „Linux/macOS“ in
`ARCHITECTURE.md` 1.2 und in `KI-Anleitung.md` ändern. `Spruce.Linux` und seine Tests kommen in `Spruce.slnx`; die
Lösung muss damit unter Windows weiter vollständig bauen, unter Linux mit `-p:EnableWindowsTargeting=true`.

**Prüfen:** Core- und Linux-Tests grün; `--debug-render-*`-Schalter wie unter Windows und die Bilder ansehen;
Bildvergleich gegen unter Windows erzeugte Referenzen; Windows-Lösung baut weiterhin warnungsfrei
(`-p:EnableWindowsTargeting=true`), ihre App-Tests laufen nur unter Windows.

## 8. Offen

- `docs/referenz/` und `tools/Referenz` aus der Übergabe fehlen; vor Ende von Phase 1 von der Windows-Sitzung
  nachliefern (sonst unter Windows neu erzeugen).
- Das neue Anwenderhandbuch aus `Apps/spruce` ist noch nicht übernommen (Phase 5).
- Aus dem Versuch ungeprüft: Einfügen aus der Zwischenablage, zweiter Start, Linksklick aufs Symbol (kein Eintrag
  im Protokoll), drei Monitore.

**Dem Umsetzer überlassen:** Aufteilung der Klassen, Art des Papierkorb-Zugriffs, Aufbau des Bauskripts,
Auswahl der Ersatzschriften (frei lizenziert).
