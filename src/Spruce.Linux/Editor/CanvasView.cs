using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Platform;
using Avalonia.Threading;
using SkiaSharp;
using Spruce.Linux.Capture;
using CorePoint = Spruce.Core.Geometry.Point;
using Bitmap = Avalonia.Media.Imaging.Bitmap;

namespace Spruce.Linux.Editor;

/// <summary>
/// The drawing surface: shows the annotated picture with zoom, scrolling and panning, paints the selection overlay on
/// top and turns pointer input into image coordinates for the active tool. This is the only place where view positions are
/// converted to image pixels (<see cref="ToImage"/>), exactly once.
/// Lives inside a <see cref="ScrollViewer"/> that provides the scroll bars; the surface is as large as the zoomed picture
/// plus a margin and, when the picture is smaller than the window, as large as the window with the picture centred.
/// </summary>
public sealed class CanvasView : Control
{
    private const double Pad = 24;
    private const double WheelZoomPerNotch = 1.15;
    private const double ZoomStep = 1.25;
    private const double WheelScroll = 120;

    private static readonly ImmutableSolidColorBrush SurroundBrush = new(Color.FromRgb(0xF5, 0xF6, 0xF5));
    private static readonly IPen EdgePen = new ImmutablePen(new ImmutableSolidColorBrush(Color.FromRgb(0xD8, 0xDC, 0xD9)), 1);
    private static readonly ImmutableSolidColorBrush CheckerDark = new(Color.FromRgb(0xE4, 0xE6, 0xE4));

    private enum Gesture { None, Tool, Pan, Mode }

    private EditorViewModel? vm;
    private ScrollViewer? scroller;
    private GridOptions? gridOptions;
    private bool autoFit = true;
    private bool fitting;
    private bool renderQueued;
    private double lastScale = 1;
    private int lastImageWidth;
    private int lastImageHeight;
    private (Point Viewport, CorePoint Image)? pendingAnchor;
    private Gesture gesture;
    private IPointer? captured;
    private Point panStart;
    private Vector panStartOffset;
    private CorePoint lastToolPoint;
    private bool toolGestureSnaps; // decided at the press, for the whole gesture
    private bool spaceHeld;
    private Bitmap? shown;
    private SKBitmap? shownFrom;
    private StandardCursorType? cursorType;

    public CanvasView()
    {
        Focusable = true;
        FocusAdorner = null;
        ClipToBounds = true;
    }

    /// <summary>While the space bar is held a left-drag pans instead of using the tool.</summary>
    public bool SpaceHeld
    {
        get => spaceHeld;
        set
        {
            spaceHeld = value;
            UpdateCursor();
        }
    }

    public void Attach(EditorViewModel viewModel, ScrollViewer scrollViewer)
    {
        vm = viewModel;
        scroller = scrollViewer;
        lastScale = viewModel.ViewScale;
        viewModel.DocumentChanged += QueueRender;
        viewModel.OverlayChanged += QueueRender;
        viewModel.PropertyChanged += OnViewModelPropertyChanged;
        gridOptions = viewModel.Grid;
        gridOptions.PropertyChanged += OnGridChanged;
        scrollViewer.SizeChanged += OnScrollerSizeChanged;
        scrollViewer.ScrollChanged += OnScrolled;
        UpdateScaling();
        QueueRender();
    }

    private void OnGridChanged(object? sender, PropertyChangedEventArgs e) => QueueRender();

