using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using Spruce.Linux.Workspace;
using SkiaSharp;
using Spruce.Core.Annotations;

namespace Spruce.Linux.Editor;

/// <summary>
/// The "Bildeffekte" side panel: edits <see cref="AnnotationDocument.Effects"/> through <see cref="EditorViewModel.Mutate"/>
/// (a slider drag is one undo step: all changes of one property within a second share the step, like in the property bar) and
/// shows a live preview of the finished picture. The preview is rendered 150 ms after the last change on a worker thread
/// from a copy of the document; a render that is overtaken is cancelled and its bitmaps are disposed.
/// The canvas itself never shows the effects, so coordinates stay 1:1.
/// </summary>
public sealed class EffectsPanelViewModel : INotifyPropertyChanged, IDisposable
{
    public const int DebounceMilliseconds = 150;
    public const int PreviewMaxWidth = 640;
    private const int MaxResizeWidth = 20000;

    // The slider ranges of EffectsPanel.xaml; the setters clamp to the very same values.
    public const double MinBorderWidth = 1, MaxBorderWidth = 20;
    public const double MinCornerRadius = 0, MaxCornerRadius = 60;
    public const double MinMargin = 0, MaxMargin = 100;
    public const double MinWatermarkOpacityPercent = 0, MaxWatermarkOpacityPercent = 100;
    public const double MinWatermarkFontSize = 8, MaxWatermarkFontSize = 96;

    public sealed record Option<T>(T Value, string Caption);

    public static readonly IReadOnlyList<Option<BorderStyle>> BorderStyles =
    [
        new(BorderStyle.None, "Kein"), new(BorderStyle.Simple, "Einfach"), new(BorderStyle.Shadowed, "Mit Schatten"), new(BorderStyle.Torn, "Zerschlissen"),
    ];

    public static readonly IReadOnlyList<Option<WatermarkPosition>> WatermarkPositions =
    [
        new(WatermarkPosition.TopLeft, "Oben links"), new(WatermarkPosition.TopRight, "Oben rechts"),
        new(WatermarkPosition.BottomLeft, "Unten links"), new(WatermarkPosition.BottomRight, "Unten rechts"),
        new(WatermarkPosition.Center, "Mitte"),
    ];

    private static readonly WatermarkSettings WatermarkDefaults = new();

    private readonly EditorViewModel vm;
    private readonly object renderLock = new();
    private SKBitmap? sourceCopy; // the renders' own copy of the picture; freed when the panel and the last job let go
    private int sourceRefs;
    private bool isOpen;
    private bool disposed;
    private bool refreshing; // true while the controls are re-read from the model: they may echo values back, which are no edits
    private CancellationTokenSource? renderCancel;
    private Task renderTask = Task.CompletedTask;
    private SKBitmap? previewImage;
    private string previewStatus = "";

