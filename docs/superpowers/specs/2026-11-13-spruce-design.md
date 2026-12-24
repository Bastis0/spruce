# Spruce — Design-Dokument

**Datum:** 2026-11-13
**Status:** umgesetzt (historisches Dokument; wo der Code abweicht, gilt der Code)

---

## 1. Absicht und Begründung

Spruce ist ein Screenshot-Werkzeug für Windows, mit dem technische Anleitungen
entstehen. Der Name spielt auf die Fichte an und auf „to spruce up" — Screenshots
aufhübschen.

Der Nutzer erstellt täglich viele Anleitungen. Der Arbeitsablauf ist immer derselbe:
Bildschirmausschnitt aufnehmen, mit Pfeilen, nummerierten Schritten und Kästen
versehen, damit unmissverständlich klar ist, wo geklickt werden muss und in welcher
Reihenfolge, und das Ergebnis anschließend in ein Word-Dokument übernehmen. In einem
solchen Dokument stecken oft zehn bis zwanzig solcher bearbeiteten Bilder.

Bisher wird dafür Screenpresso 2.4.1 (Learnpulse) eingesetzt. Es kann alles Nötige,
bringt aber Ballast mit, der stört: Videoaufnahme, generative KI, Cloud-Dienste, und
ein Hinweis-Popup, das mittig am oberen Bildschirmrand auftaucht und dem der Nutzer
im Alltag immer wieder ins Gehege kommt.

**Der eigentliche Grund für den Nachbau** ist nicht Unzufriedenheit mit einzelnen
Funktionen, sondern Eigentum: ein kleines, überschaubares Projekt, das der Nutzer
gemeinsam mit einer KI weiterentwickeln kann, wenn neue Anforderungen auftauchen.
Daraus folgt eine harte Architekturvorgabe, die über dem gesamten Dokument steht —
siehe Abschnitt 4.

---

## 2. Ziele, Nicht-Ziele, Anti-Ziele

### 2.1 Ziele

1. **Aufnahme in einer Zehntelsekunde.** Taste drücken, Bereich wählen, fertig. Kein
   Dateiname, keine Rückfrage, kein Dialog.
2. **Zwei gleichwertige Wege, jeder auf einem eigenen Hotkey.** Nicht eine Einstellung,
   die man umschalten muss, sondern zwei Tasten, die der Nutzer im Finger hat:

   - **Hotkey 1 — schnell:** Bereich wählen → Bild wird in der Sammlung gespeichert →
     Bild liegt in der Zwischenablage → fertig. Kein Fenster, kein Klick.
   - **Hotkey 2 — mit Nachbearbeitung:** Bereich wählen → Bild wird in der Sammlung
     gespeichert → Bild liegt in der Zwischenablage → **Editor öffnet sich sofort**.
     Nach dem Annotieren ein Klick auf **Übernehmen**: das bearbeitete Bild wird
     gespeichert, ersetzt den Inhalt der Zwischenablage, der Editor schließt sich.

   In beiden Fällen ist der nächste Handgriff derselbe: in Word wechseln und `Strg+V`
   drücken. Der Editor ist damit ein Abzweig, keine Pflichtstation.
3. **Vollwertiger Vektor-Editor** mit Pfeilen in mehreren Formen, nummerierten
   Schritten, Kästen, Ellipsen, Text, Sprechblasen, Hervorhebung, Unkenntlichmachung,
   Zuschnitt und Bildeffekten.
4. **Dauerhafte Nachbearbeitbarkeit.** Jedes jemals bearbeitete Bild lässt sich Wochen
   später wieder öffnen, eine einzelne Nummer verschieben, neu speichern. Annotationen
   bleiben Objekte, sie werden nie ins Pixelbild eingebrannt.
5. **Die Sammlung als Nachschlagewerk.** Zurückscrollen, ein altes Bild wiederfinden,
   kopieren, einfügen — oder öffnen, eine Kleinigkeit ändern, wiederverwenden.
6. **Portabel.** Eine einzelne EXE. Daten in einem Unterverzeichnis neben der EXE.
   Keine Installation, keine Runtime-Voraussetzung beim Nutzer, keine Registry-Pflicht.
7. **Erweiterbar zu zweit (Mensch + KI).** Siehe Abschnitt 4.

### 2.2 Nicht-Ziele (bewusst weggelassen)