    private void OnScrollerSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        if (autoFit) FitToWindow(capped: true, keepAutoFit: true);
    }

    /// <summary>
    /// Lets go of everything <see cref="Attach"/> hooked up. The grid options are shared by all editor windows (and live for
    /// the whole session), so a view left subscribed would keep its window, model and picture alive after it closed.
    /// </summary>
    public void Detach()
    {
        if (vm is null) return;
        vm.DocumentChanged -= QueueRender;
        vm.OverlayChanged -= QueueRender;
        vm.PropertyChanged -= OnViewModelPropertyChanged;
        if (gridOptions is not null) gridOptions.PropertyChanged -= OnGridChanged;
        gridOptions = null;
        if (scroller is not null) scroller.SizeChanged -= OnScrollerSizeChanged;
        if (scroller is not null) scroller.ScrollChanged -= OnScrolled;
        vm = null;
        scroller = null;
        shown?.Dispose();
        shown = null;
        shownFrom = null;
    }

    /// <summary>What is visible changed: the checkerboard and the live frame only cover that part.</summary>
    private void OnScrolled(object? sender, ScrollChangedEventArgs e) => InvalidateVisual();

    // ---- monitor scaling --------------------------------------------------------------------------------

    private TopLevel? topLevel;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        topLevel = TopLevel.GetTopLevel(this);
        if (topLevel is null) return;
        topLevel.ScalingChanged += OnScalingChanged;
        ApplyDpi(topLevel.RenderScaling);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        if (topLevel is not null) topLevel.ScalingChanged -= OnScalingChanged;
        topLevel = null;
    }

    private void OnScalingChanged(object? sender, EventArgs e) => ApplyDpi(topLevel?.RenderScaling ?? 1);

    /// <summary>Takes over the monitor scaling (device pixels per DIP); also used by the debug render to emulate a scaled monitor.</summary>
    internal void ApplyDpi(double pixelsPerDip)
    {
        if (vm is null || Math.Abs(vm.PixelsPerDip - pixelsPerDip) < 1e-9) return;
        vm.PixelsPerDip = pixelsPerDip;
        lastScale = vm.ViewScale;
        InvalidateMeasure();
        InvalidateVisual();
        if (autoFit) FitToWindow(capped: true, keepAutoFit: true);
    }

    // ---- zoom -------------------------------------------------------------------------------------------

    /// <summary>Zoom so the whole picture is visible. <paramref name="capped"/> never enlarges beyond 100 % (one device pixel per image pixel).</summary>
    public void FitToWindow(bool capped, bool keepAutoFit = false)
    {
        if (vm is null || scroller is null || vm.ImageWidth == 0 || vm.ImageHeight == 0) return;
        var availableWidth = scroller.Bounds.Width - 2 * Pad;
        var availableHeight = scroller.Bounds.Height - 2 * Pad;
        if (availableWidth <= 0 || availableHeight <= 0) return;

        var zoom = Math.Min(availableWidth / vm.ImageWidth, availableHeight / vm.ImageHeight) * vm.PixelsPerDip; // DIPs to device pixels
        if (capped) zoom = Math.Min(zoom, 1);
        fitting = true;
        try
        {
            vm.Zoom = zoom;
        }
        finally
        {
            fitting = false;
        }
        autoFit = keepAutoFit;
        scroller.Offset = default;
        InvalidateMeasure();
        InvalidateVisual();
    }

    public void ZoomToActualSize() => SetZoom(1);

    public void ZoomIn() => SetZoom((vm?.Zoom ?? 1) * ZoomStep);

    public void ZoomOut() => SetZoom((vm?.Zoom ?? 1) / ZoomStep);

    private void SetZoom(double zoom)
    {
        if (vm is null) return;
        autoFit = false;
        vm.Zoom = zoom;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(EditorViewModel.Zoom)) OnZoomChanged();
        else if (e.PropertyName == nameof(EditorViewModel.IsGestureActive)) QueueRender(); // the whole picture again after a drag
        else if (e.PropertyName is nameof(EditorViewModel.ActiveTool) or nameof(EditorViewModel.CanvasMode)) UpdateCursor();
    }

    private void OnZoomChanged()
    {
        if (vm is null || scroller is null) return;
        if (!fitting) autoFit = false;
        var previousScale = lastScale;
        lastScale = vm.ViewScale;
        UpdateScaling();

        if (fitting)
        {
            InvalidateMeasure();
            InvalidateVisual();
            return;
        }

        // keep the point under the anchor (pointer position for the wheel, window centre otherwise) where it is
        Point viewport;
        CorePoint image;
        if (pendingAnchor is { } anchor)
        {
            (viewport, image) = anchor;
        }
        else
        {
            viewport = new Point(scroller.Viewport.Width / 2, scroller.Viewport.Height / 2);
            var origin = OriginFor(previousScale);
            image = new CorePoint(
                (scroller.Offset.X + viewport.X - origin.X) / previousScale,
                (scroller.Offset.Y + viewport.Y - origin.Y) / previousScale);
        }

        InvalidateMeasure();
        scroller.UpdateLayout();
        var newOrigin = OriginFor(lastScale);
        scroller.Offset = new Vector(
            Math.Max(0, newOrigin.X + image.X * lastScale - viewport.X),
            Math.Max(0, newOrigin.Y + image.Y * lastScale - viewport.Y));
        InvalidateVisual();
    }

    /// <summary>Enlarged pixels stay crisp (also exactly at 100 %, so every image pixel is one device pixel); reduced pictures are smoothed.</summary>
    private void UpdateScaling() =>
        RenderOptions.SetBitmapInterpolationMode(this,
            (vm?.Zoom ?? 1) >= 1 ? Avalonia.Media.Imaging.BitmapInterpolationMode.None : Avalonia.Media.Imaging.BitmapInterpolationMode.HighQuality);

    // ---- coordinates ------------------------------------------------------------------------------------

    /// <summary>DIPs per image pixel (<see cref="EditorViewModel.ViewScale"/>): zoom 100 % is one device pixel, not one DIP.</summary>
    private double Scale => vm?.ViewScale ?? 1;

    private double PixelsPerDip => vm?.PixelsPerDip ?? 1;

    /// <summary>
    /// Top-left of the picture on the surface for the given scale: centred, never closer than the margin, and on a whole
    /// device pixel so that at 100 % every image pixel lands on exactly one screen pixel.
    /// </summary>
    private Point OriginFor(double scale)
    {
        var width = (vm?.ImageWidth ?? 0) * scale;
        var height = (vm?.ImageHeight ?? 0) * scale;
        return new Point(
            SnapToDevicePixel(Math.Max(Pad, (Bounds.Width - width) / 2)),
            SnapToDevicePixel(Math.Max(Pad, (Bounds.Height - height) / 2)));
    }

    private double SnapToDevicePixel(double dip) => Math.Floor(dip * PixelsPerDip) / PixelsPerDip;

    /// <summary>View position (DIPs, relative to this surface) to image pixels. The only conversion in the editor.</summary>
    public CorePoint ToImage(Point view)
    {
        var origin = OriginFor(Scale);
        return new CorePoint((view.X - origin.X) / Scale, (view.Y - origin.Y) / Scale);
    }

    /// <summary>
    /// The image point a tool or canvas mode receives: <see cref="ToImage"/>, then snapped to the grid when snapping is on,
    /// the receiver draws and Alt is not held (<see cref="GridOptions.PointForTool"/>). Moving and resizing snap in SelectTool.
    /// </summary>
    private CorePoint ToToolPoint(Point view, bool receiverSnaps) =>
        vm is null ? ToImage(view) : vm.Grid.PointForTool(ToImage(view), receiverSnaps, EditorInput.Modifiers);

    /// <summary>Image pixels to the view position (DIPs, relative to this surface); the inverse of <see cref="ToImage"/>.</summary>
    public Point ToView(CorePoint image)
    {
        var origin = OriginFor(Scale);
        return new Point(origin.X + image.X * Scale, origin.Y + image.Y * Scale);
    }

    // ---- layout and drawing -----------------------------------------------------------------------------

    protected override Size MeasureOverride(Size availableSize) =>
        new((vm?.ImageWidth ?? 0) * Scale + 2 * Pad, (vm?.ImageHeight ?? 0) * Scale + 2 * Pad);

    private void QueueRender()
    {
        if (renderQueued) return;
        renderQueued = true;
        Dispatcher.CurrentDispatcher.Post(FlushRender, DispatcherPriority.Render);
    }

    /// <summary>
    /// Renders now if the document changed, then repaints. Changes are coalesced into one pass per dispatcher cycle;
    /// the pass is also called directly where no window is shown (the debug render).
    /// </summary>
    public void FlushRender()
    {
        renderQueued = false;
        if (vm is null) return;
        if (!DrawsLive) vm.RefreshPreview(); // while dragging on a large capture only the visible part is drawn, in Render
        if (vm.ImageWidth != lastImageWidth || vm.ImageHeight != lastImageHeight)
        {
            lastImageWidth = vm.ImageWidth;
            lastImageHeight = vm.ImageHeight;
            InvalidateMeasure();
            if (autoFit) FitToWindow(capped: true, keepAutoFit: true);
        }
        InvalidateVisual();
    }

    /// <summary>The screen's copy of the view model's picture, made again only when that picture was rendered again.</summary>
    private Bitmap? Picture()
    {
        if (vm?.PreviewImage is not { } image) return null;
        if (shown is not null && ReferenceEquals(image, shownFrom)) return shown;
        shown?.Dispose();
        // the renderer's own format goes straight to the screen: one copy, which matters for very large captures
        shown = image.ColorType == SKColorType.Rgba8888
            ? new Bitmap(PixelFormat.Rgba8888, AlphaFormat.Premul, image.GetPixels(), new PixelSize(image.Width, image.Height), new Vector(96, 96), image.RowBytes)
            : SkiaBitmaps.ToAvalonia(image);
        shownFrom = image;
        return shown;
    }

    public override void Render(DrawingContext dc)
    {
        dc.DrawRectangle(SurroundBrush, null, new Rect(Bounds.Size));
        if (vm is null || Picture() is not { } image) return;

        var origin = OriginFor(Scale);
        var rect = new Rect(origin.X, origin.Y, vm.ImageWidth * Scale, vm.ImageHeight * Scale);
        DrawCheckerboard(dc, rect);
        if (DrawsLive) DrawLive(dc, rect);
        else dc.DrawImage(image, rect);
        dc.DrawRectangle(null, EdgePen, new Rect(rect.X - 0.5, rect.Y - 0.5, rect.Width + 1, rect.Height + 1));
        DrawGrid(dc, origin);
        if (vm.CanvasMode is { } mode)
            mode.Draw(dc, new CanvasDrawContext(ToView, Scale, Bounds.Size, PixelsPerDip));
        else
            SelectionAdorner.Draw(dc, vm.SelectedObjects, vm.RubberBand, ToView, vm.HandleRotateOffset);
    }

    /// <summary>
    /// Captures above this many pixels are not rendered as a whole while a gesture runs (a 12600×2512 capture takes over
    /// half a second per frame); the debug render lowers it to show that path.
    /// </summary>
    internal long LiveFrameAbovePixels { get; set; } = 3_000_000;

    private bool DrawsLive => vm is { IsGestureActive: true } && (long)vm.ImageWidth * vm.ImageHeight > LiveFrameAbovePixels;

    /// <summary>The visible part of the picture, rendered at exactly the screen's resolution.</summary>
    private void DrawLive(DrawingContext dc, Rect rect)
    {
        var visible = scroller is { Viewport.Width: > 0 } s ? rect.Intersect(new Rect((Point)s.Offset, s.Viewport)) : rect;
        var width = (int)Math.Ceiling(visible.Width * PixelsPerDip);
        var height = (int)Math.Ceiling(visible.Height * PixelsPerDip);
        if (width <= 0 || height <= 0) return;

        using var frame = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul));
        vm!.RenderView(frame, (float)vm.Zoom, (float)((visible.X - rect.X) * PixelsPerDip), (float)((visible.Y - rect.Y) * PixelsPerDip));
        using var bitmap = new Bitmap(PixelFormat.Rgba8888, AlphaFormat.Premul, frame.GetPixels(), new PixelSize(width, height), new Vector(96, 96), frame.RowBytes);
        dc.DrawImage(bitmap, new Rect(visible.X, visible.Y, width / PixelsPerDip, height / PixelsPerDip));
    }

    /// <summary>White with grey 8 px squares behind transparent parts; only the visible cells are painted.</summary>
    private void DrawCheckerboard(DrawingContext dc, Rect rect)
    {
        const int cell = 8;
        var visible = scroller is { Viewport.Width: > 0 } s ? rect.Intersect(new Rect((Point)s.Offset, s.Viewport)) : rect;
        dc.DrawRectangle(Brushes.White, null, visible);
        using var clip = dc.PushClip(visible);
        for (var row = (int)((visible.Y - rect.Y) / cell); rect.Y + row * cell < visible.Bottom; row++)
            for (var col = (int)((visible.X - rect.X) / cell) / 2 * 2 + row % 2; rect.X + col * cell < visible.Right; col += 2)
                dc.FillRectangle(CheckerDark, new Rect(rect.X + col * cell, rect.Y + row * cell, cell, cell));
    }

    // ---- grid -------------------------------------------------------------------------------------------

    /// <summary>
    /// The drawing grid over the picture only (above the picture, below the selection): lines at multiples of the spacing in
    /// image pixels, one device pixel wide and centred on a device pixel so they stay crisp. Part of this view's painting
    /// only, never of an exported or copied image. Skipped when the lines would be under four device pixels apart.
    /// </summary>
    private void DrawGrid(DrawingContext dc, Point origin)
    {
        if (vm is null || !vm.Grid.Visible || !Spruce.Core.Geometry.GridGeometry.IsDrawable(vm.Grid.Spacing, vm.Zoom)) return;
        var ppd = PixelsPerDip;
        var width = vm.ImageWidth * vm.Zoom / ppd;    // DIPs
        var height = vm.ImageHeight * vm.Zoom / ppd;
        var pen = new ImmutablePen(
            new ImmutableSolidColorBrush(Color.FromArgb((byte)Math.Round(255 * vm.Grid.OpacityPercent / 100.0), 0x8A, 0x91, 0x8C)), 1 / ppd);
        foreach (var device in Spruce.Core.Geometry.GridGeometry.DeviceLines(vm.ImageWidth, vm.Grid.Spacing, origin.X * ppd, vm.Zoom))
            dc.DrawLine(pen, new Point(device / ppd, origin.Y), new Point(device / ppd, origin.Y + height));
        foreach (var device in Spruce.Core.Geometry.GridGeometry.DeviceLines(vm.ImageHeight, vm.Grid.Spacing, origin.Y * ppd, vm.Zoom))
            dc.DrawLine(pen, new Point(origin.X, device / ppd), new Point(origin.X + width, device / ppd));
    }

    // ---- pointer ----------------------------------------------------------------------------------------

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (vm is null || scroller is null || gesture != Gesture.None) return;
        EditorInput.Current = e.KeyModifiers;
        Focus();
        var button = e.GetCurrentPoint(this).Properties.PointerUpdateKind;
        var at = e.GetPosition(this);

        if (button == PointerUpdateKind.RightButtonPressed)
        {
            // a right-click on an object selects it (unless it is part of the selection already) before the context menu opens
            if (vm.CanvasMode is not null) return;
            var hit = Spruce.Core.Editing.HitTesting.Topmost(vm.Document, ToImage(at), vm.HitTolerance);
            if (hit is null) vm.ClearSelection();
            else if (!vm.IsSelected(hit.Id)) vm.Select([hit.Id]);
            return;
        }

        var left = button == PointerUpdateKind.LeftButtonPressed;
        if (button == PointerUpdateKind.MiddleButtonPressed || (left && spaceHeld))
        {
            gesture = Gesture.Pan;
            panStart = e.GetPosition(scroller);
            panStartOffset = scroller.Offset;
            Capture(e.Pointer);
            UpdateCursor();
            e.Handled = true;
        }
        else if (left && vm.CanvasMode is { } mode)
        {
            // crop frame or colour picker: the mode, not the tool, gets the pointer
            gesture = Gesture.Mode;
            Capture(e.Pointer);
            lastToolPoint = ToToolPoint(at, mode.SnapsToGrid);
            var twice = e.ClickCount == 2;
            RunTool(() => { if (twice) mode.OnDoubleClick(lastToolPoint); else mode.OnPress(lastToolPoint); });
            UpdateCursor();
            e.Handled = true;
        }
        else if (left)
        {
            gesture = Gesture.Tool;
            Capture(e.Pointer);
            toolGestureSnaps = vm.ActiveTool.DrawsObjects && !vm.ActiveTool.GrabsGrip(vm, ToImage(at));
            lastToolPoint = ToToolPoint(at, toolGestureSnaps);
            RunTool(() => vm.ActiveTool.OnPress(vm, lastToolPoint));
            e.Handled = true;
        }
    }

    private void Capture(IPointer pointer)
    {
        captured = pointer;
        pointer.Capture(this);
    }

    private void ReleaseCapture()
    {
        var pointer = captured;
        captured = null;
        pointer?.Capture(null);
    }

    /// <summary>A tool is in the middle of a pointer gesture (the button is down).</summary>
    public bool IsToolGestureActive => gesture == Gesture.Tool;

    /// <summary>
    /// Esc during a drag: the tool abandons its gesture (no undo step) and the rest of the movement is ignored.
    /// Returns false when no tool gesture is running.
    /// </summary>
    public bool CancelToolGesture()
    {
        if (gesture != Gesture.Tool || vm is null) return false;
        gesture = Gesture.None;
        ReleaseCapture();
        RunTool(() => vm.ActiveTool.OnCancel(vm));
        UpdateCursor();
        return true;
    }

    /// <summary>Drops the space-bar, modifier and pan state, e.g. when the window loses the focus and never sees the key release.</summary>
    public void CancelInput()
    {
        spaceHeld = false;
        EditorInput.Current = KeyModifiers.None;
        EndGesture();
        UpdateCursor();
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (vm is null || scroller is null) return;
        EditorInput.Current = e.KeyModifiers;
        var at = e.GetPosition(this);
        var image = ToImage(at);
        vm.SetCursorPosition(image.X >= 0 && image.Y >= 0 && image.X < vm.ImageWidth && image.Y < vm.ImageHeight ? image : null);

        if (gesture == Gesture.Pan)
        {
            var now = e.GetPosition(scroller);
            scroller.Offset = new Vector(
                Math.Max(0, panStartOffset.X - (now.X - panStart.X)),
                Math.Max(0, panStartOffset.Y - (now.Y - panStart.Y)));
        }
        else if (gesture == Gesture.Tool)
        {
            lastToolPoint = ToToolPoint(at, toolGestureSnaps);
            RunTool(() => vm.ActiveTool.OnDrag(vm, lastToolPoint));
        }
        else if (vm.CanvasMode is { } mode && gesture is Gesture.Mode or Gesture.None)
        {
            lastToolPoint = ToToolPoint(at, mode.SnapsToGrid);
            RunTool(() => mode.OnMove(lastToolPoint));
            UpdateCursor();
        }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        EditorInput.Current = e.KeyModifiers;
        var button = e.InitialPressMouseButton;
        if (gesture == Gesture.Pan && button is MouseButton.Middle or MouseButton.Left) EndGesture();
        else if (gesture is Gesture.Tool or Gesture.Mode && button == MouseButton.Left) EndGesture();
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        captured = null;
        EndGesture(); // e.g. the window lost the focus mid-drag: finish the gesture instead of leaving it half done
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        if (gesture == Gesture.None) vm?.SetCursorPosition(null);
    }

    private void EndGesture()
    {
        var finished = gesture;
        gesture = Gesture.None;
        ReleaseCapture();
        if (finished == Gesture.Tool && vm is not null) RunTool(() => vm.ActiveTool.OnRelease(vm, lastToolPoint));
        else if (finished == Gesture.Mode && vm?.CanvasMode is { } mode) RunTool(() => mode.OnRelease(lastToolPoint));
        UpdateCursor();
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        if (vm is null || scroller is null) return;
        var delta = e.Delta.Y != 0 ? e.Delta.Y : e.Delta.X; // Shift may turn the wheel sideways
        if ((e.KeyModifiers & KeyModifiers.Control) != 0)
        {
            pendingAnchor = (e.GetPosition(scroller), ToImage(e.GetPosition(this)));
            try
            {
                SetZoom(vm.Zoom * Math.Pow(WheelZoomPerNotch, delta));
            }
            finally
            {
                pendingAnchor = null;
            }
            e.Handled = true;
        }
        else if ((e.KeyModifiers & KeyModifiers.Shift) != 0)
        {
            scroller.Offset = new Vector(Math.Max(0, scroller.Offset.X - delta * WheelScroll), scroller.Offset.Y);
            e.Handled = true;
        }
    }

    // ---- cursor -----------------------------------------------------------------------------------------

    private static readonly Dictionary<StandardCursorType, Cursor> Cursors = [];
    private static Cursor? dropper;

    private void UpdateCursor()
    {
        if (gesture != Gesture.Pan && !spaceHeld && vm?.CanvasMode is { UsesDropperCursor: true })
        {
            cursorType = null;
            Cursor = dropper ??= CreateDropperCursor();
            return;
        }
        var type = gesture == Gesture.Pan ? StandardCursorType.SizeAll : spaceHeld ? StandardCursorType.Hand
            : vm?.CanvasMode?.Cursor ?? vm?.ActiveTool.Cursor ?? StandardCursorType.Arrow;
        if (type == cursorType) return;
        cursorType = type;
        if (!Cursors.TryGetValue(type, out var cursor)) Cursors[type] = cursor = new Cursor(type);
        Cursor = cursor;
    }

    /// <summary>A 32 x 32 eyedropper with its tip as hot spot; the crosshair when that fails.</summary>
    private static Cursor CreateDropperCursor()
    {
        try
        {
            using var picture = new SKBitmap(new SKImageInfo(32, 32, SKColorType.Rgba8888, SKAlphaType.Premul));
            using (var canvas = new SKCanvas(picture))
            {
                canvas.Clear(SKColors.Transparent);
                using var outline = new SKPaint { Color = SKColors.White, IsStroke = true, StrokeWidth = 5, StrokeCap = SKStrokeCap.Round };
                using var body = new SKPaint { Color = new SKColor(0x1C, 0x1F, 0x1D), IsStroke = true, StrokeWidth = 3, StrokeCap = SKStrokeCap.Round };
                canvas.DrawLine(3, 29, 19, 13, outline); // pipette stem
                canvas.DrawCircle(24, 8, 5, outline);
                canvas.DrawLine(3, 29, 19, 13, body);
                canvas.DrawCircle(24, 8, 4, body);
            }
            return new Cursor(SkiaBitmaps.ToAvalonia(picture), new PixelPoint(3, 28));
        }
        catch (Exception ex)
        {
            AppLog.Error("Editor: Pipetten-Zeiger konnte nicht erstellt werden", ex);
            return new Cursor(StandardCursorType.Cross);
        }
    }

    /// <summary>A failing tool must not take the editor down: log it, show it in the status line, carry on.</summary>
    private void RunTool(Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            AppLog.Error("Editor: Werkzeug fehlgeschlagen", ex);
            if (vm is not null) vm.StatusMessage = $"Werkzeugfehler: {ex.Message}";
        }
    }
}
