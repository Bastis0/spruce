using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Input;
using SkiaSharp;
using Spruce.Linux.Capture;
using Spruce.Linux.Editor.Tools;
using Spruce.Linux.Workspace;
using Spruce.Core.Annotations;
using Spruce.Core.Editing;
using Spruce.Core.Imaging;
using Spruce.Core.Rendering;
using Spruce.Core.Storage;
using CoreRect = Spruce.Core.Geometry.Rect;
using CorePoint = Spruce.Core.Geometry.Point;

namespace Spruce.Linux.Editor;

/// <summary>
/// Avalonia face of one editor window: wraps the UI-free <see cref="EditSession"/> and adds rendering, zoom, save/copy/commit
/// and the commands. Every change to the document goes through <see cref="Mutate"/>; tools must do the same.
/// The property bar logic lives in EditorViewModel.SelectionProperties.cs.
/// </summary>
public sealed partial class EditorViewModel : INotifyPropertyChanged, IDisposable
{
    public const double MinZoom = 0.05;
    public const double MaxZoom = 8;

    private const double HitTolerancePixels = 5;
    private const double HandleTolerancePixels = 8;
    private const double RotateOffsetPixels = 26;

    private readonly EditSession session;
    private readonly WorkspaceStore store;
    private readonly SKBitmap source;
    private SKBitmap? previewImage;
    private bool previewDirty = true;
    private bool disposed;
    private double zoom = 1;
    private double pixelsPerDip = 1;
    private string statusMessage = "";
    private string cursorText = "";
    private bool lastDirty;
    private CoreRect? rubberBand;

