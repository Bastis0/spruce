# Spruce für Linux – Handbuch

Mit Spruce nehmen Sie Bildschirminhalte auf, beschriften sie und verwalten sie. Dieses Handbuch gilt für das AppImage.

**Geprüft ist Spruce bisher nur unter KDE Plasma mit Wayland.** Unter anderen Oberflächen (etwa GNOME), unter X11 und auf anderen Distributionen ist noch nichts ausprobiert.

**Pop!_OS wird aktuell nicht unterstützt:** Spruce startet dort, kann aber keine Bildschirmaufnahme auslösen.

## 1. Erster Start

Spruce muss nicht installiert werden.

1. Legen Sie die Datei `Spruce_v.….AppImage` in einen Ordner, in dem Sie Schreibrechte haben.
2. Machen Sie sie ausführbar: im Dateimanager unter „Eigenschaften“, oder im Terminal mit `chmod +x Spruce_v.*.AppImage`.
3. Starten Sie sie. Es öffnet sich kein Fenster. Im Infobereich erscheint das Spruce-Symbol.

Dieses Handbuch öffnen Sie im Programm über „Handbuch“ im Menü oder im Info-Fenster.

Ein Linksklick auf das Symbol öffnet den Arbeitsbereich mit Ihren Aufnahmen, ein weiterer schließt ihn. Ein Rechtsklick öffnet das Menü. Dort beenden Sie Spruce auch.

Beim ersten Start legt Spruce neben der AppImage-Datei den Ordner `SpruceData` an. Er enthält alle Aufnahmen und Einstellungen. Zum Umziehen beenden Sie Spruce und kopieren das AppImage zusammen mit `SpruceData`. Die globalen Tasten und den Start beim Anmelden richten Sie auf dem anderen Rechner neu ein.

Vor einem Update beenden Sie Spruce und starten erst dann die neue Datei. Sie muss im selben Ordner liegen, damit sie Ihre Aufnahmen findet.

### Voraussetzungen

| Was | Wozu |
|---|---|
| Linux für 64-Bit-PCs (x86_64), glibc ab 2.27 | Programm und Laufzeit |
| FUSE mit `fusermount` | Ein AppImage wird zum Start eingehängt. Ohne FUSE: mit `--appimage-extract-and-run` starten. |
| XWayland und die üblichen X11-Bibliotheken | Die Auswahl auf dem Bildschirm und die Zwischenablage laufen über X11. |
| `xdg-desktop-portal` samt dem Teil Ihrer Oberfläche | Globale Tasten und, außerhalb von KDE, die Aufnahme |
| Fontconfig und ICU | Schriften und Sprache |

## 2. Aufnehmen

Ohne Einrichtung nehmen Sie über das Menü am Symbol auf, oder indem Sie das AppImage ein zweites Mal starten. Für Tasten wählen Sie einmal in den Einstellungen auf der Seite „Aufnahme“ den Knopf „Einrichten“. Das System zeigt dabei sein eigenes Fenster und vergibt die Tasten.

| Aktion | Vorgeschlagene Taste |
|---|---|
| Bereich aufnehmen | Druck |
| Bereich aufnehmen mit Editor | Strg+Druck |
| Ganzer Bildschirm | keine |
| Letzten Bereich erneut | keine |
| Verzögerte Aufnahme | keine |
| Farbe aufnehmen | keine |
| Arbeitsbereich öffnen | keine |

Belegt ein anderes Programm eine Taste, entscheiden Sie im Fenster des Systems, welche gilt.

### Tasten ändern

Unter KDE ändern Sie die Tasten direkt in den Einstellungen: auf das Feld neben der Aktion klicken und die neue Kombination drücken. Esc bricht ab, Entf entfernt die Taste. Allein gehen Druck, Pause und F1 bis F24. Zusammen mit Strg, Alt oder der Windows-Taste gehen außerdem Buchstaben, Ziffern (ohne Umschalt), Leertaste, Einfg, Entf, Pos1, Ende und Bild auf und ab. Andere Tasten gehen hier nicht. Alt+Druck ist unter Linux eine Systemtaste (S-Abf) und lässt sich nicht belegen.

Eine Taste, die schon vergeben ist, nimmt Spruce niemandem weg, sondern nennt das Programm. Kommt beim Drücken nichts an, gehört die Kombination einem anderen Programm; das ändern Sie in den Systemeinstellungen unter „Kurzbefehle“.

