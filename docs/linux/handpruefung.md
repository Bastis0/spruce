# Handprüfliste Linux, Phase 4 (Arbeitsbereich, Einstellungen, Info), Version 1.4.2

Vorher das alte Spruce über „Beenden“ schließen, AppImage starten, im Info-Fenster die Version 1.4.2 prüfen.

## Tasten ändern (1.4.4)
- [x] Einstellungen → „Einrichten“ bei schon eingerichteten Tasten: das Fenster des Systems für die Tasten öffnet sich
      (vorne, nicht hinter anderen Fenstern).
- [x] Dort eine Taste ändern, zurück zu Spruce: die Liste zeigt sie, die neue Taste wirkt.
- [x] Menü am Symbol → „Globale Tasten einrichten“: dasselbe Fenster. (nur bis 1.5.2)

## Aufnahme direkt über KWin (1.4.3)
Vorher das alte Spruce über „Beenden“ schließen.

- [x] `Druck` mit allen Monitoren: Die Abdunkelung kommt nach höchstens etwa einer Sekunde.
- [x] Jeder Monitor zeigt sein eigenes Bild, Farben richtig (Rot ist rot, Blau ist blau), scharf wie bisher.
- [x] Ein offenes Spruce-Fenster (Arbeitsbereich oder Editor) ist mit auf der Aufnahme.
- [o] Bereich über zwei Monitore aufnehmen und in Writer einfügen: Inhalt stimmt.
      Über 2 Monitore kann ich kein Fenster ziehen. Ist aber ok so
- [x] „Farbe vom Bildschirm aufnehmen“ liefert die richtige Farbe.
- [x] In `SpruceData/spruce.log` steht nicht „weiter über das Portal“.

## Arbeitsbereich
- [x] Linksklick aufs Symbol öffnet ihn, ein zweiter Klick schließt ihn wieder. Eine neue Aufnahme erscheint sofort.
- [x] Vorschauen ziehen: in Writer und in den Dateimanager (auch mehrere markierte).
- [x] Rechtsklick-Menü und die Aufklapper öffnen sich am richtigen Platz. „Im Dateimanager zeigen“ markiert die Datei.
- [x] „Neue Aufnahme“: das Fenster ist nicht im Bild. Nach einer Aufnahme bleibt es zu, nach `Esc` kommt es wieder.
- [x] `Entf`, dann `Enter` (bricht ab): Pfeiltasten und `Entf` wirken ohne Klick weiter.
- [x] Spruce beenden, den aktiven Arbeitsbereich im Dateimanager umbenennen, starten: „Standard“ ist aktiv.
- [x] Nach dem Ab- und Anmelden (mit Autostart) wirken die globalen Tasten.
- [x] Löschen (`Entf`): Rückfrage im Fenster, danach liegt das Bild im Papierkorb von Dolphin. Alle drei Dateien
      (PNG, `.src.png`, `.json`) wiederherstellen: es ist wieder da und noch bearbeitbar.
      Es wird nur die PNG gelöscht
      Nachgeprüft: `.src.png` und `.json` gibt es erst, wenn ein Bild im Editor gespeichert wurde. Eine unbearbeitete
- [x] Ein im Editor gespeichertes Bild löschen, im Papierkorb alle drei wiederherstellen: es ist noch bearbeitbar.
- [x] Ein im Editor offenes Bild lässt sich weder umbenennen noch löschen.
- [x] Ein Bilder-Paar von Windows (PNG, `.spruce\<Name>.src.png`, `.spruce\<Name>.json`) in denselben Arbeitsbereich
      kopieren: es erscheint, Doppelklick öffnet es mit allen Beschriftungen. Umgekehrt ein Linux-Paar unter Windows.

