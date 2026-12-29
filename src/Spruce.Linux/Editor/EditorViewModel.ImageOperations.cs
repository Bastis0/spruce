using System;
using System.IO;
using System.Threading;
using System.Windows.Input;
using SkiaSharp;
using Spruce.Linux.Workspace;
using Spruce.Core.Annotations;
using Spruce.Core.Imaging;
using Spruce.Core.Rendering;
using Spruce.Core.Storage;

namespace Spruce.Linux.Editor;

/// <summary>
/// Image-level operations of the editor window: the canvas modes (crop, colour picker), resetting the crop, the effects
/// panel and "Speichern unter …". The logic of each lives in its own class (<see cref="CropMode"/>, <see cref="EyedropperMode"/>,
/// <see cref="EffectsPanelViewModel"/>); this part only wires them to the view model, its commands and its document.
/// </summary>
public sealed partial class EditorViewModel
{
    private ICanvasMode? canvasMode;
    private EffectsPanelViewModel? effectsPanel;
    private ICommand? beginCropCommand, resetCropCommand, toggleEffectsCommand, saveAsCommand, pickColorCommand, pickScreenColorCommand;

    // ---- canvas modes -----------------------------------------------------------------------------------

    /// <summary>The mode that currently owns mouse and keyboard on the canvas; null when the tools do.</summary>
    public ICanvasMode? CanvasMode => canvasMode;

    public bool IsCropping => canvasMode is CropMode;

    /// <summary>Makes <paramref name="mode"/> the active one; a running mode is cancelled first. Half-typed input is pushed into the model.</summary>
    public void BeginCanvasMode(ICanvasMode mode)
    {
        if (disposed) return;
        FlushPendingInput?.Invoke();
        canvasMode?.Cancel();
        canvasMode = mode;
        AfterModeChanged();
    }

    /// <summary>Called by a mode when it is finished; ignored for a mode that is not the active one any more.</summary>
    public void EndCanvasMode(ICanvasMode mode)
    {
        if (!ReferenceEquals(canvasMode, mode)) return;
        canvasMode = null;
        AfterModeChanged();
    }

    /// <summary>Asks the canvas to paint the overlay again (the pointer or a crop frame moved).</summary>
    public void RedrawOverlay() => OverlayChanged?.Invoke();

    private void AfterModeChanged()
    {
        OnChanged(nameof(CanvasMode));
        OnChanged(nameof(IsCropping));
        OnChanged(nameof(CanResetCrop));
        OverlayChanged?.Invoke();
        RaiseCommands();
    }

    // ---- crop -------------------------------------------------------------------------------------------

    public ICommand BeginCropCommand => beginCropCommand ??= new RelayCommand(_ => BeginCrop(), () => !IsReadOnly);

    public ICommand ResetCropCommand => resetCropCommand ??= new RelayCommand(_ => ResetCrop(), () => CanResetCrop && !IsReadOnly);

    /// <summary>The picture is cropped: a crop frame other than the whole original is stored in the document.</summary>
    public bool CanResetCrop =>
        Document.Crop is { W: > 0, H: > 0 } c && (c.X != 0 || c.Y != 0 || c.W != source.Width || c.H != source.Height);

    public void BeginCrop()
    {
        if (disposed) return;
        if (IsReadOnly)
        {
            StatusMessage = ReadOnlyReason ?? "Schreibgeschützt – nichts kann geändert werden.";
            return;
        }
        RefreshPreview();
        new CropMode().Begin(this);
    }

    /// <summary>"Zuschnitt zurücksetzen": the whole original is back, every object at its original place, as one undo step.</summary>
    public void ResetCrop()
    {
        if (disposed || !CanResetCrop) return;
        canvasMode?.Cancel();
        if (Mutate(d => CropOperation.Reset(d, (source.Width, source.Height))))
            StatusMessage = "Zuschnitt zurückgesetzt";
    }

    // ---- colour picker on the canvas --------------------------------------------------------------------

    public ICommand PickColorCommand => pickColorCommand ??= new RelayCommand(_ => BeginEyedropper(ApplyToCurrentColor), () => !IsReadOnly);

    public ICommand PickScreenColorCommand => pickScreenColorCommand ??= new RelayCommand(_ => EditorLauncher.PickScreenColor?.Invoke());

    /// <summary>Picks a colour from the canvas; <paramref name="apply"/> receives "#RRGGBB" when the user clicks the picture.</summary>
    public void BeginEyedropper(Action<string> apply)
    {
        if (disposed) return;
        RefreshPreview();
        BeginCanvasMode(new EyedropperMode(this, apply));
    }

    /// <summary>The toolbar eyedropper: the picked colour becomes the colour of the selection, else of the active tool.</summary>
    private void ApplyToCurrentColor(string hex)
    {
        if (!ShowColor)
        {
            StatusMessage = $"Farbe {hex} aufgenommen – hier gibt es keine Farbe zu ändern (Objekt oder Werkzeug wählen).";
            return;
        }
        SelectionColor = hex;
        StatusMessage = $"Farbe {hex} übernommen";
    }

    /// <summary>
    /// The colours of the (2 × radius + 1) square of canvas pixels around (x, y), row by row, as 0xAARRGGBB; cells outside
    /// the picture are 0. Null while there is no picture. The picture is the flattened canvas without the image effects.
    /// </summary>
    public uint[]? ReadCanvasColors(int x, int y, int radius)
    {
        if (previewImage is not { } image) return null;
        var size = 2 * radius + 1;
        var result = new uint[size * size];
        for (var row = Math.Max(0, y - radius); row < Math.Min(image.Height, y + radius + 1); row++)
            for (var col = Math.Max(0, x - radius); col < Math.Min(image.Width, x + radius + 1); col++)
                result[(row - (y - radius)) * size + (col - (x - radius))] = (uint)image.GetPixel(col, row); // not premultiplied
        return result;
    }