    public EffectsPanelViewModel(EditorViewModel editor)
    {
        vm = editor;
        vm.DocumentChanged += OnDocumentChanged;
        ResetCommand = new RelayCommand(_ => ResetAll(), () => !vm.IsReadOnly && !Effects.IsDefault);
        RotateLeftCommand = new RelayCommand(_ => Rotate(-90), () => !vm.IsReadOnly);
        RotateRightCommand = new RelayCommand(_ => Rotate(90), () => !vm.IsReadOnly);
        CloseCommand = new RelayCommand(_ => IsOpen = false);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Test seam: runs on the worker thread right before a render starts, so a test can hold a render in progress.</summary>
    public Action? RenderGate { get; set; }

    /// <summary>True once the renders' private copy of the picture has been freed.</summary>
    public bool SourceCopyFreed { get; private set; }

    public ICommand ResetCommand { get; }
    public ICommand RotateLeftCommand { get; }
    public ICommand RotateRightCommand { get; }
    public ICommand CloseCommand { get; }

    private ImageEffects Effects => vm.Document.Effects;

    public bool IsReadOnly => vm.IsReadOnly;

    public bool IsOpen
    {
        get => isOpen;
        set
        {
            if (isOpen == value || disposed) return;
            isOpen = value;
            OnChanged(nameof(IsOpen));
            if (value) SchedulePreview();
            else CancelRender();
        }
    }

    // ---- preview ----------------------------------------------------------------------------------------

    /// <summary>Owned here and disposed on the next preview: whoever shows it converts it right away.</summary>
    public SKBitmap? PreviewImage => previewImage;

    /// <summary>Empty, or why there is no preview.</summary>
    public string PreviewStatus => previewStatus;

    /// <summary>Completes when the preview of the latest change is rendered (or failed, or the panel was closed).</summary>
    public Task PreviewIdle => renderTask;

    private void OnDocumentChanged()
    {
        RefreshAll();
        if (isOpen) SchedulePreview();
    }

    private void SchedulePreview()
    {
        if (disposed) return;
        // The copy is made here, on the UI thread, so that the worker never reads the live document.
        AnnotationDocument snapshot;
        try
        {
            snapshot = AnnotationJson.Deserialize(AnnotationJson.Serialize(vm.Document));
        }
        catch (Exception ex)
        {
            AppLog.Error("Editor: Vorschau der Bildeffekte konnte nicht vorbereitet werden", ex);
            SetPreview(null, "Vorschau nicht möglich");
            return;
        }

        // Every job holds a reference to a private copy of the source picture (made once), so the editor can free its own
        // bitmap at any time without waiting for a render, and a render can never read freed memory.
        var picture = AcquireSource();
        CancellationTokenSource cancel;
        lock (renderLock)
        {
            renderCancel?.Cancel();
            renderCancel = cancel = new CancellationTokenSource();
        }
        renderTask = RenderAsync(picture, snapshot, cancel);
    }

    private SKBitmap AcquireSource()
    {
        // Only the UI thread creates the copy, so checking first and copying outside the lock is safe.
        bool missing;
        lock (renderLock) missing = sourceCopy is null;
        var created = missing ? vm.CopySource() : null;
        lock (renderLock)
        {
            if (created is not null)
            {
                sourceCopy = created;
                sourceRefs = 1; // the panel's own reference, released by Dispose
            }
            sourceRefs++;
            return sourceCopy!;
        }
    }

    private void ReleaseSource()
    {
        SKBitmap? toFree = null;
        lock (renderLock)
        {
            if (--sourceRefs == 0)
            {
                toFree = sourceCopy;
                sourceCopy = null;
            }
        }
        if (toFree is null) return;
        toFree.Dispose();
        SourceCopyFreed = true;
    }

    private async Task RenderAsync(SKBitmap picture, AnnotationDocument snapshot, CancellationTokenSource cancelSource)
    {
        var cancel = cancelSource.Token;
        try
        {
            await Task.Delay(DebounceMilliseconds, cancel);
            if (cancel.IsCancellationRequested || disposed) return; // the continuation may run after a newer change or the dispose
            var image = await Task.Run(() =>
            {
                RenderGate?.Invoke();
                return cancel.IsCancellationRequested ? null : EditorViewModel.RenderEffectsPreview(picture, snapshot, PreviewMaxWidth, cancel);
            }, CancellationToken.None);
            if (cancel.IsCancellationRequested || disposed)
            {
                image?.Dispose();
                return;
            }
            SetPreview(image, "");
        }
        catch (OperationCanceledException)
        {
            // overtaken by a newer change: nothing to show
        }
        catch (Exception ex)
        {
            if (cancel.IsCancellationRequested) return;
            AppLog.Error("Editor: Vorschau der Bildeffekte fehlgeschlagen", ex);
            SetPreview(null, "Vorschau nicht möglich – Details in spruce.log");
        }
        finally
        {
            ReleaseSource();
            lock (renderLock)
            {
                if (ReferenceEquals(renderCancel, cancelSource)) renderCancel = null;
            }
            cancelSource.Dispose();
        }
    }

    private void SetPreview(SKBitmap? image, string status)
    {
        previewImage?.Dispose();
        previewImage = image;
        previewStatus = status;
        OnChanged(nameof(PreviewImage));
        OnChanged(nameof(PreviewStatus));
    }

    private void CancelRender()
    {
        lock (renderLock)
        {
            renderCancel?.Cancel(); // the job disposes its own source when it ends
        }
    }

    // ---- border and shape -------------------------------------------------------------------------------

    public BorderStyle BorderStyle
    {
        get => Effects.Border;
        set => Change(Effects.Border, value, e => e.Border = value, nameof(BorderStyle));
    }

    public string BorderColor
    {
        get => Effects.BorderColor;
        set
        {
            if (IsHexColor(value)) Change(Effects.BorderColor, value.ToUpperInvariant(), e => e.BorderColor = value.ToUpperInvariant(), nameof(BorderColor));
            else OnChanged(nameof(BorderColor));
        }
    }

    public double BorderWidth
    {
        get => Effects.BorderWidth;
        set
        {
            if (IsEcho(value, Effects.BorderWidth, MinBorderWidth, MaxBorderWidth)) return;
            var v = ClampInt(value, MinBorderWidth, MaxBorderWidth); Change(Effects.BorderWidth, v, e => e.BorderWidth = v, nameof(BorderWidth));
        }
    }

    public bool Shadow
    {
        get => Effects.Shadow;
        set => Change(Effects.Shadow, value, e => e.Shadow = value, nameof(Shadow));
    }

    public double CornerRadius
    {
        get => Effects.CornerRadius;
        set
        {
            if (IsEcho(value, Effects.CornerRadius, MinCornerRadius, MaxCornerRadius)) return;
            var v = ClampInt(value, MinCornerRadius, MaxCornerRadius); Change(Effects.CornerRadius, v, e => e.CornerRadius = v, nameof(CornerRadius));
        }
    }

    public bool TornEdges
    {
        get => Effects.TornEdges;
        set => Change(Effects.TornEdges, value, e => e.TornEdges = value, nameof(TornEdges));
    }

    public bool Reflection
    {
        get => Effects.Reflection;
        set => Change(Effects.Reflection, value, e => e.Reflection = value, nameof(Reflection));
    }

    // ---- margin and watermark ---------------------------------------------------------------------------

    public double Margin
    {
        get => Effects.Margin;
        set
        {
            if (IsEcho(value, Effects.Margin, MinMargin, MaxMargin)) return;
            var v = ClampInt(value, MinMargin, MaxMargin); Change(Effects.Margin, v, e => e.Margin = v, nameof(Margin));
        }
    }

    public string MarginColor
    {
        get => Effects.MarginColor;
        set
        {
            if (IsHexColor(value)) Change(Effects.MarginColor, value.ToUpperInvariant(), e => e.MarginColor = value.ToUpperInvariant(), nameof(MarginColor));
            else OnChanged(nameof(MarginColor));
        }
    }

    /// <summary>The watermark text; clearing it removes the watermark (its other settings are gone with it).</summary>
    public string WatermarkText
    {
        get => Effects.Watermark?.Text ?? "";
        set
        {
            var text = value ?? "";
            Change(WatermarkText, text, e =>
            {
                if (text.Length == 0) e.Watermark = null;
                else Watermark(e).Text = text;
            }, nameof(WatermarkText));
        }
    }

    public string WatermarkColor
    {
        get => Effects.Watermark?.Color ?? WatermarkDefaults.Color;
        set
        {
            if (IsHexColor(value)) Change(WatermarkColor, value.ToUpperInvariant(), e => Watermark(e).Color = value.ToUpperInvariant(), nameof(WatermarkColor));
            else OnChanged(nameof(WatermarkColor));
        }
    }

    /// <summary>Opacity in percent (0–100).</summary>
    public double WatermarkOpacity
    {
        get => Math.Round((Effects.Watermark?.Opacity ?? WatermarkDefaults.Opacity) * 100);
        set
        {
            if (IsEcho(value, WatermarkOpacity, MinWatermarkOpacityPercent, MaxWatermarkOpacityPercent)) return;
            var opacity = ClampInt(value, MinWatermarkOpacityPercent, MaxWatermarkOpacityPercent) / 100.0;
            Change(Math.Round(WatermarkOpacity) / 100.0, opacity, e => Watermark(e).Opacity = opacity, nameof(WatermarkOpacity));
        }
    }

    public WatermarkPosition WatermarkPosition
    {
        get => Effects.Watermark?.Position ?? WatermarkDefaults.Position;
        set => Change(WatermarkPosition, value, e => Watermark(e).Position = value, nameof(WatermarkPosition));
    }

    public double WatermarkFontSize
    {
        get => Effects.Watermark?.FontSize ?? WatermarkDefaults.FontSize;
        set
        {
            if (IsEcho(value, WatermarkFontSize, MinWatermarkFontSize, MaxWatermarkFontSize)) return;
            var v = ClampInt(value, MinWatermarkFontSize, MaxWatermarkFontSize); Change((int)WatermarkFontSize, v, e => Watermark(e).FontSize = v, nameof(WatermarkFontSize));
        }
    }

    /// <summary>
    /// A slider showing a value beyond its range reports its own limit back; that is no choice of the user's, and
    /// opening the panel must not change the picture.
    /// </summary>
    private static bool IsEcho(double incoming, double current, double min, double max) =>
        (current < min || current > max) && incoming == Math.Clamp(current, min, max);

    private static WatermarkSettings Watermark(ImageEffects effects) => effects.Watermark ??= new WatermarkSettings();

    // ---- resize, rotate, flip ---------------------------------------------------------------------------

    /// <summary>The wanted width in pixels; empty means the original width.</summary>
    public string ResizeWidthText
    {
        get => Effects.ResizeWidth?.ToString(CultureInfo.InvariantCulture) ?? "";
        set
        {
            var digits = new string((value ?? "").Where(char.IsDigit).ToArray());
            if (digits.Length == 0)
            {
                Change(Effects.ResizeWidth, null, e => e.ResizeWidth = null, nameof(ResizeWidthText));
            }
            else if (int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var width) && width > 0)
            {
                var clamped = Math.Min(width, MaxResizeWidth);
                Change(Effects.ResizeWidth, (int?)clamped, e => e.ResizeWidth = clamped, nameof(ResizeWidthText));
            }
            OnChanged(nameof(ResizeWidthText)); // an unusable entry snaps back
        }
    }

