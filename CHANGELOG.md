# Änderungen

Alle nennenswerten Änderungen an Spruce. Die Versionen folgen dem Stil von
[Semantic Versioning](https://semver.org/lang/de/): neue Funktionen erhöhen die mittlere Stelle, reine Korrekturen
die letzte. Die Version der EXE steht in `src/Spruce.App/Spruce.App.csproj` (`<Version>`) und erscheint in den
Einstellungen unter „System".

> Die Versionen bis 1.2.2 entstanden vor der Veröffentlichung auf GitHub; für sie gibt es hier keine Tags und keine
> Historie. Tags beginnen mit der ersten hier veröffentlichten Version.

## Linux 1.6.2 – 2026-12-29

### Behoben
- Handbuch: Ein Ausschnitt bleibt auf einem Monitor; Alt+Druck lässt sich nicht belegen.

## Linux 1.6.1 – 2026-12-29

### Behoben
- Eine gerade gesetzte, noch gedrückte Taste startet keine Aufnahme.
- Ziffern mit Umschalt werden nicht mehr angenommen: Sie hätten nie ausgelöst.

## Linux 1.6.0 – 2026-12-29

Nur die Linux-Fassung.

### Neu
- KDE: Die globalen Tasten lassen sich direkt in den Einstellungen ändern (Feld anklicken, Tasten drücken). Eine
  vergebene Taste wird nie weggenommen.

### Geändert
- Die Einträge zum Einrichten und Entfernen der Tasten stehen nicht mehr im Menü am Symbol, nur noch in den
  Einstellungen.
- Schärfere Aufnahmen bei unterschiedlich skalierten Monitoren (KDE): Ein Ausschnitt auf einem kleiner skalierten
  Monitor hat dessen echte Bildpunkte, statt vergrößert zu sein. Solche Bilder haben entsprechend weniger Punkte.

### Behoben
- Lässt sich das Handbuch nicht öffnen, erscheint ein Hinweis.
- Bau des AppImage: nennt eine geänderte Komponente beim Namen, lässt nach einem Abbruch keine alte Datei liegen,
  prüft auch die Fassung des Startprogramms in `NOTICE.txt`.

## Linux 1.5.2 – 2026-12-29

### Behoben
- Handbuch: ergänzt und berichtigt zu Esc im Editor, Strg beim Zeichnen, Umzug und Update, Beenden ohne Symbol und
  den kurzlebigen Dateien im Laufzeitordner.

## Linux 1.5.1 – 2026-12-29

### Behoben
- Handbuch: Ein Klick ohne Ziehen und die Eingabetaste nehmen den ganzen Monitor auf; „Kopieren“ speichert
  ungespeicherte Änderungen mit. Beides stand falsch oder gar nicht darin.
- Windows-Auslieferung: `publish.ps1` prüft die Versionen in `NOTICE.txt` wieder nur im Windows-Teil; der neue
  Linux-Block hätte die Prüfung sonst erfüllen können.

## Linux 1.5.0 – 2026-12-29

Nur die Linux-Fassung.

### Neu
- Handbuch in der App: über „Handbuch“ im Menü am Symbol oder im Info-Fenster. Derselbe Text liegt unter
  `docs/linux/anleitung.md` und im AppImage unter `usr/share/doc/spruce/`.

### Geändert
- Das AppImage trägt jetzt die Lizenztexte aller gebündelten Komponenten und ein festgelegtes, per Prüfsumme
  geprüftes Startprogramm (type2-runtime 20251108) statt dessen, was `appimagetool` gerade mitbringt.

## Linux 1.4.4 – 2026-12-29

Nur die Linux-Fassung.

### Behoben
- Sind die globalen Tasten schon eingerichtet, öffnet „Einrichten“ (Einstellungen) bzw. „Globale Tasten einrichten“
  (Menü am Symbol) jetzt das Fenster des Systems zum Ändern der Tasten. Vorher geschah sichtbar nichts.

## Linux 1.4.3 – 2026-12-29

Nur die Linux-Fassung.

### Behoben
- Unter KDE dauert es nach der Aufnahmetaste nicht mehr mehrere Sekunden, bis die Auswahl möglich ist. Spruce holt das
  Bild direkt bei KWin, statt das System-Portal erst eine PNG-Datei aller Monitore schreiben zu lassen. Verweigert
  KWin den Aufruf oder läuft ein anderer Desktop, wird wie bisher das Portal benutzt.

## Linux 1.4.2 – 2026-12-29

Nur die Linux-Fassung.

### Behoben
- Die Tastenliste in den Einstellungen fragt das System neu, sobald das Fenster nach vorn kommt, und folgt auch dem
  Einrichten und Entfernen über das Menü.

## Linux 1.4.1 – 2026-12-29

Nur die Linux-Fassung.

### Behoben
- Wurde der aktive Arbeitsbereich bei beendetem Spruce umbenannt, gilt beim Start „Standard“ (statt den alten Ordner neu anzulegen).
- Das Auswahlfeld der Arbeitsbereiche bleibt gefüllt, wenn einer hinzukommt.
- Nach der Löschfrage wirken die Tasten in der Sammlung weiter.

## Linux 1.4.0 – 2026-12-29

Nur die Linux-Fassung (Testfassung, noch nicht veröffentlicht).

### Neu
- **Arbeitsbereich-Fenster** (Linksklick aufs Symbol oder Menü): Vorschauen nach Tagen, Suche, Mehrfachauswahl,
  Kopieren, Umbenennen, Löschen in den Papierkorb, Ziehen in andere Programme, Arbeitsbereich wechseln.
- **Einstellungen:** Tasten, Verzögerung, Arbeitsbereiche, Farbe und Strichstärke, Vorschaugröße, Autostart.
- **Info-Fenster.**
- „Arbeitsbereich öffnen“ und „Farbe aufnehmen“ lassen sich als globale Tasten belegen (einmal „Einrichten“ klicken).

## Linux 1.3.1 – 2026-12-29

Nur die Linux-Fassung (Testfassung, noch nicht veröffentlicht; Version in `src/Spruce.Linux/Spruce.Linux.csproj`).

### Neu
- **Editor** mit allen Werkzeugen, Bildeffekten, Raster, Pipette und „Farbe vom Bildschirm aufnehmen“;
  `Strg+Druck` nimmt auf und öffnet ihn.
- „Speichern unter“ im Aufklapper neben „Speichern“, auch mit `Strg+Umschalt+S`.
- Das Raster rastet auch beim Verschieben und Größe ändern ein.

## 1.3.0 – 2026-12-25

Erste Version unter der GPL-3.0.

### Neu
- **Info-Fenster:** Rechtsklick auf das Symbol → „Info“ zeigt Programmname, Version, Autor, Lizenz und die Adresse des
  Quellcodes.
- Die Dateieigenschaften von `Spruce.exe` nennen jetzt Autor und Copyright.

### Lizenz
- Spruce ist jetzt **Open Source** unter der **GNU General Public License, Version 3** (`LICENSE.txt`), mit
  Namensnennung des Ursprungs nach Abschnitt 7 b (`NOTICE.txt`). Das löst die Lizenz „Frei für private Nutzung“ ab.
- Zusatzerlaubnis nach Abschnitt 7 der GPL für die Weitergabe zusammen mit der .NET-Laufzeit (`NOTICE.txt`).
- Die Liste der gebündelten Komponenten steht jetzt in `NOTICE.txt`; das Download-ZIP enthält diese Datei zusätzlich.
- `THIRD-PARTY-NOTICES.txt` enthält jetzt auch den Lizenzhinweis zu Wuffs.

### Dokumentation
- `KI-Anleitung.md` als Einstieg für neue Mitwirkende, Mensch oder KI.

## 1.2.2 – 2026-12-03

### Behoben
- Im Explorer gelöschte oder umbenannte Bilder ließen Original und Annotationen für immer im versteckten Ordner `.spruce`
  liegen. Beim Öffnen und Wechseln des Arbeitsbereichs wandern sie jetzt in den Papierkorb (Eintrag in `spruce.log`).
- Eine neue Aufnahme konnte die liegengebliebenen Annotationen eines gleichnamigen, im Explorer gelöschten Bildes
  übernehmen; ein Name gilt jetzt als belegt, sobald irgendeine Datei der Aufnahme existiert.

## 1.2.1 – 2026-12-02

### Lizenz und Auslieferung
- Spruce steht unter der Lizenz **„Frei für private Nutzung“** (`LICENSE.txt`).
- Das Download-Paket ist jetzt ein ZIP mit `Spruce.exe`, `LICENSE.txt` und `THIRD-PARTY-NOTICES.txt` (die
  Lizenztexte der gebündelten .NET-Laufzeit und von SkiaSharp samt der darin enthaltenen Bibliotheken).
  `build/publish.ps1` erzeugt es als `dist/Spruce_v.<Version>.zip`.
- Am Programm selbst hat sich nichts geändert.

### Dokumentation
- Produktseite unter `Website/`: Kurzbeschreibung, Anleitung in 13 Kapiteln, Screenshots; statisch, ohne
  JavaScript und ohne Abhängigkeiten aus dem Netz.
- Diese Datei; Versionsnummer in der csproj nachgezogen.

## 1.2.0 – 2026-11-20

### Neu
- **Duplizieren in der Sammlung (Strg+D):** eigenständige Kopie mit Bild, Original und Annotationen als `…_2`
  direkt neben dem Original; auch über Kontextmenü und Werkzeugleiste. Halbe Kopien werden bei Fehlern entfernt.
- **Zeichenhilfen im Editor:**
  - Strg beim Ziehen von Pfeil, Linie und Polygon-Kante legt die Linie exakt waagerecht oder senkrecht
    (gewinnt vor Umschalt = 15-Grad-Schritte).
  - Raster über dem Bild (Strg+R, Knopf „Raster" mit Klappfeld), in Bildpixeln, nie Teil des Bildes.
  - „Am Raster einrasten" (Vorgabe aus) für Zeichenwerkzeuge und Polygon-Ecken; Alt setzt es aus.

### Behoben
- Raster: Ansicht wird beim Schließen des Editors gelöst, Linien liegen auch bei 125 %/150 % auf ganzen
  Gerätepixeln, Freihand und Hervorhebung rasten nie ein, kein Trenner am Zeilenanfang der Leiste.

## 1.1.0 – 2026-11-16

### Neu
- Ein Linksklick aufs Symbol im Infobereich öffnet die Sammlung **in der Ecke beim Infobereich** (folgt der Lage
  der Taskleiste, Größe wie zuletzt); ein zweiter Klick schließt sie wieder.
- Der Editor **merkt sich die zuletzt benutzten Einstellungen jedes Werkzeugs dauerhaft** (Farbe, Ecken, Füllung,
  Strichart, Schatten, Pfeilenden, Schrift, Schrittgröße …) in `SpruceData/tool-defaults.json`.

### Behoben
- Werkzeuge ließen sich nicht per Mausklick wählen.
- `build/publish.ps1` löschte beim Neubau den ganzen `publish`-Ordner samt `SpruceData` daneben.

## 1.0.0 – 2026-11-13

Erste vollständige Fassung.

### Aufnahme
- Zwei Abläufe auf eigenen Hotkeys: Bereich aufnehmen, speichern und in die Zwischenablage legen (`Druck`), oder
  danach den Editor öffnen (`Strg+Druck`); dazu aktives Fenster (`Alt+Druck`) und ganzer Bildschirm
  (`Umschalt+Druck`). Ist `Druck` von Windows belegt, weicht Spruce still auf `Strg+Umschalt+S`/`D` aus.
- Überlagerung mit eingefrorenem Bildschirm, Lupe und Fenstererkennung; mehrere Monitore.
- Zwischenablage mit PNG, DIBV5, DIB und Dateiverweis (zum Einfügen in Word).

### Editor
- Werkzeuge: Pfeil, Linie, Rechteck, Ellipse, Freihand, Polygon (P), Text (auch mit Rahmen), Sprechblase,
  nummerierte Schritte (Reihenfolge änderbar), Hervorhebung, Unkenntlich machen, Störer, Lupe.
- Auswahl, Rückgängig/Wiederholen, Ebenen-Befehle, Eigenschaftenleiste, Pipette.
- Zuschnitt (verschiebt die Annotationen mit), bildweite Effekte, „Speichern unter" (F12).
- Zoom in Gerätepixeln, Kindfenster mit Mausrad.

### Sammlung und Ablage
- Arbeitsbereiche mit Vorschaubildern, Raster mit Größenregler.
- Annotationen bleiben als Objekte im JSON (Format v1), das Original bleibt unberührt; PNG-Export mit 96 dpi.
- Alles portabel unter `SpruceData/` neben der EXE; Löschen über den Papierkorb, atomares Schreiben,
  Umbenennen und Löschen.

### Anwendung
- Symbol im Infobereich, Einzelinstanz (ein zweiter Start öffnet die Sammlung), eigener stiller Hinweis
  statt Tray-Ballon, Protokoll mit Rotation.
- Einstellungsfenster (Aufnahme, Arbeitsbereiche, Darstellung, System), Hotkeys, Autostart.
- Anwendungssymbol (Kamera in Tannengrün), portable Einzeldatei-EXE über `build/publish.ps1`.
- Projekthandbuch: `ARCHITECTURE.md`, `CLAUDE.md`, `README.md`, `docs/ERWEITERN.md`.
