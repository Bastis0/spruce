using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using static Spruce.App.Editor.Freezables;
using CorePoint = Spruce.Core.Geometry.Point;

namespace Spruce.App.Editor;

/// <summary>
/// The drawing surface: shows the annotated picture with zoom, scrolling and panning, paints the selection overlay on
/// top and turns mouse input into image coordinates for the active tool. This is the only place where view positions are
/// converted to image pixels (<see cref="ToImage"/>), exactly once.
/// Lives inside a <see cref="ScrollViewer"/> that provides the scroll bars; the surface is as large as the zoomed picture
/// plus a margin and, when the picture is smaller than the window, as large as the window with the picture centred.
/// </summary>
public sealed class CanvasView : FrameworkElement
{
    private const double Pad = 24;
    private const double WheelZoomPerNotch = 1.15;
    private const double ZoomStep = 1.25;

    private static readonly Brush SurroundBrush = Frozen(new SolidColorBrush(Color.FromRgb(0xF5, 0xF6, 0xF5)));
    private static readonly Pen EdgePen = FrozenPen(new SolidColorBrush(Color.FromRgb(0xD8, 0xDC, 0xD9)), 1);
    private static readonly Brush Checkerboard = CreateCheckerboard();

    private enum Gesture { None, Tool, Pan, Mode }

    private EditorViewModel? vm;
    private ScrollViewer? scroller;
    private bool autoFit = true;
    private bool fitting;
    private bool renderQueued;
    private double lastScale = 1;
    private int lastImageWidth;
    private int lastImageHeight;
    private (Point Viewport, CorePoint Image)? pendingAnchor;
    private Gesture gesture;
    private Point panStart;
    private double panStartH;
    private double panStartV;
    private CorePoint lastToolPoint;
    private bool toolGestureSnaps; // decided at the press, for the whole gesture
    private bool spaceHeld;

    public CanvasView()
    {
        Focusable = true;
        FocusVisualStyle = null;
        SnapsToDevicePixels = true;
        ClipToBounds = true;
        // the monitor is only known once the window exists; later moves arrive through OnDpiChanged
        Loaded += (_, _) => ApplyDpi(VisualTreeHelper.GetDpi(this).PixelsPerDip);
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
        viewModel.PixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        lastScale = viewModel.ViewScale;
        viewModel.DocumentChanged += QueueRender;
        viewModel.OverlayChanged += QueueRender;
        viewModel.PropertyChanged += OnViewModelPropertyChanged;
        gridOptions = viewModel.Grid;
        gridOptions.PropertyChanged += OnGridChanged;
        scrollViewer.SizeChanged += OnScrollerSizeChanged;
        UpdateScaling();
        QueueRender();
    }

    private GridOptions? gridOptions;

    private void OnGridChanged(object? sender, PropertyChangedEventArgs e) => QueueRender();