    public EditorViewModel(string workspace, string id, WorkspaceStore store, string imagePath, SKBitmap source,
        AnnotationDocument document, string? readOnlyReason, ToolDefaults defaults)
    {
        Defaults = defaults;
        Workspace = workspace;
        Id = id;
        this.store = store;
        ImagePath = imagePath;
        this.source = source;
        source.SetImmutable(); // nothing ever draws into it: painters and the live view then share its pixels
        ReadOnlyReason = readOnlyReason;
        statusMessage = readOnlyReason ?? "";
        session = new EditSession(document, readOnlyReason is not null);
        Tools = ToolRegistry.CreateTools();
        activeTool = Tools[0];

        UndoCommand = new RelayCommand(_ => Undo(), () => session.CanUndo);
        RedoCommand = new RelayCommand(_ => Redo(), () => session.CanRedo);
        SaveCommand = new RelayCommand(_ => Save(), () => !IsReadOnly);
        CopyToClipboardCommand = new RelayCommand(_ => _ = CopyToClipboardAsync());
        CommitCommand = new RelayCommand(_ => _ = CommitAsync());
        DeleteCommand = new RelayCommand(_ => DeleteSelection(), CanEditSelection);
        DuplicateCommand = new RelayCommand(_ => DuplicateSelection(), CanEditSelection);
        BringToFrontCommand = new RelayCommand(_ => Reorder(Order.ToFront), CanEditSelection);
        SendToBackCommand = new RelayCommand(_ => Reorder(Order.ToBack), CanEditSelection);
        BringForwardCommand = new RelayCommand(_ => Reorder(Order.Forward), CanEditSelection);
        SendBackwardCommand = new RelayCommand(_ => Reorder(Order.Backward), CanEditSelection);
        SetDashCommand = new RelayCommand(p => SelectionDash = Enum.Parse<DashStyle>((string)p!), () => ShowDash);

        RefreshPreview();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>The document changed (or was replaced): the picture must be rendered again.</summary>
    public event Action? DocumentChanged;

    /// <summary>Only selection, rubber band or zoom changed: redraw the overlay, not the picture.</summary>
    public event Action? OverlayChanged;

    /// <summary>The window should close now (Übernehmen finished). It must not ask about unsaved changes.</summary>
    public event Action? CloseRequested;

    /// <summary>Called before save, copy and commit so the window can push half-typed text box input into the model.</summary>
    public Action? FlushPendingInput { get; set; }

    public string Workspace { get; }
    public string Id { get; }
    public string Title => $"Spruce — {Id}.png";
    public string ImagePath { get; }

    /// <summary>Where the workspace files live; "Speichern unter" refuses targets inside it. Null only in tests that do not care.</summary>
    public PathLayout? Layout { get; init; }
    public string? ReadOnlyReason { get; }
    public bool IsReadOnly => session.IsReadOnly;
    public AnnotationDocument Document => session.Document;
    public IReadOnlyList<ITool> Tools { get; }

    /// <summary>The remembered properties of each drawing tool (shared by all editor windows of the session).</summary>
    public ToolDefaults Defaults { get; }

    /// <summary>The drawing grid options (shared by all editor windows once the window set them; a private default until then, e.g. in tests).</summary>
    public GridOptions Grid { get; set; } = new(new Spruce.Core.Settings.AppSettings(), () => { });

    /// <summary>The annotated picture. Owned here and disposed on the next render: whoever shows it converts it right away.</summary>
    public SKBitmap? PreviewImage => previewImage;

    /// <summary>Where Kopieren and Übernehmen put the picture; without one they report the clipboard as unavailable.</summary>
    public IClipboardTarget? Clipboard { get; init; }
    public int ImageWidth { get; private set; }
    public int ImageHeight { get; private set; }
    public string ImageSizeText => $"{ImageWidth} × {ImageHeight} px";

    private ITool activeTool;

    public ITool ActiveTool
    {
        get => activeTool;
        set
        {
            if (value is null) return;
            if (ReferenceEquals(value, activeTool))
            {
                canvasMode?.Cancel(); // clicking the tool that is already active also leaves a crop frame or the colour picker
                return;
            }
            canvasMode?.Cancel(); // picking another tool leaves a crop frame or colour picker
            activeTool = value;
            // A drawing tool shows its own defaults in the property bar, so nothing stays selected.
            if (value.Id != SelectToolId) ClearSelection();
            OnChanged(nameof(ActiveTool));
            RaiseSelectionProperties();
        }
    }

    public const string SelectToolId = "select";

    public void ActivateSelectTool() => ActiveTool = Tools.First(t => t.Id == SelectToolId);

    public bool IsDirty => session.IsDirty;

    public string DirtyText => IsDirty ? "● nicht gespeichert" : "";

    public string StatusMessage
    {
        get => statusMessage;
        set
        {
            if (statusMessage == value) return;
            statusMessage = value;
            OnChanged(nameof(StatusMessage));
        }
    }

    public string CursorText
    {
        get => cursorText;
        private set
        {
            if (cursorText == value) return;
            cursorText = value;
            OnChanged(nameof(CursorText));
        }
    }

    /// <summary>Mouse position over the image in image pixels; null when the pointer is elsewhere.</summary>
    public void SetCursorPosition(CorePoint? p) =>
        CursorText = p is { } q ? $"{(int)Math.Floor(q.X)}, {(int)Math.Floor(q.Y)}" : "";

    /// <summary>
    /// Device pixels per image pixel: 1 (100 %) shows every image pixel on exactly one screen pixel, also on a scaled
    /// monitor. The canvas draws in DIPs with <see cref="ViewScale"/>.
    /// </summary>
    public double Zoom
    {
        get => zoom;
        set
        {
            var clamped = Math.Clamp(value, MinZoom, MaxZoom);
            if (Math.Abs(clamped - zoom) < 1e-9) return;
            zoom = clamped;
            OnChanged(nameof(Zoom));
            OnChanged(nameof(ZoomText));
            OnChanged(nameof(ViewScale));
            OverlayChanged?.Invoke();
        }
    }

    /// <summary>Device pixels per DIP of the monitor the editor is on (1.5 at 150 %). Set by the canvas, also when the window moves to another monitor.</summary>
    public double PixelsPerDip
    {
        get => pixelsPerDip;
        set
        {
            if (!(value > 0) || Math.Abs(value - pixelsPerDip) < 1e-9) return;
            pixelsPerDip = value;
            OnChanged(nameof(PixelsPerDip));
            OnChanged(nameof(ViewScale));
            OverlayChanged?.Invoke();
        }
    }

    /// <summary>
    /// DIPs per image pixel: the one factor between image and view (<see cref="CanvasView.ToView"/>) and for every
    /// on-screen distance (tolerances, drag thresholds, text editor size). <see cref="Zoom"/> divided by <see cref="PixelsPerDip"/>.
    /// </summary>
    public double ViewScale => zoom / pixelsPerDip;

    /// <summary>"150 %" for the zoom box of the status line; accepts "150", "150 %" and "150%".</summary>
    public string ZoomText
    {
        get => $"{Math.Round(Zoom * 100).ToString(CultureInfo.InvariantCulture)} %";
        set
        {
            var digits = new string((value ?? "").Where(char.IsDigit).ToArray());
            if (int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var percent) && percent > 0)
                Zoom = percent / 100.0;
            else
                OnChanged(nameof(ZoomText)); // reject: show the old value again
        }
    }

