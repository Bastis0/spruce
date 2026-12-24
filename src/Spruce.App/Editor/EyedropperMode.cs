using System;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using SkiaSharp;
using Spruce.Core.Rendering;
using static Spruce.App.Editor.Freezables;
using CorePoint = Spruce.Core.Geometry.Point;

namespace Spruce.App.Editor;

/// <summary>
/// The colour picker on the editor canvas: the cursor is an eyedropper, a small loupe with the colour value follows it, a click
/// takes the pixel colour of the flattened canvas picture (annotations included, image effects not) and hands "#RRGGBB" to the
/// caller. Esc, or a click that misses the picture's pixel, ends / is ignored without changing anything.
/// </summary>
public sealed class EyedropperMode : ICanvasMode
{
    private const int Radius = 5; // the loupe shows 11 x 11 pixels
    private const int Cells = 2 * Radius + 1;
    private const double CellSize = 10;
    private const double LoupeOffset = 20;

    private static readonly Lazy<Cursor> DropperCursor = new(CreateCursor);
    private static readonly Brush PanelBrush = Frozen(new SolidColorBrush(Color.FromArgb(235, 0x1C, 0x1F, 0x1D)));
    private static readonly Pen PanelPen = Frozen(new Pen(new SolidColorBrush(Color.FromRgb(0x1F, 0x5C, 0x3A)), 1));
    private static readonly Pen CentrePenOuter = Frozen(new Pen(Brushes.Black, 1));
    private static readonly Pen CentrePenInner = Frozen(new Pen(Brushes.White, 1));

    private readonly EditorViewModel vm;
    private readonly Action<string> apply;
    private CorePoint? hover;

    public EyedropperMode(EditorViewModel viewModel, Action<string> apply)
    {
        vm = viewModel;
        this.apply = apply;
    }

    public Cursor Cursor => DropperCursor.Value;

    public void OnPress(CorePoint p) => hover = p;

    public void OnMove(CorePoint p)
    {
        hover = p;
        vm.RedrawOverlay();
    }

    /// <summary>The click: takes the colour under the pointer. A click outside the picture is ignored, the mode stays.</summary>
    public void OnRelease(CorePoint p)
    {
        if (vm.ReadCanvasColors((int)Math.Floor(p.X), (int)Math.Floor(p.Y), 0) is not { } pixel || pixel[0] >> 24 == 0)
        {
            vm.StatusMessage = "Hier ist kein Bild – auf das Bild klicken (Esc bricht ab).";
            return;
        }
        var hex = PixelColor.ToHex((byte)(pixel[0] >> 16), (byte)(pixel[0] >> 8), (byte)pixel[0]);
        vm.EndCanvasMode(this);
        apply(hex);
    }

    public bool OnKeyDown(Key key, ModifierKeys modifiers)
    {
        if (key != Key.Escape) return false;
        Cancel();
        return true;
    }

    public void Cancel() => vm.EndCanvasMode(this);

    // ---- loupe ------------------------------------------------------------------------------------------