    /// <summary>"800 × 500 px (Original)" or, with a wanted width, the size that results from it.</summary>
    public string ResizeResultText
    {
        get
        {
            if (vm.ImageWidth <= 0 || vm.ImageHeight <= 0) return "";
            if (Effects.ResizeWidth is not { } width)
                return $"Original: {vm.ImageWidth} × {vm.ImageHeight} px";
            var height = Math.Max(1, (int)Math.Round(vm.ImageHeight * (double)width / vm.ImageWidth));
            return $"Ergebnis: {width} × {height} px";
        }
    }

    public int RotateDegrees => ((Effects.RotateDegrees % 360) + 360) % 360;

    public string RotateText => $"{RotateDegrees}°";

    public bool FlipHorizontal
    {
        get => Effects.FlipHorizontal;
        set => Change(Effects.FlipHorizontal, value, e => e.FlipHorizontal = value, nameof(FlipHorizontal));
    }

    public bool FlipVertical
    {
        get => Effects.FlipVertical;
        set => Change(Effects.FlipVertical, value, e => e.FlipVertical = value, nameof(FlipVertical));
    }

    private void Rotate(int delta)
    {
        var next = ((RotateDegrees + delta) % 360 + 360) % 360;
        vm.Mutate(d => d.Effects.RotateDegrees = next, "fx." + nameof(RotateDegrees));
    }