Unter anderen Oberflächen öffnet „Einrichten“ zum Ändern das Fenster des Systems.

### Den Bereich auswählen

Sobald die Aufnahme startet, wird das Bild auf allen Monitoren eingefroren und abgedunkelt.

| Bedienung | Wirkung |
|---|---|
| Ziehen mit gedrückter Maustaste | Wählt den Bereich aus. |
| Pfeiltasten | Bewegen das Fadenkreuz um ein Pixel, mit Umschalt um zehn. |
| Klick ohne Ziehen, oder Eingabe | Nimmt den ganzen Monitor unter dem Fadenkreuz auf. |
| Eingabe bei gedrückter Maustaste | Übernimmt den markierten Bereich. |
| Esc, Rechtsklick oder Wechsel in ein anderes Programm | Bricht ab. |

Die Aufnahme wird gespeichert und in die Zwischenablage gelegt, mit Strg+V fügen Sie sie ein. Ein Ausschnitt bleibt auf dem Monitor, auf dem Sie beginnen. Unter KDE hat er dessen echte Bildpunkte. Nur beim ganzen Bildschirm gilt für alle Monitore die größte Skalierung; die kleiner skalierten erscheinen dann etwas weicher. Ein Hinweis meldet „Aufnahme kopiert“. Fenster werden nicht einzeln erkannt, und „Ganzer Bildschirm“ nimmt immer alle Monitore auf. Unter KDE ist der Mauszeiger mit auf dem Bild.

### Weitere Aufnahmearten

- **Letzter Bereich:** nimmt denselben Ausschnitt noch einmal auf.
- **Verzögerte Aufnahme:** wartet zuerst, damit Sie etwa ein Menü öffnen können. Die Wartezeit stellen Sie in den Einstellungen ein (bis 30 Sekunden).
- **Farbe vom Bildschirm aufnehmen:** kopiert den Farbwert eines Punkts, zum Beispiel `#1F5C3A`.

## 3. Der Editor

Den Editor öffnen Sie mit „Aufnahme mit Editor“ oder durch einen Doppelklick auf ein Bild im Arbeitsbereich.

- **Obere Leiste:** Werkzeuge, Rückgängig, Wiederherstellen, „Kopieren“, „Speichern“, „Übernehmen“, dazu Zuschnitt, Bildeffekte, Pipette, Raster und das Menü „Bild“.
- **Eigenschaftenleiste:** Einstellungen des ausgewählten Objekts. Ist nichts ausgewählt, gelten sie für das nächste Objekt. Spruce merkt sie sich für jedes Werkzeug.
- **Statusleiste:** Bildgröße, Zoom und bei Bedarf „nicht gespeichert“.

| Schaltfläche | Taste | Wirkung |
|---|---|---|
| Übernehmen | Strg+Eingabe | Speichert, legt das Bild in die Zwischenablage und schließt den Editor. |
| Speichern | Strg+S | Speichert, der Editor bleibt offen. |
| Kopieren | Strg+C | Legt das Bild in die Zwischenablage und speichert dabei ungespeicherte Änderungen. |
| Speichern unter (Pfeil neben „Speichern“) | F12 oder Strg+Umschalt+S | Speichert das fertige Bild als PNG oder JPEG an einen Ort Ihrer Wahl. |

Alle Objekte bleiben nach dem Speichern einzeln änderbar.

## 4. Die Werkzeuge

Sie wählen ein Werkzeug in der oberen Leiste oder mit seinem Buchstaben (ohne Strg).

| Taste | Werkzeug | Verwendung |
|---|---|---|
| V | Auswahl | Objekte auswählen, verschieben, drehen, in der Größe ändern |
| A | Pfeil | Auf eine Stelle zeigen; Spitzen, Stärke und Krümmung einstellbar |
| L | Linie | Gerade Linie |
| R | Rechteck | Bereich einrahmen |
| E | Ellipse | Bereich rund einrahmen |
| F | Freihand | Frei zeichnen |
| P | Polygon | Jeder Klick setzt eine Ecke; Doppelklick oder Eingabe schließt, Rücktaste nimmt die letzte Ecke zurück |
| N | Schritt | Nummerierte Kreise |
| T | Text | Text ins Bild schreiben, auf Wunsch mit Rahmen und Füllung |
| B | Sprechblase | Text mit einer Spitze auf eine Stelle |
| H | Hervorhebung | Wie ein Textmarker, anfangs gelb |
| U | Unkenntlich | Bereich verpixeln oder weichzeichnen |
| S | Störer | Bereich vollständig abdecken |
| M | Lupe | Ausschnitt vergrößert darstellen |