| Weggelassen | Begründung |
|---|---|
| Videoaufnahme, Webcam, Mikrofon, Untertitel | Vom Nutzer ausdrücklich ausgeschlossen |
| Generative KI / Bildgenerierung | Vom Nutzer ausdrücklich ausgeschlossen |
| Teilen auf Cloud-Dienste (S3, Drive, Dropbox, …) | Der Weg führt nach Word, nicht ins Netz |
| Dokumentgenerator (PDF/DOCX/HTML aus Bildern) | Das Word-Dokument baut der Nutzer selbst |
| Android-Aufnahme | Nicht benötigt |
| MSI-Paket, Gruppenrichtlinien, Mehrbenutzer-Verwaltung | Einzelplatz-Werkzeug |
| Automatisches Erkennen sensibler Daten | Nicht benötigt; **manuelles** Unkenntlichmachen ist dagegen Pflicht |
| Linux-/macOS-Unterstützung | Nice-to-have, ausdrücklich kein Muss |
| Übernahme des Screenpresso-Altbestands | Der Nutzer startet bewusst leer; Screenpresso bleibt als Archiv für Altes daneben bestehen |
| Titel und Schlagworte für Aufnahmen | Der Nutzer greift fast immer auf Bilder derselben Sitzung zurück und findet sie durch Scrollen; zusätzliche Pflege lohnt nicht |

### 2.3 Vorgemerkt für später (nicht in dieser Ausbaustufe)

- **OCR** — Text aus einem Bildbereich auslesen. Ausdrücklich als Zukunftsfeature vermerkt.
- **Scrollende Fenster aufnehmen** — technisch aufwendig (Zusammenfügen mehrerer Aufnahmen),
  vom Nutzer nicht angefragt. Festgehalten, damit die Architektur es später zulässt.

### 2.4 Anti-Ziele (das Projekt ist gescheitert, wenn …)

- … irgendetwas ungefragt mitten auf dem Bildschirm auftaucht und den Nutzer bei der
  Arbeit stört. Das ist der konkrete Grund für den Nachbau.
- … die Aufnahme spürbar verzögert startet.
- … ein bearbeitetes Bild nicht mehr vollwertig editierbar ist.
- … das Projekt so groß wird, dass eine Änderung daran ohne tiefes Einlesen nicht mehr
  möglich ist.

---

## 3. Betrachtete Umsetzungswege

### Weg A — C# / .NET 10 (LTS) mit WPF *(gewählt)*

Windows-native Entwicklung. Globale Hotkeys, Infobereichs-Symbol, Aufnahme über
mehrere Monitore mit unterschiedlicher Skalierung und Fenstererkennung sind über Win32
direkt erreichbar. Gezeichnet wird mit SkiaSharp. `dotnet publish` erzeugt eine
einzelne, eigenständige EXE ohne Runtime-Voraussetzung.

**Zur „einzelnen EXE":** SkiaSharp bringt native Bibliotheken mit, die eine
`single-file`-EXE beim Start entpacken muss. Dieses Entpackverzeichnis lässt sich nur
**vor** dem Prozessstart festlegen (Umgebungsvariable `DOTNET_BUNDLE_EXTRACT_BASE_DIR`),
nicht aus der laufenden Anwendung heraus. Es bleibt deshalb beim Windows-Standard:
ein Zwischenspeicher unter `%TEMP%\.net\Spruce\…`, den Windows selbst aufräumt.

Das ist kein Verstoß gegen Ziel 6: Dort liegt ausgelieferter Programmcode, keine
Nutzerdaten. **Alle Daten** — Aufnahmen, Annotationen, Einstellungen — bleiben
ausnahmslos unter `SpruceData/` neben der EXE. Vom USB-Stick gestartet nimmt Spruce
also alles mit, was dem Nutzer gehört.

Gewählt wird die LTS-Fassung .NET 10, nicht die jeweils neueste — ein Werkzeug, das
Jahre laufen soll, steht besser auf langfristig gepflegtem Grund.

- **Dafür:** bewährter Boden (Screenpresso selbst ist .NET), beste Kontrolle über
  Aufnahme und Hotkeys, statische Typisierung fängt Fehler beim Übersetzen ab, sehr
  gute Abdeckung in KI-Trainingsdaten.
- **Dagegen:** WPF-Oberflächen zu gestalten ist Handarbeit; die EXE wird rund 70–90 MB.

### Weg B — Electron mit Web-Oberfläche

- **Dafür:** Oberfläche schneller schön, Styling trivial.
- **Dagegen:** Bildschirmaufnahme, globale Hotkeys und Fenstererkennung laufen über
  Electron-Schnittstellen, die bei gemischter Monitorskalierung erfahrungsgemäß
  unzuverlässig sind — genau der Alltag des Nutzers. EXE 150–200 MB. Für ein Werkzeug,
  das zehnmal täglich sofort da sein muss, der schlechtere Boden. **Verworfen.**

