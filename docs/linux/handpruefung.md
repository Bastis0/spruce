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
- [x] `Strg+Umschalt+S`: Überlagerung, ziehen, `Strg+V` in Writer. `Esc` wirkt sofort.
- [x] Beenden, neu starten: **keine** Rückfrage, die Taste wirkt weiter.
- [x] AppImage in einen anderen Ordner verschieben, starten, Taste prüfen.
- [x] „Globale Tasten entfernen“: Taste wirkt nicht mehr, Hinweis „Globale Tasten entfernt“. Danach öffnet sich das Menü beim ersten Rechtsklick.

## Drei Monitore (falls angeschlossen)
- [ ] Jeder Monitor zeigt seinen eigenen Inhalt, scharf und an der richtigen Stelle.
- [ ] Ausschnitt auf jedem Monitor trifft genau; `Esc` wirkt auf dem Monitor unter der Maus.