Mehrere Objekte wählen Sie mit gedrückter Strg- oder Umschalt-Taste oder mit einem Rahmen. Beim Schreiben beginnt Eingabe eine neue Zeile, Strg+Eingabe oder ein Klick daneben beendet, Esc verwirft.

**Vertrauliches** decken Sie mit dem Störer ab: Verpixelter Text lässt sich unter Umständen rekonstruieren. Spruce behält von jedem bearbeiteten Bild das unveränderte Original. Geben Sie deshalb nur das fertige Bild weiter, nie den Ordner `SpruceData`.

## 5. Zeichenhilfen

| Bedienung | Wirkung |
|---|---|
| Umschalt beim Zeichnen | 15-Grad-Schritte; aus Rechteck wird Quadrat, aus Ellipse Kreis |
| Strg beim Zeichnen | Pfeile, Linien und Polygonkanten genau waagerecht oder senkrecht |
| Pfeiltasten | Auswahl um ein Pixel verschieben, mit Umschalt um zehn |
| Strg+R | Raster ein- oder ausblenden |
| Alt | Setzt das Einrasten kurz aus |

Über den Pfeil neben der Rasterschaltfläche stellen Sie Abstand, Sichtbarkeit und „Am Raster einrasten“ ein. Das Raster ist nie Teil des gespeicherten Bildes.

## 6. Nummerierte Schritte

Wählen Sie „Schritt“ (N) und klicken Sie nacheinander auf die Stellen. Spruce zählt weiter. Löschen Sie einen Schritt, rücken die folgenden Nummern nach.

- **Größe:** an einem Eckgriff ziehen oder den Regler „Größe“ benutzen.
- **Beginnen bei:** Nummer des ersten Schritts, gilt für das ganze Bild.
- **Weiter mit:** setzt die Zählung ab dem ausgewählten Schritt mit einer anderen Zahl fort, zum Beispiel 1, 2, 3, dann 5. Feld leeren zählt wieder fortlaufend.
- **Reihenfolge:** im Feld „Nummer“ die neue Stelle eingeben, oder Strg+Alt+↑ und Strg+Alt+↓, oder Rechtsklick.

## 7. Zuschnitt, Bildeffekte und Pipette

**Zuschnitt** (C): Rahmen an den Griffen ziehen, mit Eingabe bestätigen, mit Esc abbrechen. Umschalt behält das Seitenverhältnis. Über „Bild“ und „Zuschnitt zurücksetzen“ ist das ganze Bild wieder da.

**Bildeffekte** (G) gelten für das ganze Bild. Sie sehen sie in der Vorschau und im fertigen Bild, nicht auf der Zeichenfläche.

| Einstellung | Wirkung |
|---|---|
| Rahmen | Einfach, mit Schatten oder zerschlissen |
| Schlagschatten, Zerschlissene Kanten, Spiegelung | Zusätzliche Wirkung am Bildrand |
| Ecken | Rundet die Ecken ab. |
| Rand | Fläche rund um das Bild |
| Wasserzeichen | Text über dem Bild |
| Größe, Drehen, Spiegeln | Wirken erst im fertigen Bild. |

**Pipette** (I): auf eine Stelle im Bild klicken; das ausgewählte Objekt oder das Werkzeug erhält diese Farbe.

## 8. Tastenkombinationen im Editor

| Taste | Wirkung |
|---|---|
| Strg+Eingabe | Übernehmen |
| Strg+S | Speichern |
| F12, Strg+Umschalt+S | Speichern unter |
| Strg+C | Kopieren |
| Strg+Z | Rückgängig |
| Strg+Y, Strg+Umschalt+Z | Wiederherstellen |
| Strg+A | Alles auswählen |
| Strg+D | Duplizieren |
| Entf | Löschen |
| Esc | Schrittweise zurück: abbrechen, zum Werkzeug „Auswahl“, Auswahl aufheben, zuletzt den Editor schließen (bei Änderungen mit Rückfrage) |
| Strg+Bild↑ und Strg+Bild↓ | Eine Ebene nach vorn oder hinten |
| Strg+Umschalt+Bild↑ und Bild↓ | Ganz nach vorn oder hinten |
| Strg+0, Strg+1 | Einpassen, Originalgröße |
| Strg++, Strg+−, Strg+Mausrad | Vergrößern, verkleinern |
| Leertaste und Ziehen | Ausschnitt verschieben |