### Weg C — Avalonia (C#, plattformübergreifend)

- **Dafür:** modernes Styling, gleiche Sprache wie Weg A, Linux-Tür bliebe offen.
- **Dagegen:** Die Aufnahme — der schwierige Teil — bliebe trotzdem Win32-spezifisch
  und müsste für Linux ohnehin neu geschrieben werden. Wir zahlten Komplexität für
  einen Nutzen, den der Nutzer nach eigener Aussage nicht einlöst. **Verworfen.**

### Entscheidung

**Weg A.** Linux wurde vom Nutzer als „schön, aber kein Muss" eingestuft; da der
aufwendigste Teil (Bildschirmaufnahme) ohnehin nicht portierbar wäre, bringt ein
plattformübergreifendes Rahmenwerk hier keinen echten Gewinn.

---

## 4. Architekturvorgabe: erweiterbar zu zweit

Der Nutzer wird dieses Projekt nicht allein weiterentwickeln, sondern gemeinsam mit
einer KI — möglicherweise in Jahren und mit einer anderen KI als heute. Das ist keine
Randbedingung, sondern eine Hauptanforderung. Konkret:

1. **Ein Projekthandbuch** (`ARCHITECTURE.md` plus `CLAUDE.md` im Projektstamm), das
   vollständig erklärt, was es gibt, wo es liegt und warum es so gebaut ist. Es muss
   einem Menschen *und* einer KI ohne Vorwissen genügen, um das Projekt zu verstehen,
   nachzubauen oder gezielt zu erweitern.
2. **Offene, lesbare Datenformate.** Keine Binärformate. Annotationen als JSON,
   Einstellungen als JSON. Ein Fremder muss das Format in Minuten verstehen.
3. **Jedes Werkzeug ist eine eigene Datei.** Ein neues Annotationswerkzeug hinzufügen
   heißt: eine Klasse anlegen, einen Eintrag registrieren. Keine Änderung an zehn
   Stellen, kein Suchen.
4. **Wenig Code, der verstanden wird, schlägt Funktionsgleichheit um jeden Preis.**

---

## 5. Datenablage

Alles liegt neben der EXE. Beim ersten Start wird angelegt:

```
Spruce.exe
SpruceData/
  settings.json                      Einstellungen, Hotkeys, Farben, zuletzt genutzte Werkzeuge
  Workspaces/
    Standard/                        Standard-Arbeitsbereich
      2026-11-13_14h22_31.png        das fertige, flache Bild
      .spruce/
        2026-11-13_14h22_31.json     die Vektor-Ebene (Annotationen, Effekte, Zuschnitt)
        2026-11-13_14h22_31.src.png  das unveränderte Originalbild
      .thumbs/
        2026-11-13_14h22_31.jpg      Vorschaucache
    Kunde-Müller/                    weiterer Arbeitsbereich (optional)
```

**Warum drei Dateien pro Aufnahme?** Das PNG ist das Ergebnis, das in Word wandert —
es muss für Windows ein ganz normales Bild sein. Das `.src.png` ist das unberührte
Original, damit ein Zuschnitt oder eine Unkenntlichmachung rückgängig gemacht werden
kann. Das JSON beschreibt alles, was darüber liegt. Fehlt das JSON, bleibt das PNG
trotzdem nutzbar — nur eben nicht mehr bearbeitbar.

Der Punkt-Präfix bei `.spruce` und `.thumbs` hält die Verzeichnisse im Windows-Explorer
sauber: Wer den Ordner öffnet, sieht nur Bilder.

### 5.1 Das Annotationsformat (JSON)

Bewusst flach und selbsterklärend (gekürzter Auszug; die vollständige Feldreferenz mit
einem Beispiel für jeden Objekttyp steht in `ARCHITECTURE.md`, Kapitel 5):

```json
{
  "format": 1,
  "source": "2026-11-13_14h22_31.src.png",
  "crop": { "x": 0, "y": 0, "w": 1280, "h": 720 },
  "numberingStart": 1,
  "imageEffects": { "border": "none", "shadow": false, "cornerRadius": 0, "...": "weitere Effekte" },
  "objects": [
    { "type": "arrow", "from": [120, 300], "to": [400, 180],
      "startHead": "none", "endHead": "filled", "curved": false,
      "id": "a1", "color": "#1F5C3A", "width": 4, "dash": "solid",
      "shadow": false, "opacity": 1, "rotationDegrees": 0 },
    { "type": "step", "at": [410, 170], "size": 32,
      "fill": "#1F5C3A", "textColor": "#FFFFFF", "id": "s1", "...": "gemeinsame Felder wie oben" },
    { "type": "rect", "bounds": [100, 150, 320, 180], "fill": null, "cornerRadius": 4,
      "id": "r1", "color": "#1F5C3A", "width": 3, "...": "gemeinsame Felder wie oben" },
    { "type": "blur", "bounds": [20, 20, 200, 40], "mode": "pixelate", "strength": 12,
      "id": "b1", "...": "gemeinsame Felder wie oben" }
  ]
}
```