## Einstellungen
- [x] „Entfernen“ und danach wieder „Einrichten“: die Liste zeigt jeweils, was das System vergeben hat.
- [x] In den Systemeinstellungen bei Spruce eine Taste für „Arbeitsbereich öffnen“ und „Farbe aufnehmen“ vergeben: beide wirken.
- [x] Danach zurück zu Spruce (Fenster anklicken): die Liste zeigt die neuen Tasten.
- [x] Autostart ankreuzen, ab- und anmelden: Spruce läuft. Haken entfernen: läuft nicht mehr.
- [x] Autostart an, AppImage umbenennen, einmal von Hand starten, neu anmelden: Spruce läuft.
- [x] Pipette im Farbaufklapper der Darstellung: Farbe vom Bildschirm landet in den Einstellungen.
- [X] Arbeitsbereich anlegen und aktivieren: neue Aufnahmen landen dort, das offene Fenster wechselt mit.

# Handprüfliste Linux, Phase 3 (Editor)

Vorher: ein noch laufendes älteres Spruce über das Menü „Beenden“ schließen (sonst meldet sich nur die alte Fassung).
AppImage in einen leeren Ordner legen, starten, in den Einstellungen „Einrichten“ (auch wenn sie schon einmal
eingerichtet waren: erst dabei kommt `Strg+Druck` dazu).

## Fenster und Ablauf
- [x] `Strg+Druck` und Menü „Aufnahme mit Editor“: Überlagerung, ziehen, der Editor kommt nach vorn und hat den Fokus.
- [x] Jeder Knopf zeigt beim Überfahren seinen Namen; Menü „Bild“ und die Aufklapper (Farbe, Raster) öffnen sich am Knopf.
- [x] Fenster schmal ziehen: die Werkzeugleiste bricht um, nichts verschwindet.
      Ich kann es kleinziehen, bis Kopieren / Speichern. Beim größer machen kommen die Icons aus der 2. Zeile (Zuschneiden, etc.) hinter Kopieren / Speichern. 
- [x] Ungespeichert schließen (✕): Rückfrage „Speichern/Verwerfen“ im Fenster. Ebenso bei „Beenden“ im Menü.
- [o] „Speichern unter“ (`F12`): Dateidialog des Systems, Datei liegt danach dort.
      F12 geht nicht, da hier Yakuake drauf hört.
      Speicherbutton scheint zu funktionieren, unten steht als Status "Gespeichert"
      
## Werkzeuge (jedes einmal zeichnen, verschieben, ändern, `Strg+Z`)
- [x] Auswählen, Pfeil, Linie, Rechteck, Ellipse, Freihand, Polygon (mehrere Klicks, Doppelklick schließt ab).
- [x] Nummerierte Schritte (Nummern rücken beim Löschen nach), Text, Sprechblase: tippen, Umlaute, Zeilenumbruch,
      Klick daneben übernimmt, `Esc` beendet.
- [x] Hervorheben, Unkenntlich machen, Schwärzen, Lupe.
- [x] Zuschneiden (Rahmen ziehen, `Eingabe`, `Esc`), Raster mit Einrasten (`Alt` setzt aus), Zoom (`Strg`+Mausrad),
      Verschieben mit Leertaste.
      Einrasten funktioniert nicht. 
- [x] Bildeffekte (`G`): Vorschau folgt, Wasserzeichen-Text, Breite ändern, Drehen, Zurücksetzen.
      Man sieht es nur in der kleinen Ansicht, nicht im großen Bild
- [x] Farbe aus dem Bild (`I`) und „Farbe vom Bildschirm aufnehmen …“ (Menü „Bild“ und Infobereich): der Wert liegt
      in der Zwischenablage, ein Hinweis nennt ihn.

## Große Aufnahme und Aufklapper
- [x] Ganzen Schreibtisch (alle Monitore) aufnehmen, im Editor ein Objekt ziehen: es folgt flüssig; nach dem
      Loslassen darf das Bild kurz brauchen.