    // ---- tolerances in image pixels (constant on screen, in DIPs) ----------------------------------------

    public double HitTolerance => HitTolerancePixels / ViewScale;
    public double HandleTolerance => HandleTolerancePixels / ViewScale;
    public double HandleRotateOffset => RotateOffsetPixels / ViewScale;

    // ---- commands ---------------------------------------------------------------------------------------

    public ICommand UndoCommand { get; }
    public ICommand RedoCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand CopyToClipboardCommand { get; }
    public ICommand CommitCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand DuplicateCommand { get; }
    public ICommand BringToFrontCommand { get; }
    public ICommand SendToBackCommand { get; }
    public ICommand BringForwardCommand { get; }
    public ICommand SendBackwardCommand { get; }
    public ICommand SetDashCommand { get; }

    private bool CanEditSelection() => session.SelectedIds.Count > 0 && !IsReadOnly;

    // ---- selection --------------------------------------------------------------------------------------

    public IReadOnlyList<string> SelectedIds => session.SelectedIds;

    /// <summary>The single selected object's id; null when nothing or several objects are selected.</summary>
    public string? SelectedId => session.SelectedIds.Count == 1 ? session.SelectedIds[0] : null;

    /// <summary>The selected objects in drawing order.</summary>
    public IReadOnlyList<AnnotationObject> SelectedObjects => session.SelectedObjects;

    public CoreRect? RubberBand
    {
        get => rubberBand;
        set
        {
            if (rubberBand == value) return;
            rubberBand = value;
            OverlayChanged?.Invoke();
        }
    }

    public bool IsSelected(string id) => session.IsSelected(id);

    public void Select(IEnumerable<string> ids) => AfterSelection(session.Select(ids));

    public void ToggleSelection(string id) => AfterSelection(session.Toggle(id));

    public void ClearSelection() => AfterSelection(session.Clear());

    public void SelectAll() => AfterSelection(session.SelectAll());

    private void AfterSelection(bool changed)
    {
        if (!changed) return;
        OnChanged(nameof(SelectedId));
        RaiseSelectionProperties();
        OverlayChanged?.Invoke();
        RaiseCommands();
    }

    // ---- the one way to change the document ---------------------------------------------------------------

    /// <summary>
    /// Pushes the undo snapshot, applies <paramref name="change"/> and requests a redraw (see <see cref="EditSession.Mutate"/>).
    /// Returns false when nothing was changed: read-only document or closed window.
    /// </summary>
    public bool Mutate(Action<AnnotationDocument> change, string? coalesceKey = null)
    {
        if (disposed || !session.Mutate(change, coalesceKey)) return false;
        AfterChange();
        return true;
    }