## 9. Der Arbeitsbereich

Er zeigt alle Aufnahmen, nach Tagen gruppiert. Suchen Sie nach Name oder Datum, stellen Sie mit „Größe“ die Vorschaubilder ein. Ein Stiftsymbol kennzeichnet bearbeitete Aufnahmen. „Neue Aufnahme“ nimmt direkt von hier aus auf.

| Funktion | Bedienung |
|---|---|
| Bearbeiten | Doppelklick oder Eingabe |
| Kopieren | Strg+C |
| In ein Dokument einfügen | Bild mit der Maus hineinziehen |
| Duplizieren | Strg+D |
| Umbenennen | F2 |
| Löschen (in den Papierkorb, nach Rückfrage) | Entf |
| Im Dateimanager zeigen | Schaltfläche oder Rechtsklick |
| Suchen, neu einlesen | Strg+F, F5 |

Eine Aufnahme, die im Editor offen ist, können Sie weder umbenennen noch löschen.

## 10. Einstellungen

Menü am Symbol, „Einstellungen …“. Änderungen gelten sofort.

- **Aufnahme:** globale Tasten einrichten, ändern oder entfernen, Wartezeit der verzögerten Aufnahme.
- **Arbeitsbereiche:** anlegen und aktivieren. Umbenennen und löschen Sie bei beendetem Spruce im Dateimanager.
- **Darstellung:** Standardfarbe, Strichstärke, Vorschaugröße.
- **System:** „Spruce beim Anmelden starten“, Datenordner, Version.

## 11. Speicherort der Dateien

| Ort | Inhalt |
|---|---|
| `SpruceData/Workspaces/Standard/` | Die fertigen Bilder als PNG |
| `SpruceData/Workspaces/Standard/.spruce/` | Versteckter Ordner mit Originalen und Objekten |
| `SpruceData/settings.json` | Einstellungen |
| `SpruceData/spruce.log` | Protokoll mit Fehlermeldungen |

Benennen Sie Aufnahmen im Arbeitsbereich um, nicht im Dateimanager, sonst gehen die bearbeitbaren Objekte verloren. Die Dateien sind dieselben wie bei Spruce für Windows.

Außerhalb von `SpruceData` legt Spruce nur auf Ihren Klick etwas an: für die globalen Tasten `~/.local/share/applications/de.mertinkat.spruce.desktop`, für den Start beim Anmelden `~/.config/autostart/spruce.desktop`. „Entfernen“ und das Abschalten löschen die Einträge wieder. Während Spruce läuft, liegen außerdem im Laufzeitordner des Systems (`$XDG_RUNTIME_DIR`) eine Sperrdatei, ein Socket und kurzlebige Bilder des Bildschirms, die nur Sie lesen können und die gleich wieder gelöscht werden. Spruce nutzt kein Netzwerk.

## 12. Lizenzen ansehen

Spruce ist freie Software unter der GNU General Public License, Version 3. Die Lizenztexte liegen im AppImage. `./Spruce_v.….AppImage --appimage-extract` entpackt es in den Ordner `squashfs-root`, die Texte stehen dort unter `usr/share/doc/spruce`.

## 13. Fehlerbehebung

### Kein Symbol im Infobereich

Manche Oberflächen zeigen solche Symbole nur mit einer Erweiterung. Spruce läuft trotzdem: Ein zweiter Start löst eine Aufnahme aus. Ohne Symbol beenden Sie Spruce über die Systemüberwachung Ihrer Oberfläche. Steht in `SpruceData/spruce.log` ein Fehler, hilft er bei der Ursache.

### Der Ordner SpruceData wird nicht angelegt

Spruce darf dort nicht schreiben. Legen Sie das AppImage in einen eigenen Ordner.

### Eine Taste wirkt nicht

Sehen Sie in den Einstellungen auf der Seite „Aufnahme“ nach, welche Taste gilt. Steht dort die richtige, belegt sie vermutlich auch ein anderes Programm: Prüfen Sie in den Systemeinstellungen unter „Kurzbefehle“.

### Spruce lässt sich nicht beenden

In einem Editorfenster gibt es ungespeicherte Änderungen. Speichern oder verwerfen Sie sie.