- [x] Liste oder Aufklapper öffnen, `Esc`: nur er schließt, der Editor bleibt. Pfeiltasten verschieben dabei nichts.
- [x] „Speichern unter“ (Menü „Bild“) mit einem Namen ohne Endung, den es schon als `.png` gibt: nichts wird
      überschrieben.
      Den Punkt besser mit dem Punkt Speichern zusammen fassen. Im Standard Speichern mit Pulldown Menü, so das man bei Speichern noch Speichern unter auswählen kann
      
## Nachbesserungen
- [x] `Strg+Umschalt+S` öffnet „Speichern unter“.
- [x] Mit „Am Raster einrasten“: verschieben und an einer Ecke ziehen rastet ein; `Alt` setzt aus.
- [x] „▾“ neben „Speichern“ öffnet „Speichern unter …“; unter „Bild“ steht der Eintrag nicht mehr.

## Ergebnis
- [x] „✓ Übernehmen“ (`Strg+Eingabe`), dann `Strg+V` in Writer: das fertige Bild mit allen Beschriftungen.
- [x] `Strg+C` im Editor, in Writer einfügen.
- [x] Unter `SpruceData/Workspaces/Standard/` liegt das PNG, im **versteckten** Unterordner `.spruce/` liegen `.src.png`
      und `.json`; das Original ist ohne Beschriftungen.
- [x] Ein Bilder-Paar von Windows (PNG, `.src.png`, `.json`) in denselben Arbeitsbereich kopieren. Öffnen geht hier
      erst mit dem Arbeitsbereich-Fenster (Phase 4) und ist deshalb noch nicht prüfbar.

# Handprüfliste Linux, Phase 2

Prüft, was ohne Maus, Tastatur und Augen nicht geht. AppImage in einen leeren Ordner legen und von dort starten.
Fehler stehen in `SpruceData/spruce.log` neben dem AppImage.

## Ohne globale Tasten
- [x] Start: Kamera-Symbol im Infobereich, sonst nichts auf dem Bildschirm.
- [x] Linksklick aufs Symbol: Überlagerung. Bereich ziehen: Hinweis „Aufnahme kopiert“, `Strg+V` in Writer fügt ihn ein.
- [x] Lupe ist scharf genug und lesbar; Maße stimmen.
- [x] In der Überlagerung: `Esc` und Rechtsklick brechen ab; `Eingabe` und ein Klick ohne Ziehen nehmen den Monitor.
- [x] Pfeiltasten bewegen das Fadenkreuz (`Umschalt` = 10 Punkte); Loslassen der Maus behält die Stelle.
- [x] Menü: „Ganzer Bildschirm“, „Letzter Bereich“, „Verzögerte Aufnahme“ (Countdown am Symbol). Das Menü ist nicht im Bild.
- [x] Zwei Aufnahmen kurz nacheinander: Der Hinweis der ersten ist nicht im zweiten Bild.
- [x] Während der Überlagerung mit `Alt+Tab` wechseln: Sie schließt sich.
- [x] AppImage ein zweites Mal starten: Überlagerung, kein zweites Symbol.
- [x] „Beenden“ im Menü: kein Symbol, keine Prozesse mehr.

## Globale Tasten
- [x] „Globale Tasten einrichten“: Rückfragen des Systems nur jetzt; Hinweis „Globale Tasten eingerichtet“.
- [x] `Druck`: Überlagerung, ziehen, `Strg+V` in Writer. `Esc` wirkt sofort.
- [x] Beenden, neu starten: **keine** Rückfrage, die Taste wirkt weiter.
- [x] AppImage in einen anderen Ordner verschieben, starten, Taste prüfen.
- [x] „Globale Tasten entfernen“: Taste wirkt nicht mehr, Hinweis „Globale Tasten entfernt“. Danach öffnet sich das Menü beim ersten Rechtsklick.

## Drei Monitore (falls angeschlossen)
- [x] Jeder Monitor zeigt seinen eigenen Inhalt, scharf und an der richtigen Stelle.
- [x] Ausschnitt auf jedem Monitor trifft genau; `Esc` wirkt auf dem Monitor unter der Maus.

## Ab 1.5.0: Handbuch und neues Startprogramm