    /// <summary>Start of a mouse gesture: all <see cref="Mutate"/> calls until <see cref="EndGesture"/> are one undo step.</summary>
    public void BeginGesture()
    {
        session.BeginGesture();
        SetGestureActive(true);
    }

    public void EndGesture()
    {
        session.EndGesture();
        SetGestureActive(false);
    }

    /// <summary>Between <see cref="BeginGesture"/> and its end; the canvas then draws only what is on screen.</summary>
    public bool IsGestureActive { get; private set; }

    private void SetGestureActive(bool active)
    {
        if (IsGestureActive == active) return;
        IsGestureActive = active;
        OnChanged(nameof(IsGestureActive));
    }

    /// <summary>Aborts the running gesture (Esc while dragging): the document is as before it, no undo step is left.</summary>
    public void CancelGesture()
    {
        if (disposed) return;
        session.CancelGesture();
        AfterChange();
        SetGestureActive(false);
    }

    /// <summary>A new object with the active tool's remembered properties; add it to the document with <see cref="Mutate"/>.</summary>
    public AnnotationObject CreateObject(string toolId) => Defaults.CreateObject(toolId);

    /// <summary>Asks the window to open the in-place text editor over an object; false when nobody can (the caller must then end its gesture).</summary>
    public bool RequestTextEdit(string objectId, bool isNew)
    {
        if (IsReadOnly)
        {
            StatusMessage = ReadOnlyReason ?? "Schreibgeschützt – nichts kann geändert werden.";
            return false;
        }
        if (TextEditRequested is null) return false;
        TextEditRequested(objectId, isNew);
        return true;
    }

    /// <summary>The in-place text editor should open for the object (id) – new objects are still inside the creating gesture.</summary>
    public event Action<string, bool>? TextEditRequested;

    private void AfterChange()
    {
        previewDirty = true;
        if (lastDirty != IsDirty)
        {
            lastDirty = IsDirty;
            OnChanged(nameof(IsDirty));
            OnChanged(nameof(DirtyText));
        }
        OnChanged(nameof(SelectedId));
        RaiseSelectionProperties();
        DocumentChanged?.Invoke();
        RaiseCommands();
    }

    private void MarkSaved()
    {
        session.MarkSaved();
        AfterChangeFlagsOnly();
    }

    private void AfterChangeFlagsOnly()
    {
        lastDirty = IsDirty;
        OnChanged(nameof(IsDirty));
        OnChanged(nameof(DirtyText));
    }

    public void Undo()
    {
        if (disposed) return;
        canvasMode?.Cancel(); // a crop frame would be out of date after the step back
        if (session.Undo()) AfterChange();
    }

    public void Redo()
    {
        if (disposed) return;
        canvasMode?.Cancel();
        if (session.Redo()) AfterChange();
    }

    // ---- object operations ------------------------------------------------------------------------------

    public void DeleteSelection()
    {
        if (session.SelectedIds.Count == 0) return;
        var ids = session.SelectedIds.ToHashSet();
        Mutate(d => StepOrder.Remove(d, ids));
    }

    public void DuplicateSelection()
    {
        var selected = SelectedObjects;
        if (selected.Count == 0 || IsReadOnly) return;

        // A JSON round trip is the deep copy; the copies get fresh ids and sit 10 px down and right on top.
        var scratch = new AnnotationDocument();
        scratch.Objects.AddRange(selected);
        var copies = AnnotationJson.Deserialize(AnnotationJson.Serialize(scratch)).Objects;
        foreach (var copy in copies)
        {
            copy.Id = Guid.NewGuid().ToString("N")[..8];
            copy.Translate(10, 10);
            if (copy is StepObject step) step.ContinueAt = null; // the copy counts on, it is no second jump to the same number
        }
        Mutate(d => d.Objects.AddRange(copies));
        Select(copies.Select(c => c.Id));
    }

