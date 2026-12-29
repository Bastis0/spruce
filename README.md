# Spruce

**Portables Screenshot-Werkzeug für Windows und Linux, gemacht für Anleitungen.** Bereich aufnehmen, mit Pfeilen, nummerierten
Schritten und Kästen versehen, mit `Strg+V` in Word einfügen.

![Der Editor mit Pfeilen, nummerierten Schritten, Kästen und Sprechblase](docs/preview/editor.png)

- **Eine einzige EXE**, keine Installation; alle Daten liegen im Ordner daneben.
- **Kein Netzwerk, keine Telemetrie, keine Update-Prüfung.**
- **Nichts erscheint ungefragt mitten auf dem Bildschirm.** Kein Meldungsfenster, kein Popup.
- **Bilder bleiben bearbeitbar:** Pfeile und Nummern werden als Objekte neben dem Bild gespeichert und lassen sich auch
  Wochen später noch verschieben. Löscht man Schritt 2, rücken die übrigen Nummern nach.
- **Open Source** unter der GPL-3.0. Verändern und Erweitern ist ausdrücklich erwünscht.

Oberfläche und Dokumentation sind deutsch, die Bezeichner im Code englisch. Der Name spielt auf die Fichte an (und auf
„to spruce up“).

| Arbeitsbereich mit allen Aufnahmen | Bildeffekte |
|---|---|
| ![Arbeitsbereich mit Vorschaubildern](docs/preview/arbeitsbereich.png) | ![Editor mit Seitenleiste für Bildeffekte](docs/preview/editor-bildeffekte.png) |

## Warum es Spruce gibt

Wer täglich technische Anleitungen schreibt, macht immer dasselbe: Ausschnitt aufnehmen, markieren, wo geklickt wird,
in Word einfügen. Spruce macht genau das schnell und lässt den Rest weg: keine Videoaufnahme, keine generative KI,
keine Cloud. Der Code soll klein genug bleiben, dass ein Mensch oder eine KI ihn verstehen und erweitern kann.

## Selbst bauen

**Pop!_OS wird aktuell nicht unterstützt:** Spruce startet dort, kann aber keine Bildschirmaufnahme auslösen.