- [ ] Das AppImage startet per Doppelklick, `SpruceData/` liegt neben der Datei.
- [ ] Aufnahme und globale Tasten wirken wie bisher.
- [ ] „Spruce beim Anmelden starten“: nach Ab- und Anmelden läuft Spruce.
- [ ] Menü am Symbol, „Handbuch“: Das Fenster öffnet sich; ein zweiter Klick holt dasselbe nach vorn.
- [ ] Info-Fenster, Knopf „Handbuch“: dasselbe Fenster.
- [ ] Kapitel anklicken, mit Pfeiltasten wechseln, rollen, Text markieren und mit Strg+C kopieren. Esc schließt.
- [ ] Lesbar auch auf dem Monitor mit Skalierung (Laptop).

## Zweite Distribution: Fedora Workstation (GNOME, Wayland)

In einer virtuellen Maschine (virt-manager) mit Fedora Workstation. Das AppImage in einen eigenen Ordner kopieren und
ausführbar machen. Bei jedem Punkt notieren, was geschieht, auch wenn es nicht geht.

- [ ] Start per Doppelklick und im Terminal (`./Spruce_v.1.6.1-x86_64.AppImage`); Meldungen im Terminal notieren.
      Fragt das System nach FUSE, mit `--appimage-extract-and-run` starten.
- [ ] Symbol: GNOME zeigt es nur mit der Erweiterung „AppIndicator“. Ohne und, wenn möglich, mit Erweiterung ansehen.
- [ ] Aufnahme über einen zweiten Start und, bei beendetem Spruce, mit `--capture`: Fragt GNOME um Erlaubnis?
      Kommt die Abdunkelung, passt der Ausschnitt?
- [ ] Einfügen (Strg+V) in LibreOffice oder ein anderes Programm.
- [ ] Editor: aus dem Arbeitsbereich öffnen, Pfeil und Text setzen, speichern, „Speichern unter“.
- [ ] Globale Tasten einrichten und auslösen.
- [ ] Schriften und Fenstergrößen in Editor, Einstellungen und Handbuch.
- [ ] Beenden (ohne Symbol über die Systemüberwachung).
- [ ] `SpruceData/spruce.log` mitgeben.

Was auf GNOME geht und was nicht, kommt danach in die Anleitung. Fehler werden eigene Aufgaben mit neuer Version.

## Ab 1.6.0: Tasten in den Einstellungen und Schärfe

- [ ] Einstellungen, „Aufnahme“: Feld anklicken, neue Kombination drücken (z. B. Strg+Umschalt+F9 für „Ganzer
      Bildschirm“). Sie wirkt sofort.
- [ ] Spruce beenden und neu starten: Die geänderte Taste gilt weiter.
- [ ] Eine Taste mit Entf entfernen, neu starten: Sie bleibt entfernt.
- [ ] Feld anklicken und Druck drücken: Es startet **keine** Aufnahme, sondern die Meldung, wem Druck gehört
      (außer im Feld „Bereich aufnehmen“).
- [ ] Eine Taste eines anderen Programms versuchen: Sie wird ihm nicht weggenommen.
- [ ] Strg+Alt+Umschalt+Z ins Feld, dann Strg+Alt+Umschalt+Y: Es steht jeweils der gedrückte Buchstabe da. Die Taste
      danach mit Entf entfernen.
- [ ] Alt+Druck ins Feld: Wird sie angenommen?
- [ ] Das Menü am Symbol hat keine Einträge zu den Tasten mehr.
- [ ] Auf jedem der drei Monitore einen Ausschnitt aufnehmen und bei 200 % ansehen: auf allen scharf. Die Bilder der
      beiden 100-%-Monitore haben jetzt weniger Bildpunkte als vorher.
- [ ] Ausschnitt an den Rändern eines Monitors: Er sitzt nicht um Pixel verschoben.
- [ ] „Ganzer Bildschirm“ und „Letzter Bereich“ wie bisher.