    public void Nudge(double dx, double dy)
    {
        if (session.SelectedIds.Count == 0) return;
        var ids = session.SelectedIds.ToHashSet();
        Mutate(d =>
        {
            foreach (var o in d.Objects.Where(o => ids.Contains(o.Id))) o.Translate(dx, dy);
        }, "nudge");
    }

    private enum Order { ToFront, ToBack, Forward, Backward }

    private void Reorder(Order order)
    {
        if (session.SelectedIds.Count == 0) return;
        var ids = session.SelectedIds.ToHashSet();
        Mutate(d => StepOrder.KeepJumps(d, () =>
        {
            var list = d.Objects;
            switch (order)
            {
                case Order.ToFront:
                    var front = list.Where(o => ids.Contains(o.Id)).ToList();
                    list.RemoveAll(o => ids.Contains(o.Id));
                    list.AddRange(front);
                    break;
                case Order.ToBack:
                    var back = list.Where(o => ids.Contains(o.Id)).ToList();
                    list.RemoveAll(o => ids.Contains(o.Id));
                    list.InsertRange(0, back);
                    break;
                case Order.Forward:
                    for (var i = list.Count - 2; i >= 0; i--)
                        if (ids.Contains(list[i].Id) && !ids.Contains(list[i + 1].Id))
                            (list[i], list[i + 1]) = (list[i + 1], list[i]);
                    break;
                case Order.Backward:
                    for (var i = 1; i < list.Count; i++)
                        if (ids.Contains(list[i].Id) && !ids.Contains(list[i - 1].Id))
                            (list[i], list[i - 1]) = (list[i - 1], list[i]);
                    break;
            }
        }));
    }

    // ---- preview ----------------------------------------------------------------------------------------

    /// <summary>
    /// Renders the annotated image WITHOUT the image-wide effects, so canvas coordinates map 1:1 onto it.
    /// Does nothing when the document did not change since the last call, or after the window was closed.
    /// </summary>
    public void RenderView(SKBitmap target, float scale, float offsetX, float offsetY)
    {
        if (!disposed) new SkiaAnnotationRenderer().RenderView(source, Document, target, scale, offsetX, offsetY);
    }

    public void RefreshPreview()
    {
        if (disposed || !previewDirty) return;
        previewDirty = false;
        try
        {
            var rendered = new SkiaAnnotationRenderer().Render(source, Document);
            previewImage?.Dispose();
            previewImage = rendered;
            if (ImageWidth != rendered.Width || ImageHeight != rendered.Height)
            {
                ImageWidth = rendered.Width;
                ImageHeight = rendered.Height;
                OnChanged(nameof(ImageSizeText));
            }
            OnChanged(nameof(PreviewImage));
        }
        catch (Exception ex)
        {
            AppLog.Error($"Editor: Vorschau für {Id} konnte nicht gezeichnet werden", ex);
            StatusMessage = "Das Bild konnte nicht gezeichnet werden – Details in spruce.log";
        }
    }

    // ---- save, copy, commit -----------------------------------------------------------------------------

    /// <summary>
    /// Save, copy and Übernehmen take a polygon in progress along: it is closed first. With fewer than three corners it
    /// cannot be closed; it then stays in progress, the status line says so and the caller must stop (false).
    /// </summary>
    private bool ClosePolygonInProgress() => canvasMode is not PolygonMode polygon || polygon.Commit();

    /// <summary>The finished picture: annotations plus image-wide effects.</summary>
    private SKBitmap Flatten()
    {
        using var annotated = new SkiaAnnotationRenderer().Render(source, Document);
        return ImageEffectsRenderer.Apply(annotated, Document.Effects);
    }

    public bool Save()
    {
        if (disposed) return false;
        FlushPendingInput?.Invoke();
        if (!ClosePolygonInProgress()) return false;
        if (IsReadOnly)
        {
            StatusMessage = "Schreibgeschützt – nichts gespeichert.";
            return false;
        }
        try
        {
            using var flat = Flatten();
            return SaveFlattened(PngExporter.Encode(flat));
        }
        catch (Exception ex)
        {
            return ReportSaveFailure(ex);
        }
    }