**Linux:** Eine Fassung als AppImage (`src/Spruce.Linux`) kann aufnehmen, im Editor beschriften und Arbeitsbereiche
verwalten. Geprüft ist sie nur unter KDE Plasma mit Wayland, Download: [Release „Spruce für Linux 1.6.2“](https://github.com/Bastis0/spruce/releases/tag/linux-v1.6.2).
Handbuch: [`docs/linux/anleitung.md`](docs/linux/anleitung.md). Bauen: `bash build/appimage.sh`.

Voraussetzung: Windows 10/11, [.NET-10-SDK](https://dotnet.microsoft.com/download/dotnet/10.0) und für das Paket
PowerShell 7 (`pwsh`). Im Repository-Stamm:

```
dotnet build Spruce.slnx      # bauen (0 Warnungen)
dotnet test Spruce.slnx       # Tests
pwsh build/publish.ps1        # publish/Spruce.exe und dist/Spruce_v.<Version>.zip
```

Die fertige `Spruce.exe` braucht auf dem Zielrechner keine .NET-Installation.

Meldet `publish.ps1` „License files are out of date“, ist das kein Baufehler: `publish/Spruce.exe` ist dann fertig, nur das
ZIP fehlt. Ihr SDK bringt eine neuere .NET-Laufzeit mit, als die Lizenzdateien nennen. Abhilfe:
[`docs/RELEASE.md`](docs/RELEASE.md), Schritt 2.

## Starten

1. `Spruce.exe` (aus den [Releases](https://github.com/Bastis0/spruce/releases) oder selbst gebaut) irgendwohin kopieren (Ordner, USB-Stick) und doppelklicken.
2. Es erscheint **kein Fenster**: Spruce wohnt als grünes Kamera-Symbol im Infobereich neben der Uhr
   (ggf. unter „^"). Rechtsklick öffnet das Menü, ein Linksklick den Arbeitsbereich (ein zweiter schließt ihn). Ein zweiter Start öffnet den
   Arbeitsbereich der laufenden Kopie.
3. **Alle Daten** liegen im Ordner `SpruceData/` **neben der EXE** — verschieben Sie die EXE samt Ordner, nehmen
   Sie alles mit. Beim ersten Start entpackt Windows einmalig Programmbibliotheken nach `%TEMP%\.net\Spruce\`
   (Programmcode, keine Daten).

**Kein Symbol zu sehen?** Schauen Sie zuerst unter „^" im Infobereich. Sonst ist beim Start etwas schiefgegangen:
Die Ursache steht in `SpruceData\spruce.log` neben der EXE (mit dem Editor öffnen, die letzten Zeilen lesen). Gibt es
die Datei gar nicht, darf Spruce neben der EXE nicht schreiben — dann die EXE in einen Ordner mit Schreibrechten
kopieren (Desktop, Dokumente, USB-Stick).

## Aufnehmen

| Taste | Wirkung |
|---|---|
| `Druck` | Bereich aufnehmen → speichern → Zwischenablage. **Kein Fenster.** Dann `Strg+V`. |
| `Strg+Druck` | dasselbe, **danach öffnet sich der Editor**; „Übernehmen" (`Strg+Eingabe`) speichert, kopiert, schließt |
| `Alt+Druck` | aktives Fenster aufnehmen |
| `Umschalt+Druck` | ganzer Bildschirm (Monitor unter dem Zeiger) |

In der Aufnahme: Das Fenster unter dem Zeiger wird grün umrandet, auch Teilbereiche eines Fensters (Mausrad hoch
weitet die Umrandung auf das übergeordnete Fenster und den Monitor, Mausrad runter verengt sie; Klick nimmt das
Umrandete auf). Ziehen wählt einen eigenen Bereich, `Leertaste` wechselt den Modus, `Esc` bricht ab. Eine kleine
Meldung unten rechts über dem Infobereich bestätigt „Aufnahme kopiert". Letzter Bereich, verzögerte Aufnahme,
Farbaufnahme und „Arbeitsbereich öffnen" sind ab Werk unbelegt.

**Wenn die Druck-Taste von Windows belegt ist** (unter Windows 11 reserviert sie das Snipping Tool), weicht Spruce
**still** aus: `Druck` wird zu `Strg+Umschalt+S`, `Strg+Druck` zu `Strg+Umschalt+D` — ohne Hinweis. Dasselbe passiert,
wenn ein anderes Programm die Taste hält. `Alt+Druck` und `Umschalt+Druck` haben keinen Ersatz und bleiben dann
unbelegt. **Welche Kombination wirklich gilt**, steht in den Einstellungen („Aufnahme" → Tastenkombinationen) neben
dem Feld. Dort lässt sich auch „Druck-Taste für Spruce übernehmen" ankreuzen (Seite „System"); das legt den
Windows-Schalter um, Windows braucht danach unter Umständen eine Ab- und Anmeldung.

**Version und Lizenz** zeigt Rechtsklick auf das Symbol → „Info“.

## Tasten ändern

Einstellungen (Rechtsklick auf das Symbol → „Einstellungen …") → **Aufnahme** → Feld anklicken → gewünschte
Kombination drücken. Das gilt sofort. `Esc` bricht ab, `Entf` löscht die Belegung; ist die Kombination schon vergeben,
steht das am Feld.

## Wo liegen die Bilder?

In `SpruceData\Workspaces\Standard\` neben der EXE, ein PNG je Aufnahme (Name = Datum und Uhrzeit, z. B.
`2026-11-13_14h22_31.png`). Der Arbeitsbereich (Linksklick auf das Symbol öffnet ihn gleich dort in der Ecke, ein zweiter Linksklick schließt ihn) zeigt sie als Raster mit Suche; Rechtsklick auf ein Bild → „Duplizieren“ (Strg+D) legt eine eigenständige Kopie daneben, etwa für eine zweite Variante; Bild
anklicken und `Strg+C` kopiert, Ziehen nach Word fügt es ein, „Im Explorer zeigen" öffnet den Ordner. **Löschen
verschiebt in den Windows-Papierkorb** (auf Laufwerken ohne Papierkorb endgültig, nach der Rückfrage). Bearbeitete Bilder
bleiben dauerhaft änderbar: Doppelklick öffnet sie im Editor, die einzelnen Pfeile und Nummern liegen als Objekte
daneben (`SpruceData\Workspaces\Standard\.spruce\`, versteckt). Löschen oder Umbenennen Sie ein Bild im Explorer statt in
Spruce, legt Spruce beim nächsten Öffnen des Arbeitsbereichs dessen liegengebliebene Bearbeitungsdaten in den Papierkorb —
umbenennen also besser in Spruce (`F2`).

## Was drin ist

Pfeile, Linien, Rechtecke, Ellipsen, Freihand, Polygone, nummerierte Schritte (rücken beim Löschen nach, lassen sich
umordnen), Text mit Rahmen, Sprechblasen, Hervorhebung, Unkenntlich machen, Störer, Lupe, Zuschnitt, Bildeffekte
(Rahmen, Schatten, Ecken, Wasserzeichen …), Pipette, „Speichern unter" (`F12`). Beim Zeichnen helfen `Umschalt` (Pfeil/Linie/Polygon-Kante auf 15° einrasten), `Strg`
(exakt waagerecht oder senkrecht) und ein einblendbares Raster (Knopf „Raster", `Strg+R`; auf Wunsch rasten die Zeichenwerkzeuge daran
ein, `Alt` setzt das kurz aus) — das Raster erscheint nie im gespeicherten Bild.

## Website

`Website/` enthält eine Produktseite mit vollständiger [Anleitung](Website/anleitung.html) aller Funktionen: reine
statische Dateien ohne Abhängigkeiten aus dem Netz. Örtlich ansehen:

```
python -m http.server 8777 --directory Website     # dann http://localhost:8777
```

## Mitmachen und weiterentwickeln

| Datei | Wofür |
|---|---|
| **[`KI-Anleitung.md`](KI-Anleitung.md)** | **Hier anfangen**, ob Mensch oder KI: Einrichten, Überblick, Regeln, erste Änderung |
| [`docs/ERWEITERN.md`](docs/ERWEITERN.md) | Rezepte: neues Werkzeug, Effekt, Hotkey, Einstellung |
| [`ARCHITECTURE.md`](ARCHITECTURE.md) | Projekthandbuch: Aufbau, Datenformat, Entscheidungen, Handprüfliste |
| [`CLAUDE.md`](CLAUDE.md) | knappe Arbeitsanweisung für KI-Agenten |
| [`docs/RELEASE.md`](docs/RELEASE.md) | eine neue Version ausliefern |
| [`CHANGELOG.md`](CHANGELOG.md) | was sich je Version geändert hat |

## Entstehung

Spruce wurde mit Unterstützung von KI (Claude von Anthropic) entwickelt. Idee, Anforderungen und Entscheidungen stammen
von Bastian Mertinkat, der Code entstand überwiegend mit der KI. Automatische Tests sichern die Logik ab; was nur ein
Mensch prüfen kann, steht in der [Handprüfliste](ARCHITECTURE.md#12-handprüfliste).

## Lizenz

© 2026 Bastian Mertinkat ([mertinkat.de](https://mertinkat.de)). Spruce steht unter der
**GNU General Public License, Version 3** ([`LICENSE.txt`](LICENSE.txt)). Kurz und ohne rechtliche Verbindlichkeit:

- Sie dürfen Spruce nutzen, auch beruflich, verändern, erweitern und weitergeben.
- Geben Sie eine veränderte Fassung weiter, muss ihr Quellcode ebenfalls unter der GPL-3.0 verfügbar sein.
- Der Ursprung muss genannt bleiben: „Beruht auf Spruce von Bastian Mertinkat (mertinkat.de)“
  ([`NOTICE.txt`](NOTICE.txt)).
- Die Weitergabe zusammen mit der .NET-Laufzeit von Microsoft ist ausdrücklich erlaubt (Zusatzerlaubnis in `NOTICE.txt`).
- Dienstleistungen rund um Spruce, etwa Einrichtung, Schulung oder Anpassung, dürfen Geld kosten.

Bitte verkaufen Sie das Programm selbst nicht. Das ist ein Wunsch des Autors, keine Lizenzbedingung.

Die gebündelten Komponenten (.NET, SkiaSharp) behalten ihre eigenen Lizenzen, siehe [`NOTICE.txt`](NOTICE.txt) und
[`THIRD-PARTY-NOTICES.txt`](THIRD-PARTY-NOTICES.txt).
