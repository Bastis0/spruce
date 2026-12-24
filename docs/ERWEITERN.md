# Spruce erweitern — die Rezepte

Dies ist die Anleitung zum Verändern von Spruce: Rezepte mit Skeletten für Werkzeuge, Effekte, Hotkeys,
Einstellungen und Arbeitsbereich-Befehle. Sie gehört zu `ARCHITECTURE.md` (dort stehen Aufbau, Datenformat,
Koordinatenmodell und die Gründe; hier steht nur das **Wie**). Lies vorher `CLAUDE.md` (die harten Regeln).

**Die Rezepte 2 (Kreuz), 6 (Graustufen), 7 (Hotkey), 8 (Einstellung) und 9 (Arbeitsbereich-Befehl) wurden im Handbuch-Durchgang
an einer Kopie des Projekts tatsächlich durchgespielt**: Beispiel-Erweiterung eingebaut, `dotnet build` ohne Warnung,
`dotnet test` — es schlugen genau die hier genannten Zähltests fehl und sonst nichts. Bei Rezept 2 wurden einzelne Schritte
absichtlich ausgelassen, um zu sehen, welcher Test sie meldet (Tabelle dort). Rezept 3 und 4 beschreiben den vorhandenen Code des
Polygon-Werkzeugs und sind Zeile für Zeile dagegen geprüft. Die Skelette sind daher keine Wunschvorstellung.
Die Beispielnamen (`CrossObject`, `CrossTool`, `CrossPainter`, `Grayscale`, `OpenSettings`, `ShowCaptureNote`,
`CopyPath`) sind **erfunden** — ersetze sie durch deine. Zeilennummern stehen bewusst nicht da; suche nach dem
genannten Symbol.

**Inhalt**