    /// <summary>Saves the already encoded finished picture (encoded once, also used for the clipboard).</summary>
    private bool SaveFlattened(byte[] png)
    {
        try
        {
            store.SaveEdited(Id, Document, png);
        }
        catch (Exception ex)
        {
            return ReportSaveFailure(ex);
        }
        MarkSaved();
        StatusMessage = "Gespeichert";
        RaiseWorkspaceChanged();
        return true;
    }

    /// <summary>Telling the workspace window is a courtesy: when that fails the save still counts.</summary>
    private static void RaiseWorkspaceChanged()
    {
        try
        {
            WorkspaceEvents.RaiseChanged();
        }
        catch (Exception ex)
        {
            AppLog.Error("Editor: Arbeitsbereich konnte nicht benachrichtigt werden", ex);
        }
    }

    private bool ReportSaveFailure(Exception ex)
    {
        AppLog.Error($"Editor: {Id} konnte nicht gespeichert werden", ex);
        StatusMessage = $"Speichern fehlgeschlagen: {ex.Message}";
        return false;
    }

    /// <summary>
    /// Ctrl+C / "Kopieren": the flattened image goes to the clipboard. Unsaved changes are saved first, so the file
    /// reference that goes along with the picture shows the same image. If that save fails (file locked), the picture is
    /// still copied, without the file reference, and the status line says so.
    /// </summary>
    public async Task CopyToClipboardAsync()
    {
        if (disposed) return;
        FlushPendingInput?.Invoke();
        if (!ClosePolygonInProgress()) return;
        try
        {
            using var flat = Flatten();
            var png = PngExporter.Encode(flat); // once, for the file and the clipboard
            var saveFailed = false;
            if (IsDirty && !IsReadOnly) saveFailed = !SaveFlattened(png);
            var failure = StatusMessage;
            var copied = await SetClipboardAsync(png, saveFailed ? null : ImagePath);
            if (disposed) return;
            StatusMessage = !copied ? "Die Zwischenablage ist gerade nicht verfügbar."
                : saveFailed ? $"Kopiert, aber nicht gespeichert – {failure}"
                : "In die Zwischenablage kopiert";
        }
        catch (Exception ex)
        {
            AppLog.Error($"Editor: {Id} konnte nicht kopiert werden", ex);
            StatusMessage = $"Kopieren fehlgeschlagen: {ex.Message}";
        }
    }

    /// <summary>
    /// "Übernehmen": save, put the flattened image on the clipboard, close. A failed save keeps the window open; a failed
    /// clipboard does not stop saving and closing, it is reported as a note next to the tray instead.
    /// </summary>
    public async Task CommitAsync()
    {
        if (disposed) return;
        FlushPendingInput?.Invoke();
        if (!ClosePolygonInProgress()) return;
        try
        {
            using var flat = Flatten();
            var png = PngExporter.Encode(flat); // once, for the file and the clipboard
            if (!IsReadOnly && !SaveFlattened(png)) return;

            // start the copy, close at once, report afterwards: nothing edited after this moment can get lost
            var copying = SetClipboardAsync(png, ImagePath);
            CloseRequested?.Invoke();
            if (!await copying)
            {
                AppLog.Write($"Editor: {Id} gespeichert, aber nicht in die Zwischenablage gelegt.");
                EditorLauncher.Notify?.Invoke("Bild gespeichert – Zwischenablage nicht verfügbar");
            }
        }
        catch (Exception ex)
        {
            AppLog.Error($"Editor: Übernehmen für {Id} fehlgeschlagen", ex);
            StatusMessage = $"Übernehmen fehlgeschlagen: {ex.Message}";
        }
    }

    private async Task<bool> SetClipboardAsync(byte[] png, string? filePath)
    {
        try
        {
            return Clipboard is { } clipboard && await clipboard.SetCaptureAsync(png, filePath);
        }
        catch (Exception ex)
        {
            AppLog.Error($"Editor: Zwischenablage für {Id} fehlgeschlagen", ex);
            return false;
        }
    }