    // ---- effects panel ----------------------------------------------------------------------------------

    /// <summary>The "Bildeffekte" side panel; created on first use.</summary>
    public EffectsPanelViewModel EffectsPanel => effectsPanel ??= new EffectsPanelViewModel(this);

    public ICommand ToggleEffectsCommand => toggleEffectsCommand ??= new RelayCommand(_ => EffectsPanel.IsOpen = !EffectsPanel.IsOpen);

    /// <summary>A private copy of the source picture for background renders (the editor frees its own on close).</summary>
    internal SKBitmap CopySource() => source.Copy() ?? throw new InvalidOperationException("Das Bild konnte nicht kopiert werden.");

    /// <summary>
    /// Renders the finished picture of a document snapshot for the panel's preview, scaled to at most <paramref name="maxWidth"/>
    /// pixels wide. Runs on a worker thread on the job's own picture copy and snapshot. Null when cancelled.
    /// </summary>
    internal static SKBitmap? RenderEffectsPreview(SKBitmap picture, AnnotationDocument snapshot, int maxWidth, CancellationToken cancel)
    {
        using var annotated = new SkiaAnnotationRenderer().Render(picture, snapshot);
        if (cancel.IsCancellationRequested) return null;
        var flat = ImageEffectsRenderer.Apply(annotated, snapshot.Effects);
        if (cancel.IsCancellationRequested)
        {
            flat.Dispose();
            return null;
        }
        if (flat.Width <= maxWidth) return flat;

        using (flat)
        {
            var info = new SKImageInfo(maxWidth, Math.Max(1, (int)Math.Round(flat.Height * (double)maxWidth / flat.Width)), SKColorType.Rgba8888, SKAlphaType.Premul);
            return flat.Resize(info, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear))
                ?? throw new InvalidOperationException("Die Vorschau konnte nicht verkleinert werden.");
        }
    }

    // ---- Speichern unter --------------------------------------------------------------------------------

    /// <summary>
    /// Asks the user where to export to: gets the suggested file name (the capture id) and returns the chosen full path, or
    /// null when the dialog was cancelled. Set by the window, which owns the system save dialog.
    /// </summary>
    public Func<string, Task<string?>>? RequestSavePath { get; set; }

    /// <summary>Set with the path when the dialog's JPEG type was picked: a name without extension then means JPEG.</summary>
    public bool RequestedJpeg { get; set; }

    /// <summary>The save dialog is open; the window stays open meanwhile, or the chosen path would be lost.</summary>
    public bool IsChoosingPath => askingPath;

    private bool askingPath;

    public ICommand SaveAsCommand => saveAsCommand ??= new RelayCommand(_ => _ = SaveAsAsync());

    /// <summary>"Speichern unter …": exports the finished picture; the capture in the workspace, the dirty flag and the clipboard stay as they are.</summary>
    public async Task SaveAsAsync()
    {
        if (disposed || askingPath || RequestSavePath is null) return; // a second F12 while the dialog is open
        FlushPendingInput?.Invoke();
        string? path;
        try
        {
            askingPath = true;
            RequestedJpeg = false;
            path = await RequestSavePath(Id);
        }
        catch (Exception ex)
        {
            AppLog.Error($"Editor: Speichern-unter-Dialog für {Id} fehlgeschlagen", ex);
            StatusMessage = $"Speichern fehlgeschlagen: {ex.Message}";
            return;
        }
        finally
        {
            askingPath = false;
        }
        if (path is not null) ExportTo(path, RequestedJpeg);
    }

    /// <summary>Writes the flattened picture (annotations and effects): JPEG (quality 92, white background) for .jpg/.jpeg, otherwise PNG at 96 dpi.</summary>
    public bool ExportTo(string path, bool jpegChosen = false)
    {
        if (disposed) return false;
        try
        {
            var extension = Path.GetExtension(path);
            var jpeg = extension.Equals(".jpg", StringComparison.OrdinalIgnoreCase) || extension.Equals(".jpeg", StringComparison.OrdinalIgnoreCase);
            var png = extension.Equals(".png", StringComparison.OrdinalIgnoreCase);
            var appended = !jpeg && !png;
            if (appended)
            {
                jpeg = jpegChosen;
                path += jpeg ? ".jpg" : ".png"; // never picture bytes under a foreign extension
            }
            if (appended && File.Exists(path))
            {
                StatusMessage = $"{Path.GetFileName(path)} gibt es schon – bitte mit der Endung {Path.GetExtension(path)} wählen";
                return false;
            }

            if (Layout is { } layout && ExportTargetGuard.IsProtected(layout, Workspace, Id, path))
            {
                StatusMessage = "Dieser Ort gehört zu Spruce – bitte einen anderen wählen";
                return false;
            }

            using var flat = Flatten();
            if (jpeg) JpegExporter.Write(flat, path);
            else PngExporter.Write(flat, path);
            StatusMessage = appended ? $"Gespeichert unter {path} (Endung {Path.GetExtension(path)} ergänzt)" : $"Gespeichert unter {path}";
            return true;
        }
        catch (Exception ex)
        {
            AppLog.Error($"Editor: {Id} konnte nicht nach {path} exportiert werden", ex);
            StatusMessage = $"Speichern fehlgeschlagen: {ex.Message}";
            return false;
        }
    }
}