1. [Welches Rezept passt?](#1-welches-rezept-passt)
2. [Annotationswerkzeug mit neuem Objekttyp (Ziehwerkzeug)](#2-annotationswerkzeug-mit-neuem-objekttyp-ziehwerkzeug)
3. [Werkzeug aus mehreren Klicks oder Tasten (Zeichenflächen-Modus)](#3-werkzeug-aus-mehreren-klicks-oder-tasten-zeichenflächen-modus)
4. [Werkzeug mit vorhandenem Objekttyp](#4-werkzeug-mit-vorhandenem-objekttyp)
5. [Ein Werkzeug testen (der Testaufbau)](#5-ein-werkzeug-testen-der-testaufbau)
6. [Einen bildweiten Effekt hinzufügen](#6-einen-bildweiten-effekt-hinzufügen)
7. [Eine neue Hotkey-Aktion hinzufügen](#7-eine-neue-hotkey-aktion-hinzufügen)
8. [Eine neue Einstellung hinzufügen](#8-eine-neue-einstellung-hinzufügen)
9. [Einen neuen Befehl im Arbeitsbereich-Fenster hinzufügen](#9-einen-neuen-befehl-im-arbeitsbereich-fenster-hinzufügen)

Grundregeln für alle Rezepte:

- **Zuerst die Leitplanken aus `ARCHITECTURE.md` 1.3 prüfen.** Ein Feature, das ungefragt etwas einblendet, ist ein Fehler.
- Dokument ändern nur über `EditorViewModel.Mutate` / Gesten (Rezept 2), Einstellungen nur über `AppSettings`.
- Neue Dateien in Core dürfen kein WPF/Win32 referenzieren.
- Am Ende: `dotnet build Spruce.slnx` **ohne Warnung**, `dotnet test Spruce.slnx` grün, und bei jeder
  Oberflächenänderung das Fenster rendern und das PNG ansehen (`ARCHITECTURE.md` Kapitel 10). Was nur ein
  Mensch sehen kann, kommt in die Handprüfliste (`ARCHITECTURE.md` Kapitel 12).

---

## 1. Welches Rezept passt?

| Ich will … | Rezept | Berührt vor allem |
|---|---|---|
| ein Werkzeug, das **per Ziehen** ein **neues** Objekt aufzieht (Kreuz, Raute …) | 2 | Objektklasse, JSON-Name, Maler, `HitTesting`, `ObjectResize`, Werkzeugdatei, `ToolRegistry` |
| ein Werkzeug, das **mehrere Klicks oder Tasten** braucht (Polygon, Kurve per Stützpunkten) | 3 (und 2 oder 4 für das Objekt) | `ICanvasMode`-Klasse, Werkzeugdatei, `ToolRegistry` |
| ein weiteres Werkzeug für ein **vorhandenes** Objekt (Polygon = geschlossenes `FreehandObject`) | 4 (mit 2 Schritt 6–8 bzw. 3) | Werkzeugdatei, `ToolRegistry` — kein Format-, Maler-, Treffertest-Eingriff |
| einen Effekt auf das ganze Bild (Graustufen) | 6 | `ImageEffects`, `ImageEffectsRenderer`, `EffectsPanelViewModel` |
| eine globale Tastenkombination für eine neue Aktion | 7 | `HotkeyAction`, `AppSettings`, `HotkeyBindings`, `HotkeyService`, `App.OnHotkey` |
| eine Einstellung | 8 | `AppSettings`, `SettingsViewModel`, `SettingsWindow.xaml` |
| einen Befehl im Arbeitsbereich | 9 | `WorkspaceViewModel`, `WorkspaceWindow.xaml(.cs)` |
| ein neues Feld in der JSON-Datei | `ARCHITECTURE.md` 5.5 lesen, dann je nach Art 2 oder 6 | Formatnummer-Regel |

Ein Werkzeug entscheidet **zwei** Dinge getrennt: wie es **bedient** wird (eine Mausgeste → `DragTool<T>`; mehr →
Zeichenflächen-Modus) und **welches Objekt** es erzeugt (neuer Typ → alle Schritte von Rezept 2; vorhandener Typ →
keiner davon). Die vier Kombinationen sind alle möglich.

---

## 2. Annotationswerkzeug mit neuem Objekttyp (Ziehwerkzeug)

Beispiel: ein **Kreuz** (zwei Diagonalen in einem aufgezogenen Rahmen), JSON-`type` `cross`, Werkzeug-Id
`cross`, Taste `K`. Die Stellen, in der Reihenfolge, in der sie zu bearbeiten sind:

| # | Datei | Was |
|---|---|---|
| 1 | `src/Spruce.Core/Annotations/Objects/CrossObject.cs` (neu) | Datenklasse |
| 2 | `src/Spruce.Core/Annotations/AnnotationJson.cs` | eine Zeile in `ObjectTypes` |
| 3 | `src/Spruce.Core/Rendering/Painters/ShapePainters.cs` (oder neue Datei) **und** `src/Spruce.Core/Rendering/SkiaAnnotationRenderer.cs` | Maler + eine Zeile in `DefaultPainters()` |
| 4 | `src/Spruce.Core/Editing/HitTesting.cs` | Treffer, Griffe, Rahmen, ggf. Drehbarkeit (vier Stellen) |
| 5 | `src/Spruce.Core/Editing/ObjectResize.cs` | ein `case` in `Apply` |
| 6 | `src/Spruce.App/Editor/Tools/CrossTool.cs` (neu) | das Werkzeug |
| 7 | `src/Spruce.App/Editor/Tools/ToolRegistry.cs` | eine Zeile in `All` |
| 8 | Tests und Sichtprüfung | siehe unten |

**Was ein vergessener Schritt auslöst** (an der Kopie ausprobiert):

| Vergessen | Wer es merkt |
|---|---|
| Schritt 2 (`ObjectTypes`) | `ObjectEditabilityTests.JederObjekttypIstAnklickbarUndAenderbar`; sonst erst beim Speichern („Der Typ … ist nicht registriert") bzw. beim ersten Anlegen über `ToolDefaults.CreateObject` |
| Schritt 3 (Zeile in `DefaultPainters()`) | `PainterRegistryTests.JederKonkreteObjekttypHatEinenMaler` (und zur Laufzeit „No painter is registered for …") |
| Schritt 4 (`Hits`, `HandlesOf`, `FrameOf`) | `ObjectEditabilityTests.JederObjekttypIstAnklickbarUndAenderbar` — die Meldung nennt den Typ |
| Schritt 5 (`ObjectResize.Apply`) | derselbe Test („ObjectResize.Apply ändert nichts") |
| Schritt 4, nur `CanRotate` | **kein Test**: das Objekt bekäme keinen Drehgriff, sonst wäre alles heil — bewusst prüfen, ob der Typ drehbar sein soll |
| Schritt 7 (Registry-Zeile) | nichts — das Werkzeug fehlt einfach; die Zähltests aus Schritt 8 gehen dann nicht hoch und fallen auf |
| Schritt 8, Zähltests nicht angepasst | `ToolRegistryTests.AlleVierzehnWerkzeugeSindVollstaendigRegistriert` und `…Vorgaben_KommenVonDenWerkzeugen_…` schlagen fehl (gewollt) |

**Schritt 1 — Datenklasse.** Eine Klasse pro Datei; `[Capabilities(...)]` sagt, welche Regler der
Eigenschaften-Leiste für den Typ gelten (ein Test erzwingt das Attribut für jede Klasse). `Translate` ist
abstrakt und muss **jede** Koordinate verschieben (der Zuschnitt verlässt sich darauf).

```csharp
using Spruce.Core.Geometry;

namespace Spruce.Core.Annotations;

[Capabilities(ObjectCapability.Color | ObjectCapability.Width | ObjectCapability.Dash | ObjectCapability.Shadow | ObjectCapability.Opacity)]
public sealed class CrossObject : AnnotationObject
{
    public Rect Bounds { get; set; }

    public override void Translate(double dx, double dy) =>
        Bounds = Bounds with { X = Bounds.X + dx, Y = Bounds.Y + dy };
}
```

Felder: öffentliche Eigenschaften mit Vorgabewerten (sie sind zugleich das JSON-Format, `ARCHITECTURE.md` Kapitel 5;
camelCase entsteht automatisch). Punkte als `Point`, Rechtecke als `Rect`, Farben als `"#RRGGBB"`-Text. Muster
für Listen: `FreehandObject.Points` (`init`-only, vorbelegt).

**Schritt 2 — JSON-Name.** In `AnnotationJson.ObjectTypes` eine Zeile ergänzen. Das ist die **einzige** Stelle,
die Name und Klasse verbindet; sie dient beim Schreiben und beim Lesen.

```csharp
        ["cross"] = typeof(CrossObject),
```

**Schritt 3 — Maler.** Von `ShapePainter<T>` erben (Deckkraft, Schatten, Drehung um die Mitte erledigt die
Basisklasse `FramedPainter<T>`): `Center` und `Draw` genügen. Für Strichfarbe/-breite/Strichart
`ShapePaints.Stroke(o)` verwenden. **Alle Koordinaten sind Bildraum des zugeschnittenen Bildes**
(`ARCHITECTURE.md` Kapitel 6) — nicht verschieben. Maler, die Pixel des Bildes lesen (Unkenntlich, Lupe), erben
direkt von `FramedPainter<T>` und setzen `Rotates => false` (siehe `RegionPainters.cs`).

```csharp
public sealed class CrossPainter : ShapePainter<CrossObject>
{
    protected override SKPoint Center(CrossObject o) { var r = ToSk(o.Bounds); return new(r.MidX, r.MidY); }

    protected override void Draw(SKCanvas canvas, CrossObject o)
    {
        var r = ToSk(o.Bounds);
        using var stroke = ShapePaints.Stroke(o);
        canvas.DrawLine(r.Left, r.Top, r.Right, r.Bottom, stroke);
        canvas.DrawLine(r.Left, r.Bottom, r.Right, r.Top, stroke);
    }
}
```

Dann in `SkiaAnnotationRenderer.DefaultPainters()` die Zeile `new CrossPainter(),` ergänzen.

**Schritt 4 — Treffertest und Griffe (`HitTesting.cs`).** Für ein Objekt, das wie ein Rechteck funktioniert
(`Bounds`), vier Ergänzungen. `Hits`, `HandlesOf`, `FrameOf` und `ObjectResize.Apply` fängt jetzt
`ObjectEditabilityTests` (baut von **jedem** konkreten Typ ein Objekt und prüft Rahmen, Griffe, Treffer, Größenänderung);
`CanRotate` fängt **kein** Test.

```csharp
// CanRotate: Typ zur Aufzählung hinzufügen, wenn er sich drehen lässt (Maler und Treffertest drehen dann mit)
obj is ArrowObject or LineObject or ... or FreehandObject or CrossObject;

// Hits(...): neuer case (Inflate = Rahmen um die Toleranz vergrößern)
case CrossObject cross:
    return Inflate(cross.Bounds, tolerance).Contains(q);

// HandlesOf(...): in die Zeile mit den Rechteck-artigen Objekten aufnehmen -> acht Größengriffe
case RectObject or EllipseObject or ... or MagnifierObject or CrossObject:

// FrameOf(...): unrotierter Rahmen, auf dem die Griffe sitzen; BoundsOf fällt für unbekannte Typen darauf zurück
CrossObject cross => cross.Bounds,
```

Objekte mit anderer Form (zwei Endpunkte wie `ArrowObject`, Punktliste wie `FreehandObject`, Zeiger wie
`CalloutObject`) brauchen eigene Zweige in `Hits`, `HandlesOf`, `FrameOf` und ggf. `BoundsOf`; nimm das
ähnlichste bestehende Objekt als Vorlage. Typen, die sich **nicht** drehen (Unkenntlich, Störer, Lupe, Schritt),
bleiben aus `CanRotate` heraus. Typen, die nur verschoben, nicht in der Größe geändert werden (Schritt,
Freihand), stehen in `ObjectEditabilityTests` in der Liste `MoveOnly` — ein neuer Typ ohne Größengriffe muss dort
eingetragen werden.

**Schritt 5 — Größenänderung (`ObjectResize.Apply`).** Ein `case`; ohne ihn lassen sich die Griffe zwar greifen,
bewegen aber nichts.

```csharp
case CrossObject c: c.Bounds = ResizeBox(c.Bounds, HitTesting.RotationOf(c), handle, to); break;
```

**Schritt 6 — das Werkzeug (`Editor/Tools/CrossTool.cs`).** Von `DragTool<T>` erben (zieht ein Objekt mit der
Maus auf; erledigt Ziehschwelle, Live-Vorschau, **eine** Rückgängig-Stufe pro Geste, Esc-Abbruch). Der Konstruktor
nennt Id, deutsche Beschriftung, Taste, Mauszeiger und Symbol (Pfaddaten auf einem 24×24-Raster, Linienzug).
Freie Tasten: nicht `V A L R E F P N T B H U S M` (Werkzeuge) und nicht `C G I` (Zuschnitt, Effekte, Pipette);
Tasten mit Strg/Alt gehören `EditorShortcuts`.

```csharp
using System.Windows.Input;
using Spruce.Core.Annotations;
using Spruce.Core.Editing;
using Spruce.Core.Geometry;

namespace Spruce.App.Editor.Tools;

/// <summary>Cross (two diagonals) inside a box dragged from corner to corner; Shift makes the box a square.</summary>
public sealed class CrossTool() : DragTool<CrossObject>("cross", "Kreuz", Key.K, Cursors.Cross, Icon)
{
    private const string Icon = "M5,5 L19,19 M19,5 L5,19";

    // The prototype holds what the tool remembers (colour, width ...); the next object is a copy of it.
    protected override CrossObject NewPrototype(DefaultSeed seed) => new CrossObject { Color = seed.Color, Width = seed.Width };

    protected override bool IsDegenerate(CrossObject obj) => DragGeometry.IsDegenerateBox(obj.Bounds);

    protected override void Shape(EditorViewModel vm, CrossObject obj, Point start, Point current) =>
        obj.Bounds = DragGeometry.Box(start, current, ShiftHeld);
}
```

Weitere Schalter, die man überschreiben kann: `Finish` (letzter Feinschliff nach der Geste), `OpensTextEditor`
(Text direkt im Bild eingeben, siehe `TextTool`), `CreatesOnClick` + `ShapeClick` (Klick ohne Ziehen legt ein
Standardobjekt an), `ShowsNumbering` (Feld „Beginnen bei", nur Schritte), `PersistsColorToSettings => false`
(wenn das Werkzeug eine eigene Farbe hat, wie der Marker). Werkzeuge mit Sonderablauf (`StepTool`) erben
stattdessen von `ToolBase`. **Wer das Dokument ändert, tut es ausschließlich über `vm.Mutate(...)`**; mehrere
Änderungen einer Mausgeste stehen zwischen `vm.BeginGesture()` und `vm.EndGesture()` (`CancelGesture()` für
Abbruch). `DragTool` macht das für dich. Brauchst du etwas anderes als eine Mausgeste: Rezept 3.

**Schritt 7 — registrieren.** Eine Zeile in `ToolRegistry.All`:

```csharp
        () => new CrossTool(),
```

Danach entstehen Werkzeugleiste, Tastenkürzel, Symbol, Vorgaben je Werkzeug und die Eigenschaften-Leiste
**von selbst** aus dieser Liste und dem `[Capabilities]`-Attribut. Ein unvollständiges Werkzeug (kein
Prototyp, doppelte Id oder Taste, fehlendes Symbol) schlägt beim ersten Zugriff auf `ToolRegistry` fehl
(`ToolRegistry.Validate`), nicht erst beim ersten Klick.

Nur wenn das Objekt eine Eigenschaft mitbringt, für die es noch **keinen** Regler gibt: ein neues
`ObjectCapability`-Flag (`Annotations/ObjectCapabilities.cs`), den Regler in
`src/Spruce.App/Editor/PropertyBar.xaml` und die zugehörige `Selection…`-Eigenschaft in
`EditorViewModel.ObjectProperties.cs` (und `EditorViewModel.SelectionProperties.cs`, dort stehen die Namenslisten
fürs Neuzeichnen). Hat das Objekt eine **eigene Art von Farbfeld** (wie `StepObject.Fill` oder
`RedactObject.Fill`), braucht es außerdem einen Zweig in `ObjectProperties.GetColor/SetColor`
(`src/Spruce.Core/Editing/ObjectProperties.cs`); für Füllungen `GetFill/SetFill`, für den Textrahmen
`GetBorder/SetBorder` als Muster.

**Schritt 8 — Tests und Sichtprüfung.**

1. Zwei Tests zählen die Werkzeuge und müssen angepasst werden (das ist beabsichtigt: sie fangen unbeabsichtigtes
   Hinzufügen oder Verlieren): in `tests/Spruce.App.Tests/ToolTests.cs` die Zahlen in
   `AlleVierzehnWerkzeugeSindVollstaendigRegistriert` (alle Werkzeuge; davon zeichnende) und
   `Vorgaben_KommenVonDenWerkzeugen_…` (`PrototypeFactories().Count()`) jeweils um eins erhöhen (Methode ggf.
   umbenennen).
2. `tests/Spruce.Core.Tests/Annotations/CropOperationTests.cs`, `VerschiebtAlleObjekttypen`, führt die Typen
   **von Hand** auf (Liste ergänzen, sonst ist dein `Translate` ungetestet); ebenso
   `AnnotationJsonTests.RoundTrip_ErhältAlleObjekttypen`.
3. Eigene Tests für den Maler (Muster: `tests/Spruce.Core.Tests/Rendering/ShapeRenderingTests.cs`: ein Pixel an
   einer bekannten Stelle prüfen) und für Treffertest/Größe (`Editing/HitTestingTests.cs`, `ObjectResizeTests.cs`);
   für das Werkzeug selbst Rezept 5.
4. Das Objekt in `EditorDebugRender.BuildDocument()` (`src/Spruce.App/Editor/EditorDebugRender.cs`) ergänzen,
   dann `--debug-render-editor` ausführen und das PNG ansehen (`ARCHITECTURE.md` Kapitel 10): Wird es gezeichnet?
   Liegt das Symbol in der Werkzeugleiste, liest es sich?
5. Von Hand (`ARCHITECTURE.md` Kapitel 12, Abschnitt Editor): aufziehen, markieren, verschieben, Größe ändern,
   drehen, Rückgängig, speichern, Editor schließen, Bild erneut öffnen.

---

## 3. Werkzeug aus mehreren Klicks oder Tasten (Zeichenflächen-Modus)

Beispiel im Bestand: das **Polygon** (`Editor/PolygonMode.cs` + `Editor/Tools/PolygonTool.cs`). `ITool` kennt nur
`OnPress`, `OnDrag`, `OnRelease` und `OnCancel`: kein Mausbewegen ohne gedrückte Taste (Vorschau-Segment), keine
Tasten (Enter, Esc, Rücktaste), keinen Doppelklick. Ein Werkzeug, das das braucht, startet beim ersten Klick einen
**Zeichenflächen-Modus** (`ICanvasMode`), der danach Maus und Tasten von den Werkzeugen übernimmt — dasselbe
Muster wie Zuschnitt (`CropMode`) und Pipette (`EyedropperMode`).

**Der Ablauf zur Laufzeit:**

1. Das Werkzeug (`PolygonTool.OnPress`) legt im ersten Klick `vm.BeginCanvasMode(new PolygonMode(...))` an. Ein
   schreibgeschütztes Dokument startet keinen Modus (Statusmeldung, siehe `vm.IsReadOnly`).
2. Solange `vm.CanvasMode` gesetzt ist, leitet `CanvasView` die Maus an den Modus: `OnPress` (beim zweiten Druck eines
   Doppelklicks `OnDoubleClick`), `OnMove` (**mit und ohne** gedrückte Taste), `OnRelease`. Die Überlagerung zeichnet
   `Draw(DrawingContext, CanvasDrawContext)` anstelle der Auswahlgriffe.
3. Tasten: `EditorWindow.OnPreviewKeyDown` gibt dem Modus **alle** Tasten ohne Strg (außer Leertaste, die schiebt
   das Bild) über `OnKeyDown(Key, ModifierKeys)` — der Modus bekommt sie zuerst, und einfache Tasten schalten währenddessen
   keine Werkzeuge um. Strg-Kürzel (Rückgängig, Speichern …) laufen weiter wie sonst.
4. `Cancel()` des Modus wird aufgerufen von: Rückgängig/Wiederholen, Werkzeugwechsel (auch Klick auf das schon
   aktive), Zuschnitt, Fensterschließen und einem neuen Modus (`vm.BeginCanvasMode` bricht den laufenden ab). Der Modus
   beendet sich selbst mit `vm.EndCanvasMode(this)`.

**Die Regel für das Dokument:** der Modus hält seinen Zwischenstand (die Ecken) **außerhalb** des Dokuments und schreibt
erst beim Abschluss, in einer Geste:

```csharp
var polygon = (FreehandObject)vm.CreateObject(toolId);   // Objekt aus den Vorgaben des Werkzeugs
polygon.Points.AddRange(points);
polygon.Closed = true;
vm.BeginGesture();
if (!vm.Mutate(d => d.Objects.Add(polygon))) { vm.EndGesture(); return; }   // false = schreibgeschützt
vm.Select([polygon.Id]);
vm.EndGesture();
```

So ist Abbrechen spurlos (kein Rückgängig-Schritt, kein Dirty-Flag) und das Ergebnis **ein** Rückgängig-Schritt.
Das widerspricht der Regel „nur über `Mutate`" nicht: das Dokument wird nur über `Mutate` geändert.

**Was noch dazugehört:**

- **Bildschirmgrößen statt Bildpixel:** Toleranzen wie „Klick auf die erste Ecke" in Bildschirmpixeln denken und
  durch `vm.ViewScale` teilen (`PolygonMode.CloseDistancePixels`); `context.Scale` in `Draw` ist dieselbe Zahl.
- **Speichern, Kopieren, Übernehmen mitten in der Eingabe:** `EditorViewModel.ClosePolygonInProgress()` (privat)
  schließt ein laufendes Polygon zuerst; hat es weniger als drei Ecken, bleibt es stehen, die Aktion unterbleibt und die
  Statusleiste sagt warum (Entscheidung R30). Ein neuer Modus mit Zwischenstand muss sich dort einhängen, sonst gehen
  Ecken beim Übernehmen verloren.
- **Doppelklick auf einen Auslöser:** schließt der erste Druck den Modus, erreicht der zweite wieder das Werkzeug.
  `PolygonTool` merkt sich dafür Ort und Zeit und ignoriert diesen einen Druck.
- **Umschalt/Strg-Hilfen:** `EditorInput.LineConstraint` fragen (nicht `Keyboard.Modifiers` direkt: nur so lässt sich die Taste im Test
  vorgeben, `EditorInput.Fake`); `DragGeometry.EndPoint(from, to, constraint)` rastet auf 15° (Umschalt) oder legt waagerecht/senkrecht
  (Strg). Das Raster-Einrasten erledigt `CanvasView` schon vor dem Werkzeug (`ICanvasMode.SnapsToGrid` schaltet es für einen Modus ein).
- Das Werkzeug selbst bleibt klein: `CreatePrototype`, `OnPress` startet den Modus, `OnDrag`/`OnRelease` leer. Der Rest
  von Rezept 2 gilt für die **Registrierung** (Schritt 7) und die **Zähltests** (Schritt 8.1); Objekttyp, Maler,
  Treffertest und `ObjectResize` entfallen, wenn das Werkzeug ein vorhandenes Objekt erzeugt (Rezept 4).

---

## 4. Werkzeug mit vorhandenem Objekttyp

Ein Werkzeug darf ein Objekt eines **bestehenden** Typs erzeugen, nur mit anderen Vorgaben oder anderem Ablauf.
Beispiel Polygon: `FreehandObject` mit `closed: true` (der Maler zeichnet gerade Kanten mit Schlusskante, nur Umriss,
ohne Füllung; die Vereinfachung des Freihand-Strichs steckt im `FreehandTool`, nicht im Maler). Es entfallen Schritt
1–5 von Rezept 2 vollständig: kein Format-, Maler-, Treffertest-, `ObjectResize`-Eingriff, keine neue Formatnummer,
alte Dateien laden unverändert. Es bleiben das Werkzeug (Prototyp mit den eigenen Vorgaben), die Zeile in
`ToolRegistry.All`, die Zähltests und die Sichtprüfung.

**Worauf du achten musst:**

- **Vorgaben werden nach Objekt*typ* verglichen, nicht nach Werkzeug-Id** (`ToolDefaults.EditFromSelection` vergleicht
  `GetType()`). Zwei Werkzeuge mit demselben Typ teilen also das Verhalten „Umfärben eines gewählten Objekts ändert
  die Vorgabe des aktiven Werkzeugs": Bei aktivem Polygon-Werkzeug färbt das Umfärben einer gewählten Freihand-Linie
  auch die Polygon-Vorgabe um. Hier unkritisch (bei aktivem Zeichenwerkzeug ist nur das eben gezeichnete Objekt
  gewählt); bei neuen Werkzeugen mit dem Typ bewusst prüfen.
- **Der Typ bestimmt Griffe, Treffertest und Eigenschaften-Leiste** (über `[Capabilities]` an der Klasse). Was du
  für das neue Werkzeug anders brauchst (z. B. Füllung), gehört in den Typ — dann ist es doch Rezept 2.
- **Die Oberfläche kennt das Werkzeug nur über seine Id**: `vm.CreateObject(toolId)` holt den Prototyp des **Werkzeugs**,
  nicht des Typs.

---

## 5. Ein Werkzeug testen (der Testaufbau)

Werkzeugtests liegen in `tests/Spruce.App.Tests/ToolTests.cs`, Klasse `ToolBehaviourTests` (sie fährt das Werkzeug,
**ohne** Fenster). Der Aufbau, den du kopierst:

| Baustein | Was er tut |
|---|---|
| `OnSta(Action)` (privat in `ToolBehaviourTests`; projektweit gibt es `Sta.Run(Action)` in `SettingsPolishTests.cs`) | führt den Test auf einem **STA-Thread** aus. WPF-Eingabeklassen (`Keyboard.Modifiers`) verlangen das; ohne STA bricht der Test mit einer Thread-Ausnahme ab. Jeder Test, der ein Werkzeug anfasst, steht in `OnSta(() => { … })`. |
| `Create(store, id, readOnlyReason)` | baut einen `EditorViewModel` ohne Fenster: `new EditorViewModel(WorkspaceRegistry.DefaultWorkspace, id, store, imagePfad, new SKBitmap(800, 500), new AnnotationDocument(), readOnlyReason, new ToolDefaults("#1F5C3A", 4, ToolRegistry.PrototypeFactories()))`. Der Speicher ist ein `WorkspaceStore` auf einem Wegwerf-Ordner (`TempDirectory.NewPath`). `readOnlyReason` ≠ `null` macht das Dokument schreibgeschützt. |
| `Use(toolId)` | `vm.ActiveTool = vm.Tools.First(t => t.Id == toolId)` |
| `Drag(toolId, pfad…)` | fährt eine Mausgeste: `OnPress` am ersten Punkt, `OnDrag` an jedem weiteren, `OnRelease` am letzten (Bildkoordinaten, `CorePoint`) |
| `Click`, `DoubleClick`, `PressKey` | fahren ein Mehrklick-Werkzeug **so, wie `CanvasView` es tut**: der erste Klick geht an das Werkzeug (das startet den Modus), die folgenden an `vm.CanvasMode` (`OnPress`+`OnRelease`; `OnDoubleClick`; `OnKeyDown`) |
| `UndoDepth()` | zählt die Rückgängig-Stufen (rückgängig bis nichts mehr geht, dann wiederholen) — damit wird „genau **eine** Stufe pro Geste" und „Abbruch hinterlässt keine" geprüft |

Typische Prüfungen eines neuen Werkzeugs: Ziehen erzeugt genau ein Objekt des erwarteten Typs, ausgewählt, mit genau
einer Rückgängig-Stufe; zu kurzes Ziehen erzeugt nichts; `Esc` mitten in der Geste hinterlässt nichts
(`UndoDepth() == 0`, `vm.IsDirty` falsch); die Vorgaben (Farbe, Stärke) kommen vom Prototyp; ein schreibgeschütztes
Dokument bleibt unverändert. Muster: `Ziehen_ErzeugtGenauEinObjekt_EinUndoSchritt_UndWaehltEsAus` und die
`Polygon_…`-Tests.

**Was sich nicht simulieren lässt:**

- **`Keyboard.Modifiers` lässt sich im Test nicht setzen.** Das Rasten/Quadrat mit Umschalt ist auf Werkzeugebene
  daher nicht testbar; die reine Rechnung (`DragGeometry.EndPoint`, `DragGeometry.Box`) hat ihre eigenen Tests in
  `tests/Spruce.Core.Tests/Geometry` und genügt.
- Echte Mausereignisse, `ClickCount`/Doppelklickzeit, Mausrad, Fokus: die Verdrahtung in `CanvasView` und
  `EditorWindow` ist nur von Hand prüfbar (Handprüfliste). Tests rufen `OnDoubleClick` direkt auf.
- Die Überlagerung `ICanvasMode.Draw`, Cursor, Layout: nur über `--debug-render-editor` und das Ansehen des PNG.
- Zwischenablage, Hotkeys, Registry: nie in einem Test anfassen (die Dienste haben Fakes, z. B. `IPrintScreenKey`).

**Weitere Hilfen:** `tests/Spruce.Core.Tests/TestHelpers.cs` (`White`, `Checkerboard`, `Doc(params AnnotationObject[])`),
`TempDirectory.NewPath/Delete` (beide Testprojekte; **jeder** Test, der Dateien anlegt, nimmt diese Klasse und räumt
mit `Delete` auf), `InternalsVisibleTo` für `Spruce.App.Tests` (interne Methoden wie `CaptureFlow.Conclude` sind
testbar). Asynchroner Code des Arbeitsbereichs läuft in Tests auf einem STA-Thread mit Dispatcher
(`WorkspaceGuardTests.OnDispatcher`). Testmethoden dürfen deutsch benannt sein.

---

## 6. Einen bildweiten Effekt hinzufügen

Bildweite Effekte gehören zu `ImageEffects` (Teil des Dokuments, wird mit gespeichert) und wirken **nach** dem
Zeichnen der Annotationen. Beispiel: **Graustufen** (`grayscale`). Das Format bekommt dadurch ein neues
optionales Feld; **keine neue Formatnummer** (`ARCHITECTURE.md` 5.5) — alte Dateien lesen sich mit `false`.

1. **Daten** — `src/Spruce.Core/Annotations/AnnotationDocument.cs`, Klasse `ImageEffects`: Eigenschaft
   hinzufügen **und** an zwei weiteren Stellen derselben Klasse nachtragen, sonst ist der Effekt „nicht
   zurücksetzbar" bzw. gilt als Standard: in `Reset()` (`Grayscale = d.Grayscale;`) und in `Matches(...)`
   (`&& Grayscale == d.Grayscale`; `IsDefault` hängt daran).

   ```csharp
   public bool Grayscale { get; set; }
   ```

2. **Zeichnen** — `src/Spruce.Core/Rendering/ImageEffectsRenderer.cs`: eine Zeile in `Apply` an der Stelle, die
   zur gewünschten Reihenfolge passt (Reihenfolge steht im Klassenkommentar und in `ARCHITECTURE.md` 5.3; die
   Kette läuft über `Replace(old, new)`, das das alte Bild freigibt), und eine Hilfsmethode, die **ein neues**
   `SKBitmap` liefert. Der Kommentar der Klasse nennt die Reihenfolge — mitpflegen.

   ```csharp
   if (effects.Grayscale) current = Replace(current, Grayscale(current));   // z. B. vor "if (torn)"

   static SKBitmap Grayscale(SKBitmap src)
   {
       var result = new SKBitmap(new SKImageInfo(src.Width, src.Height, SKColorType.Rgba8888, SKAlphaType.Premul));
       using var canvas = new SKCanvas(result);
       using var image = SKImage.FromBitmap(src);
       using var filter = SKColorFilter.CreateColorMatrix([
           0.299f, 0.587f, 0.114f, 0, 0,
           0.299f, 0.587f, 0.114f, 0, 0,
           0.299f, 0.587f, 0.114f, 0, 0,
           0, 0, 0, 1, 0]);
       using var paint = new SKPaint { ColorFilter = filter };
       canvas.DrawImage(image, 0, 0, new SKSamplingOptions(), paint);
       return result;
   }
   ```

3. **Oberfläche** — `src/Spruce.App/Editor/EffectsPanelViewModel.cs`: Eigenschaft nach dem Muster der
   vorhandenen (`Change(...)` macht aus der Änderung **eine** Rückgängig-Stufe) **und** ihren Namen in das
   Array `AllProperties` eintragen (sonst aktualisiert Rückgängig/Wiederholen den Schalter nicht).
   `src/Spruce.App/Editor/EffectsPanel.xaml`: das Bedienelement ergänzen (`CheckBox`, Stil `PanelCheck`).

   ```csharp
   public bool Grayscale
   {
       get => Effects.Grayscale;
       set => Change(Effects.Grayscale, value, e => e.Grayscale = value, nameof(Grayscale));
   }
   ```

4. **Tests/Sicht** — Pixeltest in `tests/Spruce.Core.Tests/Rendering/ImageEffectsTests.cs`; Zurücksetzen/`IsDefault`
   in `tests/Spruce.Core.Tests/Annotations/ImageEffectsTests.cs`; Panel mit `--debug-render-editor-effects`
   rendern und ansehen (`EditorDebugRender.ShowEffectsAsync` setzt die gezeigten Werte).

Der Editor-Speicher/„Übernehmen"/Zwischenablage nehmen den Effekt automatisch mit, weil alle drei über
`EditorViewModel.Flatten()` laufen (Annotationen, dann `ImageEffectsRenderer.Apply`).

---

## 7. Eine neue Hotkey-Aktion hinzufügen

Beispiel: **Einstellungen öffnen** (`OpenSettings`). Hotkeys sind eine Liste fester Aktionen (`HotkeyAction`),
keine freie Datenstruktur — dafür bekommt jede Aktion eine Zeile im Einstellungsfenster **automatisch**.

1. `src/Spruce.Core/Settings/HotkeyPlan.cs`: Wert in `enum HotkeyAction` anhängen (`OpenSettings,`).
   Rückfall-Kombinationen gibt es nur für die beiden Aufnahme-Aktionen (`FallbackFor`); jede andere Aktion
   bleibt bei Konflikt unbelegt — so lassen.
2. `src/Spruce.Core/Settings/AppSettings.cs`: `public Hotkey OpenSettings { get; set; } = Hotkey.None;`
   (Vorgabe `None`: Spruce nimmt dem Nutzer keine Kombination weg, `ARCHITECTURE.md` Kapitel 8).
3. `src/Spruce.Core/Settings/HotkeyBindings.cs`: je ein Zweig in `Label` (deutsche Beschriftung), `Get` und `Set`.
   Der Test `GetUndSet_AdressierenJedeAktionEinzeln` läuft über alle Aktionen und fängt Vergessenes.
4. `src/Spruce.App/Hotkeys/HotkeyService.cs`, Methode `Reregister`: die Zeile
   `[HotkeyAction.OpenSettings] = settings.OpenSettings,` im Wörterbuch `requested`. (Fehlt sie, wird die
   Aktion nie registriert — das fängt **kein** Test.)
5. `src/Spruce.App/App.xaml.cs`, Methode `OnHotkey`: ein `case HotkeyAction.OpenSettings: OpenSettings(); break;`
   (Aufnahme-Aktionen gehen über die lokale Variable `flow`, die in `OnHotkey` aus dem Feld `captureFlow` gelesen
   wird; Fenster-Aktionen über die vorhandenen Methoden `OpenWorkspace()` / `OpenSettings()`).
6. Tests: `tests/Spruce.App.Tests/SettingsTests.cs`, `AchtHotkeyZeilen_…` (Klasse `SettingsViewModelTests`), zählt die
   Zeilen (die erwartete Zahl um eins erhöhen). `HotkeyPlanTests` für etwaige Rückfall-Regeln.
7. Das Einstellungsfenster (`SettingsViewModel`: `foreach (var action in Enum.GetValues<HotkeyAction>())`)
   und die Konflikterkennung (`HotkeyBindings.FindConflict`) nehmen die Aktion von selbst auf. Mit
   `--debug-render-settings` ansehen.

---

## 8. Eine neue Einstellung hinzufügen

Beispiel: **`ShowCaptureNote`** (der kleine Hinweis „Aufnahme kopiert" nach der Schnellaufnahme lässt sich
abschalten; Fehlerhinweise bleiben immer).

1. `src/Spruce.Core/Settings/AppSettings.cs`: Eigenschaft mit Vorgabe. Sie landet automatisch in
   `settings.json` (camelCase: `"showCaptureNote": true`); fehlende Felder in alten Dateien bekommen die
   Vorgabe. Bei Zahlen/Texten mit sinnvollem Bereich in `SettingsStore.Sanitize` begrenzen (handbearbeitete Datei!).

   ```csharp
   public bool ShowCaptureNote { get; set; } = true;
   ```

2. `src/Spruce.App/Settings/SettingsViewModel.cs`: Eigenschaft im Abschnitt der passenden Seite
   (`// ---- Aufnahme`, …), nach dem Muster der vorhandenen: Wert setzen, `Raise(nameof(...))`, dann
   **`SaveNow()`** (speichert sofort) — für Schieberegler und Texteingabe stattdessen `SaveSoon()` (bündelt, ca. 400 ms).
   Fehler erscheinen als `SaveError` unten im Fenster.

   ```csharp
   public bool ShowCaptureNote
   {
       get => settings.ShowCaptureNote;
       set
       {
           if (settings.ShowCaptureNote == value) return;
           settings.ShowCaptureNote = value;
           Raise(nameof(ShowCaptureNote));
           SaveNow();
       }
   }
   ```

3. `src/Spruce.App/Settings/SettingsWindow.xaml`: das Bedienelement auf der passenden Seite (`Aufnahme`,
   `Arbeitsbereiche`, `Darstellung`, `System`), z. B. `<CheckBox Content="…" IsChecked="{Binding ShowCaptureNote}" />`.
   UI-Texte Deutsch.
4. **Verbraucher**: dort, wo der Wert wirkt, `AppServices.Settings.ShowCaptureNote` lesen (hier
   `CaptureFlow.Capture`, an der Stelle mit `SafeNotify(message, …)`: nur zeigen, wenn die Einstellung an ist **oder** es ein
   Fehler ist). Die Einstellungen sind **ein** Objekt für die ganze Sitzung (`AppServices.Settings`); das
   Einstellungsfenster ändert genau dieses Objekt, Verbraucher lesen also bei jedem Gebrauch den aktuellen Wert.
5. Tests: Laden/Speichern/Begrenzen in `tests/Spruce.Core.Tests/Settings/SettingsStoreTests.cs`; das
   View-Model in `tests/Spruce.App.Tests/SettingsTests.cs` (Fakes für Registry/Hotkeys vorhanden).
   Rendern mit `--debug-render-settings` und die vier PNGs ansehen.
6. Betrifft die Einstellung die Windows-Registry, nutze das Muster `IRunKey`/`IPrintScreenKey` (Schnittstelle
   in Core bzw. App, echte Klasse, Fake im Test) — und denke an `CLAUDE.md` Regel 13: **nur diese zwei Werte dürfen
   geschrieben werden**, ein dritter braucht eine Entscheidung des Maintainers.

---

## 9. Einen neuen Befehl im Arbeitsbereich-Fenster hinzufügen

Beispiel: **Pfad kopieren** (Pfad des markierten Bildes als Text). Der Arbeitsbereich ist MVVM mit
`RelayCommand`; reine Logik gehört, wenn es sie gibt, nach Core (`Storage/…`) und bekommt dort Tests.

1. `src/Spruce.App/Workspace/WorkspaceViewModel.cs`: `public ICommand CopyPathCommand { get; }`, im Konstruktor
   `CopyPathCommand = new RelayCommand(_ => CopyPath(), HasSelection);` (zweiter Parameter = `CanExecute`),
   und die Methode. Rückmeldung an den Nutzer über `ShowMessage(...)` (Statuszeile des Fensters, **kein Dialog**).

   ```csharp
   private void CopyPath()
   {
       if (SelectedItems().FirstOrDefault() is not { } item) return;
       ShowMessage(Spruce.App.Clipboard.ClipboardService.SetText(item.ImagePath) ? "Pfad kopiert" : "Die Zwischenablage ist gerade nicht verfügbar.");
   }
   ```

   Dateioperationen laufen im Hintergrund (`Task.Run`, siehe `CopyAsync`/`ConfirmDeleteAsync`), die
   Oberfläche wird nur auf dem UI-Thread geändert. Löschen ist zweistufig (`DeleteConfirmation`) und geht in den
   Papierkorb; ein neuer zerstörerischer Befehl muss dasselbe tun. Und: ein Befehl, der eine Aufnahme löscht oder
   umbenennt, muss sie vorher gegen `RefuseWhileInEditor` prüfen (eine im Editor geöffnete Aufnahme bleibt unberührt).
2. `src/Spruce.App/Workspace/WorkspaceWindow.xaml`: Symbolleisten-Knopf (Stil `ToolButton`, Muster: der Knopf
   „Kopieren") und/oder Eintrag im Kontextmenü `TileMenu`:
   `<MenuItem Header="Pfad kopieren" Command="{Binding CopyPathCommand}" InputGestureText="Strg+Umschalt+C" />`.
3. Tastenkürzel: `src/Spruce.App/Workspace/WorkspaceWindow.xaml.cs`, `Tiles_PreviewKeyDown` (gilt nur, solange
   die Liste den Fokus hat). Spezifischere Kombinationen **vor** allgemeineren einordnen
   (`Key.C when ctrl && shift` vor `Key.C when ctrl`; `shift` wie `ctrl` oben in der Methode aus `Keyboard.Modifiers` lesen).
4. Tests: ein Test mit dem Befehl am `WorkspaceViewModel` ist möglich (`WorkspaceGuardTests` in
   `tests/Spruce.App.Tests/DataSafetyTests.cs` fährt das echte View-Model auf einem STA-Thread mit Dispatcher und einem
   `FakeRemover`); was als reine Logik auslagerbar ist, gehört nach Core und wird dort getestet. Dann
   `--debug-render-workspace` rendern und ansehen.