    // ---- loading ----------------------------------------------------------------------------------------

    /// <summary>
    /// Opens a capture for editing: creates .src.png and the JSON sidecar on the first edit. When the sidecar cannot be
    /// read (bad content, locked, unreadable) the flattened workspace PNG is shown read-only — never the unannotated
    /// original, which Copy/Übernehmen would otherwise hand out — and the sidecar is never touched.
    /// </summary>
    public static EditorViewModel Load(PathLayout layout, string workspace, string id, ToolDefaults defaults, IClipboardTarget? clipboard = null)
    {
        var store = new WorkspaceStore(layout, workspace);
        var imagePath = layout.ImagePath(workspace, id);
        AnnotationDocument document;
        string? readOnlyReason = null;
        string sourcePath;
        try
        {
            document = store.GetOrCreateSidecar(id);
            sourcePath = layout.OriginalPath(workspace, id);
            if (!File.Exists(sourcePath))
            {
                readOnlyReason = "Das Originalbild (.src.png) fehlt – nur Ansicht, nichts wird überschrieben.";
                sourcePath = imagePath;
                document = new AnnotationDocument();
            }
        }
        catch (Exception ex) when (ex is UnsupportedFormatException or IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            AppLog.Error($"Editor: Annotationsdatei von {id} nicht lesbar", ex);
            readOnlyReason = LoadFailureReason(ex, File.Exists(layout.SidecarPath(workspace, id)));
            document = new AnnotationDocument();
            sourcePath = imagePath; // the finished picture: with the document unreadable, the original would lose the annotations
        }

        var bitmap = SKBitmap.Decode(File.ReadAllBytes(sourcePath))
            ?? throw new InvalidDataException($"Das Bild {Path.GetFileName(sourcePath)} konnte nicht gelesen werden.");
        return new EditorViewModel(workspace, id, store, imagePath, bitmap, document, readOnlyReason, defaults) { Layout = layout, Clipboard = clipboard };
    }

    /// <summary>
    /// The status text when <see cref="Load"/> had to fall back to read-only. With an existing sidecar the failure was reading it;
    /// without one it was creating the original (.src.png) or writing the first sidecar (read-only folder, locked PNG).
    /// </summary>
    internal static string LoadFailureReason(Exception ex, bool sidecarExists)
    {
        if (ex is UnsupportedFormatException) return $"{ex.Message} Das Bild wird nur angezeigt, die Datei bleibt unverändert.";
        return sidecarExists
            ? $"Die Annotationsdatei ist nicht zugänglich ({ex.Message}). Das Bild wird nur angezeigt, die Datei bleibt unverändert."
            : $"Der Spruce-Ordner ist schreibgeschützt oder eine Datei ist gesperrt – Anzeige nur zum Lesen ({ex.Message}).";
    }

    /// <summary>After this the view model ignores everything (queued renders, late key presses) and the source bitmap is freed.</summary>
    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        canvasMode?.Cancel();
        effectsPanel?.Dispose(); // waits for a preview render that still reads the source picture
        previewImage?.Dispose();
        previewImage = null;
        source.Dispose();
    }

    /// <summary>Buttons ask again whether they are enabled (Avalonia does not do that by itself).</summary>
    private void RaiseCommands()
    {
        foreach (var command in new[]
        {
            UndoCommand, RedoCommand, SaveCommand, CopyToClipboardCommand, CommitCommand, DeleteCommand, DuplicateCommand,
            BringToFrontCommand, SendToBackCommand, BringForwardCommand, SendBackwardCommand, SetDashCommand,
            beginCropCommand, resetCropCommand, toggleEffectsCommand, saveAsCommand, pickColorCommand, pickScreenColorCommand,
        })
            (command as RelayCommand)?.RaiseCanExecuteChanged();
    }

    private void OnChanged(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