    /// <summary>"Zurücksetzen": all effects off, one undo step.</summary>
    public void ResetAll()
    {
        if (Effects.IsDefault) return;
        vm.Mutate(d => d.Effects.Reset());
    }

    // ---- plumbing ---------------------------------------------------------------------------------------

    private static readonly string[] AllProperties =
    [
        nameof(BorderStyle), nameof(BorderColor), nameof(BorderWidth), nameof(Shadow), nameof(CornerRadius), nameof(TornEdges),
        nameof(Reflection), nameof(Margin), nameof(MarginColor), nameof(WatermarkText), nameof(WatermarkColor), nameof(WatermarkOpacity),
        nameof(WatermarkPosition), nameof(WatermarkFontSize), nameof(ResizeWidthText), nameof(ResizeResultText), nameof(RotateDegrees),
        nameof(RotateText), nameof(FlipHorizontal), nameof(FlipVertical), nameof(IsReadOnly),
    ];

    /// <summary>The document changed (an edit, undo, redo): every control is read from the model again.</summary>
    private void RefreshAll()
    {
        refreshing = true;
        try
        {
            foreach (var name in AllProperties) OnChanged(name);
            foreach (var command in new[] { ResetCommand, RotateLeftCommand, RotateRightCommand })
                ((RelayCommand)command).RaiseCanExecuteChanged();
        }
        finally
        {
            refreshing = false;
        }
    }

    /// <summary>
    /// One edit: changes the document only when the value really differs (so echoes and no-op edits leave no undo step).
    /// Afterwards the control is re-read, which also undoes an edit a read-only document refused.
    /// </summary>
    private void Change<T>(T current, T value, Action<ImageEffects> apply, string property)
    {
        if (refreshing || EqualityComparer<T>.Default.Equals(current, value))
            return;
        vm.Mutate(d => apply(d.Effects), "fx." + property);
        OnChanged(property);
    }

    private static int ClampInt(double value, double min, double max) => (int)Math.Clamp(Math.Round(value), min, max);

    private static bool IsHexColor(string? value) =>
        value is { Length: 7 } && value[0] == '#' && value.Skip(1).All(Uri.IsHexDigit);

    private void OnChanged(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    /// <summary>
    /// Stops the preview. Never waits: a render that is still running keeps its own copy of the picture and frees it when done;
    /// nothing is published after this.
    /// </summary>
    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        vm.DocumentChanged -= OnDocumentChanged;
        CancelRender();
        bool hadCopy;
        lock (renderLock) hadCopy = sourceCopy is not null;
        if (hadCopy) ReleaseSource(); // the panel's own reference
        previewImage?.Dispose();
        previewImage = null;
    }
}