    public void Draw(DrawingContext dc, CanvasDrawContext context)
    {
        if (hover is not { } p) return;
        var x = (int)Math.Floor(p.X);
        var y = (int)Math.Floor(p.Y);
        if (vm.ReadCanvasColors(x, y, Radius) is not { } colors) return;

        var centre = colors[Radius * Cells + Radius];
        var inside = centre >> 24 != 0;
        var label = inside ? PixelColor.ToHex((byte)(centre >> 16), (byte)(centre >> 8), (byte)centre) : "außerhalb";
        var text = new FormattedText(label, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 12,
            Brushes.White, context.PixelsPerDip);

        const double padding = 6;
        var grid = Cells * CellSize;
        var panel = new Size(Math.Max(grid, text.Width) + 2 * padding, grid + text.Height + 3 * padding);
        var at = context.ToView(p);
        var left = at.X + LoupeOffset;
        var top = at.Y + LoupeOffset;
        if (left + panel.Width > context.ViewSize.Width) left = at.X - LoupeOffset - panel.Width; // flip to the other side near the edge
        if (top + panel.Height > context.ViewSize.Height) top = at.Y - LoupeOffset - panel.Height;
        left = Math.Max(2, left);
        top = Math.Max(2, top);

        dc.DrawRoundedRectangle(PanelBrush, PanelPen, new Rect(left, top, panel.Width, panel.Height), 4, 4);
        var gridLeft = left + (panel.Width - grid) / 2;
        var gridTop = top + padding;
        dc.PushClip(new RectangleGeometry(new Rect(gridLeft, gridTop, grid, grid)));
        dc.DrawRectangle(Brushes.Black, null, new Rect(gridLeft, gridTop, grid, grid));
        for (var row = 0; row < Cells; row++)
        {
            for (var col = 0; col < Cells; col++)
            {
                var c = colors[row * Cells + col];
                if (c >> 24 == 0) continue;
                var brush = new SolidColorBrush(Color.FromRgb((byte)(c >> 16), (byte)(c >> 8), (byte)c));
                brush.Freeze();
                dc.DrawRectangle(brush, null, new Rect(gridLeft + col * CellSize, gridTop + row * CellSize, CellSize, CellSize));
            }
        }
        dc.Pop();
        var cell = new Rect(gridLeft + Radius * CellSize, gridTop + Radius * CellSize, CellSize, CellSize);
        dc.DrawRectangle(null, CentrePenOuter, new Rect(cell.X - 0.5, cell.Y - 0.5, cell.Width + 1, cell.Height + 1));
        dc.DrawRectangle(null, CentrePenInner, new Rect(cell.X + 0.5, cell.Y + 0.5, cell.Width - 1, cell.Height - 1));

        dc.DrawText(text, new Point(left + (panel.Width - text.Width) / 2, gridTop + grid + padding));
    }

    // ---- cursor -----------------------------------------------------------------------------------------

    /// <summary>A 32 x 32 eyedropper with its tip as hot spot, drawn with Skia into a .cur; the crosshair when that fails.</summary>
    private static Cursor CreateCursor()
    {
        try
        {
            const int size = 32;
            using var bitmap = new SKBitmap(new SKImageInfo(size, size, SKColorType.Bgra8888, SKAlphaType.Premul));
            using (var canvas = new SKCanvas(bitmap))
            {
                canvas.Clear(SKColors.Transparent);
                using var outline = new SKPaint { Color = SKColors.White, IsStroke = true, StrokeWidth = 5, StrokeCap = SKStrokeCap.Round };
                using var body = new SKPaint { Color = new SKColor(0x1C, 0x1F, 0x1D), IsStroke = true, StrokeWidth = 3, StrokeCap = SKStrokeCap.Round };
                canvas.DrawLine(3, 29, 19, 13, outline); // pipette stem
                canvas.DrawCircle(24, 8, 5, outline);
                canvas.DrawLine(3, 29, 19, 13, body);
                canvas.DrawCircle(24, 8, 4, body);
            }

            using var cur = new MemoryStream();
            using var w = new BinaryWriter(cur);
            const int pixelBytes = size * size * 4;
            const int maskBytes = size * (size / 8);
            w.Write((short)0); // reserved
            w.Write((short)2); // type: cursor
            w.Write((short)1); // one image
            w.Write((byte)size);
            w.Write((byte)size);
            w.Write((byte)0); // colours
            w.Write((byte)0);
            w.Write((short)3); // hot spot x
            w.Write((short)28); // hot spot y
            w.Write(40 + pixelBytes + maskBytes);
            w.Write(22); // offset of the image data
            w.Write(40); // BITMAPINFOHEADER
            w.Write(size);
            w.Write(size * 2); // height counts the AND mask too
            w.Write((short)1);
            w.Write((short)32);
            w.Write(0);
            w.Write(pixelBytes + maskBytes);
            w.Write(0);
            w.Write(0);
            w.Write(0);
            w.Write(0);
            for (var row = size - 1; row >= 0; row--) // bottom-up rows, BGRA
            {
                for (var col = 0; col < size; col++)
                {
                    var c = bitmap.GetPixel(col, row);
                    w.Write(c.Blue);
                    w.Write(c.Green);
                    w.Write(c.Red);
                    w.Write(c.Alpha);
                }
            }
            w.Write(new byte[maskBytes]); // AND mask: the alpha channel decides
            w.Flush();
            cur.Position = 0;
            return new Cursor(cur);
        }
        catch (Exception ex)
        {
            AppLog.Error("Editor: Pipetten-Zeiger konnte nicht erstellt werden", ex);
            return Cursors.Cross;
        }
    }

}