    private void OnScrollerSizeChanged(object sender, SizeChangedEventArgs e)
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
        vm = null;
        scroller = null;
    }

    // ---- zoom -------------------------------------------------------------------------------------------

    /// <summary>Zoom so the whole picture is visible. <paramref name="capped"/> never enlarges beyond 100 % (one device pixel per image pixel).</summary>
    public void FitToWindow(bool capped, bool keepAutoFit = false)
    {
        if (vm is null || scroller is null || vm.ImageWidth == 0 || vm.ImageHeight == 0) return;
        var availableWidth = scroller.ActualWidth - 2 * Pad;
        var availableHeight = scroller.ActualHeight - 2 * Pad;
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
        scroller.ScrollToHorizontalOffset(0);
        scroller.ScrollToVerticalOffset(0);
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

        // keep the point under the anchor (mouse position for the wheel, window centre otherwise) where it is
        Point viewport;
        CorePoint image;
        if (pendingAnchor is { } anchor)
        {
            (viewport, image) = anchor;
        }
        else
        {
            viewport = new Point(scroller.ViewportWidth / 2, scroller.ViewportHeight / 2);
            var origin = OriginFor(previousScale);
            image = new CorePoint(
                (scroller.HorizontalOffset + viewport.X - origin.X) / previousScale,
                (scroller.VerticalOffset + viewport.Y - origin.Y) / previousScale);
        }

        InvalidateMeasure();
        scroller.UpdateLayout();
        var newOrigin = OriginFor(lastScale);
        scroller.ScrollToHorizontalOffset(newOrigin.X + image.X * lastScale - viewport.X);
        scroller.ScrollToVerticalOffset(newOrigin.Y + image.Y * lastScale - viewport.Y);
        InvalidateVisual();
    }

    /// <summary>
    /// The window moved to a monitor with another scaling: 100 % stays one device pixel per image pixel, so the picture
    /// keeps its size in device pixels (or is fitted again while the zoom follows the window).
    /// </summary>
    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        ApplyDpi(newDpi.PixelsPerDip);
    }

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

    /// <summary>Enlarged pixels stay crisp (also exactly at 100 %, so every image pixel is one device pixel); reduced pictures are smoothed.</summary>
    private void UpdateScaling() =>
        RenderOptions.SetBitmapScalingMode(this, (vm?.Zoom ?? 1) >= 1 ? BitmapScalingMode.NearestNeighbor : BitmapScalingMode.Fant);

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
            SnapToDevicePixel(Math.Max(Pad, (ActualWidth - width) / 2)),
            SnapToDevicePixel(Math.Max(Pad, (ActualHeight - height) / 2)));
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
    /// the receiver draws and Alt is not held (<see cref="GridOptions.PointForTool"/>). The one place snapping happens.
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
        Dispatcher.BeginInvoke(DispatcherPriority.Render, new Action(FlushRender));
    }

    /// <summary>
    /// Renders now if the document changed, then repaints. Changes are coalesced into one pass per dispatcher cycle;
    /// the pass is also called directly where no window is shown (the debug render).
    /// </summary>
    public void FlushRender()
    {
        renderQueued = false;
        if (vm is null) return;
        vm.RefreshPreview();
        if (vm.ImageWidth != lastImageWidth || vm.ImageHeight != lastImageHeight)
        {
            lastImageWidth = vm.ImageWidth;
            lastImageHeight = vm.ImageHeight;
            InvalidateMeasure();
            if (autoFit) FitToWindow(capped: true, keepAutoFit: true);
        }
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(SurroundBrush, null, new Rect(RenderSize));
        if (vm?.PreviewImage is not { } image) return;

        var origin = OriginFor(Scale);
        var rect = new Rect(origin.X, origin.Y, vm.ImageWidth * Scale, vm.ImageHeight * Scale);
        dc.DrawRectangle(Checkerboard, null, rect);
        dc.DrawImage(image, rect);
        dc.DrawRectangle(null, EdgePen, new Rect(rect.X - 0.5, rect.Y - 0.5, rect.Width + 1, rect.Height + 1));
        DrawGrid(dc, origin);
        if (vm.CanvasMode is { } mode)
            mode.Draw(dc, new CanvasDrawContext(ToView, Scale, RenderSize, PixelsPerDip));
        else
            SelectionAdorner.Draw(dc, vm.SelectedObjects, vm.RubberBand, ToView, vm.HandleRotateOffset);
    }

    // ---- grid -------------------------------------------------------------------------------------------

    private Pen? gridPen;
    private int gridPenPercent;
    private double gridPenThickness;

    /// <summary>
    /// The drawing grid over the picture only (above the picture, below the selection): lines at multiples of the spacing in
    /// image pixels, one device pixel wide and centred on a device pixel so they stay crisp. Part of this view's painting
    /// only, never of an exported or copied image. Skipped when the lines would be under four device pixels apart.
    /// </summary>
    private void DrawGrid(DrawingContext dc, Point origin)
    {
        if (vm is null || !vm.Grid.Visible || !Spruce.Core.Geometry.GridGeometry.IsDrawable(vm.Grid.Spacing, vm.Zoom)) return;
        var ppd = PixelsPerDip;
        var key = (vm.Grid.Spacing, vm.Zoom, vm.ImageWidth, vm.ImageHeight, ppd, origin);
        if (gridGeometry is null || gridKey != key)
        {
            var left = origin.X * ppd;
            var top = origin.Y * ppd;
            var width = vm.ImageWidth * vm.Zoom / ppd;    // DIPs
            var height = vm.ImageHeight * vm.Zoom / ppd;
            var geometry = new StreamGeometry();
            using (var ctx = geometry.Open())
            {
                foreach (var device in Spruce.Core.Geometry.GridGeometry.DeviceLines(vm.ImageWidth, vm.Grid.Spacing, left, vm.Zoom))
                {
                    ctx.BeginFigure(new Point(device / ppd, origin.Y), false, false);
                    ctx.LineTo(new Point(device / ppd, origin.Y + height), true, false);
                }
                foreach (var device in Spruce.Core.Geometry.GridGeometry.DeviceLines(vm.ImageHeight, vm.Grid.Spacing, top, vm.Zoom))
                {
                    ctx.BeginFigure(new Point(origin.X, device / ppd), false, false);
                    ctx.LineTo(new Point(origin.X + width, device / ppd), true, false);
                }
            }
            geometry.Freeze();
            gridGeometry = geometry;
            gridKey = key;
        }
        dc.DrawGeometry(null, GridPenFor(vm.Grid.OpacityPercent, 1 / ppd), gridGeometry);
    }

    private StreamGeometry? gridGeometry;
    private (int, double, int, int, double, Point) gridKey;

    /// <summary>Neutral grey #8A918C at the configured opacity, exactly one device pixel thick; cached until either changes.</summary>
    private Pen GridPenFor(int opacityPercent, double thickness)
    {
        if (gridPen is not null && gridPenPercent == opacityPercent && gridPenThickness == thickness) return gridPen;
        var brush = new SolidColorBrush(Color.FromArgb((byte)Math.Round(255 * opacityPercent / 100.0), 0x8A, 0x91, 0x8C));
        brush.Freeze();
        gridPen = FrozenPen(brush, thickness);
        gridPenPercent = opacityPercent;
        gridPenThickness = thickness;
        return gridPen;
    }

    // ---- mouse ------------------------------------------------------------------------------------------

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        base.OnMouseDown(e);
        if (vm is null || scroller is null || gesture != Gesture.None) return;
        Focus();

        if (e.ChangedButton == MouseButton.Middle || (e.ChangedButton == MouseButton.Left && spaceHeld))
        {
            gesture = Gesture.Pan;
            panStart = e.GetPosition(scroller);
            panStartH = scroller.HorizontalOffset;
            panStartV = scroller.VerticalOffset;
            CaptureMouse();
            UpdateCursor();
            e.Handled = true;
        }
        else if (e.ChangedButton == MouseButton.Left && vm.CanvasMode is { } mode)
        {
            // crop frame or colour picker: the mode, not the tool, gets the mouse
            gesture = Gesture.Mode;
            CaptureMouse();
            lastToolPoint = ToToolPoint(e.GetPosition(this), mode.SnapsToGrid);
            RunTool(() => { if (e.ClickCount == 2) mode.OnDoubleClick(lastToolPoint); else mode.OnPress(lastToolPoint); });
            UpdateCursor();
            e.Handled = true;
        }
        else if (e.ChangedButton == MouseButton.Left)
        {
            gesture = Gesture.Tool;
            CaptureMouse();
            toolGestureSnaps = vm.ActiveTool.DrawsObjects && !vm.ActiveTool.GrabsGrip(vm, ToImage(e.GetPosition(this)));
            lastToolPoint = ToToolPoint(e.GetPosition(this), toolGestureSnaps);
            RunTool(() => vm.ActiveTool.OnPress(vm, lastToolPoint));
            e.Handled = true;
        }
    }

    /// <summary>A right-click on an object selects it (unless it is part of the selection already) before the context menu opens.</summary>
    protected override void OnMouseRightButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseRightButtonDown(e);
        if (vm is null || gesture != Gesture.None || vm.CanvasMode is not null) return;
        Focus();
        var hit = Spruce.Core.Editing.HitTesting.Topmost(vm.Document, ToImage(e.GetPosition(this)), vm.HitTolerance);
        if (hit is null) vm.ClearSelection();
        else if (!vm.IsSelected(hit.Id)) vm.Select([hit.Id]);
    }

    /// <summary>A tool is in the middle of a mouse gesture (the button is down).</summary>
    public bool IsToolGestureActive => gesture == Gesture.Tool;

    /// <summary>
    /// Esc during a drag: the tool abandons its gesture (no undo step) and the rest of the mouse movement is ignored.
    /// Returns false when no tool gesture is running.
    /// </summary>
    public bool CancelToolGesture()
    {
        if (gesture != Gesture.Tool || vm is null) return false;
        gesture = Gesture.None;
        if (IsMouseCaptured) ReleaseMouseCapture();
        RunTool(() => vm.ActiveTool.OnCancel(vm));
        UpdateCursor();
        return true;
    }

    /// <summary>Drops the space-bar and pan state, e.g. when the window loses the focus and never sees the key release.</summary>
    public void CancelInput()
    {
        spaceHeld = false;
        if (IsMouseCaptured) ReleaseMouseCapture(); // ends a running gesture through OnLostMouseCapture
        UpdateCursor();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (vm is null || scroller is null) return;
        var image = ToImage(e.GetPosition(this));
        vm.SetCursorPosition(image.X >= 0 && image.Y >= 0 && image.X < vm.ImageWidth && image.Y < vm.ImageHeight ? image : null);

        if (gesture == Gesture.Pan)
        {
            var now = e.GetPosition(scroller);
            scroller.ScrollToHorizontalOffset(panStartH - (now.X - panStart.X));
            scroller.ScrollToVerticalOffset(panStartV - (now.Y - panStart.Y));
        }
        else if (gesture == Gesture.Tool)
        {
            lastToolPoint = ToToolPoint(e.GetPosition(this), toolGestureSnaps);
            RunTool(() => vm.ActiveTool.OnDrag(vm, lastToolPoint));
        }
        else if (vm.CanvasMode is { } mode && gesture is Gesture.Mode or Gesture.None)
        {
            lastToolPoint = ToToolPoint(e.GetPosition(this), mode.SnapsToGrid);
            RunTool(() => mode.OnMove(lastToolPoint));
            UpdateCursor();
        }
    }

    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        base.OnMouseUp(e);
        if (gesture == Gesture.None) return;
        if (gesture == Gesture.Pan && e.ChangedButton is MouseButton.Middle or MouseButton.Left) EndGesture();
        else if (gesture is Gesture.Tool or Gesture.Mode && e.ChangedButton == MouseButton.Left) EndGesture();
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        EndGesture(); // e.g. the window lost the focus mid-drag: finish the gesture instead of leaving it half done
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        if (gesture == Gesture.None) vm?.SetCursorPosition(null);
    }

    private void EndGesture()
    {
        var finished = gesture;
        gesture = Gesture.None;
        if (IsMouseCaptured) ReleaseMouseCapture();
        if (finished == Gesture.Tool && vm is not null) RunTool(() => vm.ActiveTool.OnRelease(vm, lastToolPoint));
        else if (finished == Gesture.Mode && vm?.CanvasMode is { } mode) RunTool(() => mode.OnRelease(lastToolPoint));
        UpdateCursor();
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        if (vm is null || scroller is null) return;
        if ((Keyboard.Modifiers & ModifierKeys.Control) != 0)
        {
            var viewport = e.GetPosition(scroller);
            pendingAnchor = (viewport, ToImage(e.GetPosition(this)));
            try
            {
                SetZoom(vm.Zoom * Math.Pow(WheelZoomPerNotch, e.Delta / 120.0));
            }
            finally
            {
                pendingAnchor = null;
            }
            e.Handled = true;
        }
        else if ((Keyboard.Modifiers & ModifierKeys.Shift) != 0)
        {
            scroller.ScrollToHorizontalOffset(scroller.HorizontalOffset - e.Delta);
            e.Handled = true;
        }
    }

    private void UpdateCursor() =>
        Cursor = gesture == Gesture.Pan ? Cursors.SizeAll : spaceHeld ? Cursors.Hand : vm?.CanvasMode?.Cursor ?? vm?.ActiveTool.Cursor ?? Cursors.Arrow;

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

    // ---- brushes ----------------------------------------------------------------------------------------

    private static Brush CreateCheckerboard()
    {
        var light = new SolidColorBrush(Colors.White);
        var dark = new SolidColorBrush(Color.FromRgb(0xE4, 0xE6, 0xE4));
        var drawing = new DrawingGroup();
        drawing.Children.Add(new GeometryDrawing(light, null, new RectangleGeometry(new Rect(0, 0, 16, 16))));
        drawing.Children.Add(new GeometryDrawing(dark, null, new RectangleGeometry(new Rect(0, 0, 8, 8))));
        drawing.Children.Add(new GeometryDrawing(dark, null, new RectangleGeometry(new Rect(8, 8, 8, 8))));
        var brush = new DrawingBrush(drawing)
        {
            TileMode = TileMode.Tile,
            ViewportUnits = BrushMappingMode.Absolute,
            Viewport = new Rect(0, 0, 16, 16),
            ViewboxUnits = BrushMappingMode.Absolute,
            Viewbox = new Rect(0, 0, 16, 16),
        };
        brush.Freeze();
        return brush;
    }
}