Die `"...": …`-Einträge sind nur Kürzungen dieser Darstellung und kein Teil des Formats.
Alle Aufzählungswerte sind kleingeschriebene camelCase-Wörter.

Die Reihenfolge im Feld `objects` ist die Zeichenreihenfolge (hinten = oben).

Das Format kennt bewusst **keinen Titel und keine Schlagworte** — der Dateiname mit
Zeitstempel ist der einzige Bezeichner.

### 5.2 Wann welche Datei entsteht

Eine Aufnahme erzeugt zunächst **nur das PNG**. Erst wenn ein Bild zum ersten Mal im
Editor geöffnet wird, entstehen daneben `.src.png` (eine Kopie des dann noch
unberührten PNG) und die JSON-Datei. Das spart Platz für die vielen Aufnahmen, die nie
bearbeitet werden, und hält Ziel 4 trotzdem ein: Sobald ein Bild bearbeitet wurde,
bleibt es dauerhaft bearbeitbar.

**Speichern überschreibt das PNG unter gleichem Namen.** Es entsteht keine zweite
Datei und keine Versionskette. Ein Bild, das bereits in einem Word-Dokument steckt,
bleibt dort unverändert — Word bettet beim Einfügen eine eigene Kopie ein.

**Umbenennen und Löschen fassen immer alle zusammengehörigen Dateien an**: PNG,
`.src.png`, JSON und Vorschaubild. Das ist eine Regel des Ablagemodells, keine
Implementierungslaune.

### 5.3 Mehrere Arbeitsbereiche

