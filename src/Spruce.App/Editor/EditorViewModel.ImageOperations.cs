using System;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SkiaSharp;
using Spruce.App.Imaging;
using Spruce.App.Workspace;
using Spruce.Core.Annotations;
using Spruce.Core.Imaging;
using Spruce.Core.Rendering;
using Spruce.Core.Storage;

namespace Spruce.App.Editor;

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
        CommandManager.InvalidateRequerySuggested();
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
        int x0 = Math.Max(0, x - radius), y0 = Math.Max(0, y - radius);
        int x1 = Math.Min(image.PixelWidth, x + radius + 1), y1 = Math.Min(image.PixelHeight, y + radius + 1);
        if (x1 <= x0 || y1 <= y0) return result;

        var width = x1 - x0;
        var pixels = new byte[width * (y1 - y0) * 4];
        var straight = new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0); // un-premultiplies, so the hex value is the true colour
        straight.CopyPixels(new Int32Rect(x0, y0, width, y1 - y0), pixels, width * 4, 0);
        for (var row = y0; row < y1; row++)
        {
            for (var col = x0; col < x1; col++)
            {
                var i = ((row - y0) * width + (col - x0)) * 4;
                result[(row - (y - radius)) * size + (col - (x - radius))] =
                    (uint)(pixels[i + 3] << 24 | pixels[i + 2] << 16 | pixels[i + 1] << 8 | pixels[i]);
            }
        }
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
    internal static BitmapSource? RenderEffectsPreview(SKBitmap picture, AnnotationDocument snapshot, int maxWidth, CancellationToken cancel)
    {
        using var annotated = new SkiaAnnotationRenderer().Render(picture, snapshot);
        if (cancel.IsCancellationRequested) return null;
        using var flat = ImageEffectsRenderer.Apply(annotated, snapshot.Effects);
        if (cancel.IsCancellationRequested) return null;
        if (flat.Width <= maxWidth) return BitmapInterop.ToBitmapSource(flat);

        var info = new SKImageInfo(maxWidth, Math.Max(1, (int)Math.Round(flat.Height * (double)maxWidth / flat.Width)), SKColorType.Rgba8888, SKAlphaType.Premul);
        using var scaled = flat.Resize(info, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear))
            ?? throw new InvalidOperationException("Die Vorschau konnte nicht verkleinert werden.");
        return BitmapInterop.ToBitmapSource(scaled);
    }

    // ---- Speichern unter --------------------------------------------------------------------------------

    /// <summary>
    /// Asks the user where to export to: gets the suggested file name (the capture id) and returns the chosen full path, or
    /// null when the dialog was cancelled. Set by the window, which owns the system save dialog.
    /// </summary>
    public Func<string, string?>? RequestSavePath { get; set; }

    public ICommand SaveAsCommand => saveAsCommand ??= new RelayCommand(_ => SaveAs());

    /// <summary>"Speichern unter …": exports the finished picture; the capture in the workspace, the dirty flag and the clipboard stay as they are.</summary>
    public void SaveAs()
    {
        if (disposed) return;
        FlushPendingInput?.Invoke();
        string? path;
        try
        {
            path = RequestSavePath?.Invoke(Id);
        }
        catch (Exception ex)
        {
            AppLog.Error($"Editor: Speichern-unter-Dialog für {Id} fehlgeschlagen", ex);
            StatusMessage = $"Speichern fehlgeschlagen: {ex.Message}";
            return;
        }
        if (path is not null) ExportTo(path);
    }

    /// <summary>Writes the flattened picture (annotations and effects): JPEG (quality 92, white background) for .jpg/.jpeg, otherwise PNG at 96 dpi.</summary>
    public bool ExportTo(string path)
    {
        if (disposed) return false;
        try
        {
            var extension = Path.GetExtension(path);
            var jpeg = extension.Equals(".jpg", StringComparison.OrdinalIgnoreCase) || extension.Equals(".jpeg", StringComparison.OrdinalIgnoreCase);
            var png = extension.Equals(".png", StringComparison.OrdinalIgnoreCase);
            var appended = !jpeg && !png;
            if (appended) path += ".png"; // never PNG bytes under a foreign extension

            if (Layout is { } layout && ExportTargetGuard.IsProtected(layout, Workspace, Id, path))
            {
                StatusMessage = "Dieser Ort gehört zu Spruce – bitte einen anderen wählen";
                return false;
            }

            using var flat = Flatten();
            if (jpeg) JpegExporter.Write(flat, path);
            else PngExporter.Write(flat, path);
            StatusMessage = appended ? $"Gespeichert unter {path} (Endung .png ergänzt)" : $"Gespeichert unter {path}";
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