Ein Arbeitsbereich ist schlicht ein Unterordner unter `Workspaces/`. Standardmäßig
existiert genau einer („Standard") und die Oberfläche zeigt keinerlei Umschalter —
dem ausdrücklichen Wunsch entsprechend ist das eine **Option, kein Standard**. Erst
wenn der Nutzer einen zweiten Arbeitsbereich anlegt, erscheint die Auswahl in der
Symbolleiste.

---

## 6. Die drei Oberflächen

### 6.1 Aufnahme-Überlagerung

Beide Aufnahme-Hotkeys legen dasselbe bildschirmfüllende, halbtransparente Fenster über
alle Monitore; sie unterscheiden sich nur darin, was danach passiert (Abschnitt 2.1).
Der Zeiger wird zum Fadenkreuz.

- Fährt der Zeiger über ein Fenster, wird dessen Umriss **tannengrün** hervorgehoben —
  ein Klick nimmt genau das auf. Erkannt werden **Fenster und Kindfenster über Win32**
  (`WindowFromPoint`, `GetWindowRect`, erweiterte Rahmen über `DwmGetWindowAttribute`).
  Einzelne Bedienelemente über UI Automation zu erkennen, wäre bequemer, ist aber zu
  langsam für das Ziel „Zehntelsekunde" und liefert bei Browsern und modernen
  Oberflächen ohnehin unzuverlässige Ergebnisse. **Bewusst nicht umgesetzt.**
- Klicken und ziehen wählt einen freien Bereich.
- Unten rechts (bzw. ausweichend, wenn der Zeiger dort ist) eine **Lupe** mit
  Pixelvergrößerung und Koordinaten-/Größenanzeige für pixelgenaues Arbeiten.
- `Esc` bricht ab. Leertaste schaltet zwischen Bereichs- und Fenstermodus.
**Die Hotkeys.** Alle frei belegbar, Voreinstellungen:

| Taste | Wirkung |
|---|---|
| `Druck` | Bereich aufnehmen, speichern, in die Zwischenablage — **ohne** Editor |
| `Strg+Druck` | Bereich aufnehmen, speichern, in die Zwischenablage, **Editor öffnen** |
| `Alt+Druck` | aktives Fenster, ohne Editor |
| `Umschalt+Druck` | ganzer Bildschirm, ohne Editor |
| — | letzten Bereich erneut aufnehmen |
| — | verzögerte Aufnahme (für Kontextmenüs) |
| — | Farbpipette |
| — | Arbeitsbereich öffnen |

Die beiden oberen sind die Arbeitstiere. Die unteren vier sind ab Werk nicht belegt, um
dem Nutzer keine Tastenkombinationen wegzunehmen, die er für anderes braucht.

**Pixel und Skalierung.** Die Anwendung meldet sich als *Per-Monitor-DPI-Aware v2* an
und nimmt **in physischen Pixeln des jeweiligen Monitors** auf. Ein Ausschnitt von einem
Bildschirm mit 150 % Skalierung wird also entsprechend größer und bleibt gestochen
scharf. Das PNG wird mit **96 DPI** in den Metadaten geschrieben, damit Word es ohne
eigenmächtige Umrechnung einfügt — genau das Verhalten, das der Nutzer von Screenpresso
kennt.

Das gesamte Koordinatenmodell ab der Aufnahme rechnet ausschließlich in **Bildpixeln des
aufgenommenen Bildes**. Bildschirmkoordinaten existieren nur innerhalb der
Aufnahme-Überlagerung und werden beim Zuschneiden einmalig umgerechnet. Annotationen
kennen keine Bildschirmskalierung.

**Textskizze:**

```
┌─ Monitor 1 ──────────────────┐┌─ Monitor 2 ────────────┐
│   (abgedunkelt)              ││                        │
│    ┌───────────────┐         ││                        │
│    │  heller Bereich│ 381×39 ││                        │
│    └───────────────┘         ││      ┌──────────────┐  │
│                              ││      │ Lupe  8×     │  │
│                              ││      │ x:645 y:630  │  │
└──────────────────────────────┘└──────┴──────────────┴──┘
```

### 6.2 Der Arbeitsbereich (Sammlung)

Ein eigenes, frei platzier- und skalierbares Fenster — nicht mittig, nicht aufdringlich,
geöffnet nur auf Wunsch (Symbol im Infobereich oder Hotkey). Es ist die Heimat aller
Aufnahmen.

- **Symbolleiste oben:** Neue Aufnahme ▾ · Bearbeiten · Kopieren · Umbenennen · Löschen ·
  Im Explorer zeigen · Suche · Arbeitsbereich ▾ *(nur bei mehr als einem)*
- **Rasteransicht** mit Vorschaubildern, absteigend nach Datum, Datumstrennern
  („Heute", „Gestern", „6. November").
- **Vorschaugröße:** Vorgaben wie im Windows-Explorer — Klein / Mittel / Groß / Sehr groß —
  *und* ein Schieberegler unten rechts für Zwischengrößen. Voreinstellung: Mittel.
- **Doppelklick** öffnet den Editor. **Strg+C** kopiert das Bild in die Zwischenablage.
  **Ziehen** zieht die Datei direkt nach Word.
- **Suche** über Dateiname und Datum. Bewusst schlicht gehalten: Der Nutzer greift fast
  immer auf Bilder derselben Sitzung zurück und findet sie durch Scrollen. Die Suche ist
  die Ausnahme für „irgendwann im Oktober", nicht der Hauptweg.

**Textskizze:**

```
┌─ Spruce — Arbeitsbereich ───────────────────────── ─ □ × ┐
│ [⊕ Aufnahme ▾] [✎ Bearbeiten] [⧉ Kopieren] [🗑] │ 🔍 ____ │
├──────────────────────────────────────────────────────────┤
│ Heute                                                    │
│  ┌────────┐ ┌────────┐ ┌────────┐ ┌────────┐             │
│  │        │ │        │ │        │ │        │             │
│  │  Bild  │ │  Bild  │ │  Bild  │ │  Bild  │             │
│  └────────┘ └────────┘ └────────┘ └────────┘             │
│  14h22_31   14h19_02   13h58_44   13h40_18               │
│                                                          │
│ Gestern                                                  │
│  ┌────────┐ ┌────────┐                                   │
│  │  Bild  │ │  Bild  │                                   │
│  └────────┘ └────────┘                                   │
├──────────────────────────────────────────────────────────┤
│ 478 Aufnahmen · Standard            Größe ──────●──── 🔍 │
└──────────────────────────────────────────────────────────┘
```

### 6.3 Der Editor

Ein eigenes Fenster. Oben die Werkzeugleiste, darunter die Leinwand, unten eine
Eigenschaftenleiste, die sich nach dem gewählten Werkzeug bzw. dem markierten Objekt
richtet.

**Werkzeuge:**

| Werkzeug | Beschreibung |
|---|---|
| Auswahl | Objekte markieren, verschieben, skalieren, drehen |
| Pfeil | gerade und gebogen; Kopf an einem oder beiden Enden; gefüllt/offen/Strich |
| Linie | mit denselben Enden-Optionen |
| Rechteck | gefüllt oder nur Rahmen, abgerundete Ecken |
| Ellipse | wie Rechteck |
| Polygon / Freihand | für unregelmäßige Markierungen |
| Nummerierter Schritt | Kreis mit Zahl, zählt automatisch hoch |
| Text | freier Text mit Rahmen- und Hintergrundoption |
| Sprechblase | Textfeld mit beweglichem Zeiger |
| Hervorhebung | halbtransparenter Marker |
| Unkenntlich machen | Verpixeln oder Weichzeichnen eines Bereichs, manuell gesetzt |
| Lupe | vergrößerter Bildausschnitt als Einblendung |
| Störer | deckender Balken zum Verdecken |
| Zuschnitt | Bild beschneiden |
| Pipette | Farbe aus dem Bild aufnehmen |

**Gemeinsame Eigenschaften je Objekt:** Farbe, Linienstärke, Strichart (durchgezogen /
gestrichelt / gepunktet), Schlagschatten, Deckkraft, Drehung, Reihenfolge (nach vorn /
nach hinten).

**Bildweite Effekte:** Rahmen (mehrere Stile), Schlagschatten, abgerundete Ecken,
zerschlissene Ecken, Spiegelung, Rand/Abstand, Wasserzeichen, Größe ändern, drehen,
spiegeln.

**Nummerierung:** Jedes Bild beginnt bei **1**. In der Eigenschaftenleiste gibt es ein
Feld „Beginnen bei", mit dem der Startwert auf eine beliebige Zahl gesetzt werden kann —
für den Fall, dass ein zu großer Screenshot auf mehrere Bilder aufgeteilt wird
(Bild 1 endet bei 3, Bild 2 beginnt bei 4).

Die angezeigte Zahl ist **nicht gespeichert, sondern abgeleitet**: Sie ergibt sich aus
der Position des Objekts in der Schrittfolge plus dem Startwert. Daraus folgt das
Verhalten, das eine Anleitung braucht:

- Wird Schritt 2 von fünf gelöscht, **rücken 3–5 auf 2–4 nach**. Lücken gibt es nie.
- Ein Schritt, der zwischen zwei bestehende eingefügt wird, übernimmt deren Position;
  alle folgenden rücken auf.
- Die Reihenfolge lässt sich nachträglich ändern (Objekt in der Folge vor- oder
  zurückschieben), ohne die Zahlen von Hand zu korrigieren.

Im JSON steht deshalb die Reihenfolge, nicht die Zahl: Das Format enthält kein
Feld `number`.

**Pflichtfunktionen:** mehrstufiges Rückgängig/Wiederherstellen, Strg+Z/Strg+Y,
Speichern (Strg+S), Kopieren in die Zwischenablage (Strg+C), Speichern unter.

**Der Übernehmen-Knopf.** Rechts oben in der Werkzeugleiste, hervorgehoben in
Tannengrün. Ein Klick (oder `Strg+Eingabe`) tut drei Dinge in einem Zug: speichern,
das fertige Bild in die Zwischenablage legen, Editor schließen. Das ist der Abschluss
von Hotkey 2 aus Abschnitt 2.1 und der mit Abstand häufigste Weg aus dem Editor heraus.

Wurde der Editor dagegen aus der Sammlung heraus geöffnet (Doppelklick auf ein altes
Bild), verhält sich Übernehmen genauso — speichern, kopieren, schließen. Der Nutzer
muss sich also nur einen Knopf merken, egal wie er in den Editor gekommen ist.

**Textskizze:**

```
┌─ Spruce — 2026-11-13_14h22_31.png ──────────────── ─ □ × ┐
│ ↖ ↗ ╱ □ ○ ✎ ① T 💬 ▭ ▨ 🔍 ▬ ⊡ 💧 │ ↶ ↷ │ [ ✓ Übernehmen ] │
├──────────────────────────────────────────────────────────┤
│                                                          │
│                  ┌──────────────────┐                    │
│                  │                  │                    │
│                  │   Screenshot     │ ①                  │
│                  │                  │  ↖                 │
│                  └──────────────────┘                    │
│                                                          │
├──────────────────────────────────────────────────────────┤
│ Farbe ■ │ Stärke ──●── 4 │ Strich ─── │ Schatten ☑       │
│ Nummerierung: beginnen bei [ 1 ]                         │
└──────────────────────────────────────────────────────────┘
```

---

### 6.4 Was in der Zwischenablage landet

Der Nutzer kopiert zehn- bis zwanzigmal pro Word-Dokument. Das Format entscheidet
darüber, ob das Bild in Word scharf, richtig groß und mit Transparenz ankommt — ein
Fehlgriff hier macht das Werkzeug im Kernablauf schlechter als Screenpresso, ohne dass
es nach einem Fehler aussieht.

Kopiert wird immer das **flache Bild einschließlich aller Annotationen und Effekte**,
nie die Vektorebene. Auf die Zwischenablage werden gleichzeitig gelegt:

| Format | Zweck |
|---|---|
| `PNG` | Word und moderne Programme greifen hierauf zu; erhält Transparenz, etwa bei Schlagschatten und abgerundeten Ecken |
| `CF_DIBV5` | Rückfall für ältere Programme, mit Alphakanal |
| `CF_DIB` | Letzter Rückfall, auf Weiß aufgezogen |
| `CF_HDROP` | Dateiverweis, damit sich das Bild auch als Datei einfügen lässt |

Ziehen aus dem Arbeitsbereich heraus liefert `CF_HDROP` auf das PNG im Arbeitsbereich.

## 7. Aussehen

Aufbau und Anmutung orientieren sich an Screenpresso: nüchtern, flach, Symbolleiste
oben, Inhalt in der Mitte, Statuszeile unten. Keine verspielten Verläufe.

**Akzentfarbe ist Tannengrün statt Rot.** Vorschlag als Ausgangspunkt, im Bau noch
feinjustierbar:

| Rolle | Wert |
|---|---|
| Akzent | `#1F5C3A` Tannengrün |
| Akzent hell (Hover, Auswahl) | `#2E7D52` |
| Akzent dunkel (gedrückt) | `#15422A` |
| Hintergrund | `#F5F6F5` |
| Flächen | `#FFFFFF` |
| Rahmen | `#D8DCD9` |
| Text | `#1C1F1D` |
| Text gedämpft | `#6B726E` |

Das Tannengrün ist zugleich die **Voreinstellung für neue Annotationen** — Pfeile,
Kästen und nummerierte Schritte erscheinen also standardmäßig in Tannengrün statt im
Screenpresso-Rot. Die Farbe bleibt pro Objekt frei wählbar.

Hell und dunkel: Wir bauen zunächst **nur das helle Erscheinungsbild**. Farben werden
aber von Anfang an zentral als Ressourcen definiert, sodass ein dunkles Erscheinungsbild
später ohne Umbau nachgerüstet werden kann.

---

## 8. Verhalten im System

- **Infobereichs-Symbol** (neben der Uhr) ist die einzige dauerhafte Präsenz. Rechtsklick:
  Aufnahme, Arbeitsbereich öffnen, Einstellungen, Beenden.
- **Was nach der Aufnahme passiert, entscheidet die gedrückte Taste** (Abschnitt 2.1),
  nicht eine Einstellung. Bei Hotkey 1 springt nichts nach vorn: eine kurze, kleine
  Rückmeldung am Infobereich, mehr nicht. Bei Hotkey 2 öffnet sich der Editor — das ist
  dann ausdrücklich gewollt und deshalb kein Verstoß gegen Anti-Ziel 1.
- **Autostart** als Ankreuzfeld in den Einstellungen. Umgesetzt über den
  `Run`-Registrierungsschlüssel des Benutzers, der auf den aktuellen EXE-Pfad zeigt. Da
  das Werkzeug portabel ist, wird beim Start geprüft, ob der eingetragene Pfad noch
  stimmt, und er wird bei Bedarf stillschweigend berichtigt. Voreinstellung: aus.
- **Die Druck-Taste unter Windows 11.** Ab Werk belegt Windows 11 die Taste mit dem
  Snipping Tool, die Registrierung des Hotkeys schlägt dann fehl. Spruce verhält sich so:
  Voreinstellung ist `Druck` bzw. `Strg+Druck`; schlägt die Registrierung fehl, wird
  **still** auf `Strg+Umschalt+S` und `Strg+Umschalt+D` ausgewichen und das in den
  Einstellungen vermerkt — kein Fenster,
  kein Popup, kein Hinweis mitten auf dem Bildschirm (Anti-Ziel 1). In den Einstellungen
  gibt es ein Ankreuzfeld „Druck-Taste für Spruce übernehmen", das den entsprechenden
  Windows-Schalter umlegt. Der Nutzer entscheidet, Spruce drängt sich nicht auf.
- **Einzelinstanz:** Ein zweiter Start reicht den Befehl an die laufende Instanz weiter.
- **Keine Telemetrie, keine Update-Prüfung, kein Netzwerkverkehr.**

---

## 9. Was dem Erbauer überlassen bleibt

Diese Punkte sind bewusst nicht vorgegeben und darf der Erbauer nach bestem Wissen
entscheiden:

- Projektgliederung und Namensgebung im Code, solange Abschnitt 4 gewahrt bleibt
- Konkrete Win32-Aufrufe für Fenstererkennung und Bildschirmaufnahme
- Aufbau der Rückgängig-Funktion (Befehlsobjekte oder Zustandsabbilder)
- Gestaltung der Symbole
- Testabdeckung im Einzelnen; Pflicht sind Tests für das JSON-Format (Schreiben/Lesen),
  die Nummernvergabe und die Zuschnitt-/Koordinatenrechnung
- Reihenfolge der Umsetzung (kommt im Umsetzungsplan)

**Nicht überlassen ist der Umfang.** Auf ausdrückliche Entscheidung des Nutzers müssen
**alle** in Abschnitt 6.3 genannten Werkzeuge und bildweiten Effekte in der ersten
nutzbaren Fassung enthalten sein. Ein Zwischenstand mit fehlenden Werkzeugen ist nicht
gewünscht, auch wenn er früher verfügbar wäre.

---

## 10. Entscheidungen, die der Verfasser getroffen hat

Dieses Dokument wurde von einem unbeteiligten Entwickler gegengelesen, der nur das
Dokument kannte. Aus seinen Rückfragen hat der Nutzer drei Punkte selbst entschieden
(voller Werkzeugumfang in Fassung 1, kein Import des Altbestands, keine Titel und
Schlagworte). Die folgenden Punkte hat der Verfasser entschieden; sie stehen zur
Korrektur offen:

| Punkt | Entscheidung | Abschnitt |
|---|---|---|
| Pixel und Skalierung | Aufnahme in physischen Pixeln, PNG mit 96 DPI | 6.1 |
| Zwischenablage | PNG + DIBV5 + DIB + Dateiverweis, immer flach | 6.4 |
| Erkennung beim Aufnehmen | nur Fenster über Win32, kein UI Automation | 6.1 |
| Nummernvergabe | aus der Reihenfolge abgeleitet, Lücken schließen sich | 6.3 |
| Wann Nebendateien entstehen | erst beim ersten Bearbeiten | 5.2 |
| Speichern | überschreibt das PNG unter gleichem Namen | 5.2 |
| Druck-Taste unter Windows 11 | stiller Rückfall auf `Strg+Umschalt+S`, Schalter in den Einstellungen | 8 |
| .NET-Fassung | .NET 10 LTS | 3 |
| Entpacken nativer Bibliotheken | Windows-Standard unter `%TEMP%`; Nutzerdaten bleiben vollständig in `SpruceData/` | 3 |

## 11. Nächster Schritt

Nach Freigabe dieses Dokuments entsteht der Umsetzungsplan. Zum Lieferumfang gehören
neben der Anwendung ausdrücklich `ARCHITECTURE.md` und `CLAUDE.md` gemäß Abschnitt 4 —
ohne sie ist das Projekt nicht fertig.

---

## 12. Abweichungen nach der Umsetzung

Dieses Dokument bleibt die Autorität für das *Warum*; gebaut wurde nicht in allem genau, was hier steht. Die Abweichungen und
Ergänzungen stehen **nicht** noch einmal hier, sondern an einer Stelle, die mit dem Code gepflegt wird:

- **Was heute vom Design abweicht** (gefülltes Polygon fehlt, Drehen nur in 90°-Schritten, Fenstererkennung per Schnappschuss statt
  `WindowFromPoint`, Löschen über den Papierkorb und seine Grenze auf Laufwerken ohne Papierkorb, das nie aufgeräumte
  Entpackverzeichnis, zusätzliche Menüeinträge): `ARCHITECTURE.md`, Kapitel 11.2.
- **Die Entscheidungen, die beim Bauen an Stelle des Verfassers fielen,** mit Grund und Preis, falls sie falsch waren (eigener
  kleiner Hinweis statt Tray-Ballon, Kindfenster mit Mausrad, umordenbare Schritte, Rahmen für Text, „Speichern unter"): `ARCHITECTURE.md`,
  Kapitel 8.

Zwei Dinge aus diesem Dokument gelten unverändert und wurden gegen den Code geprüft: das JSON-Beispiel in 5.1 ist ein Auszug des
echten Formats (die vollständige Feldreferenz steht in `ARCHITECTURE.md`, Kapitel 5), und die Hotkey-Tabelle in 6.1 entspricht den
Vorgaben in `AppSettings`. **„Speichern unter" ist `F12` im Editor, kein globaler Hotkey** — ein Editor-Kürzel darf nie einer globalen
Kombination (auch nicht den Rückfällen `Strg+Umschalt+S`/`Strg+Umschalt+D`) gleichen, weil der globale Hotkey sonst immer gewinnt.
