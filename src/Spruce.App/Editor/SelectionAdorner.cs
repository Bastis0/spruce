using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using Spruce.Core.Annotations;
using Spruce.Core.Editing;
using CorePoint = Spruce.Core.Geometry.Point;
using CoreRect = Spruce.Core.Geometry.Rect;

namespace Spruce.App.Editor;

/// <summary>
/// Draws the selection frames, grips and the rubber band above the picture. Nothing here is ever part of the image:
/// it only paints into the canvas' <see cref="DrawingContext"/>. Grip sizes are screen pixels, whatever the zoom.
/// </summary>
internal static class SelectionAdorner
{
    private const double GripSize = 8;
    private const double SourceGripSize = 6;

    private static readonly Brush Accent = Frozen(new SolidColorBrush(Color.FromRgb(0x1F, 0x5C, 0x3A)));
    private static readonly Brush AccentLight = Frozen(new SolidColorBrush(Color.FromRgb(0x2E, 0x7D, 0x52)));
    private static readonly Brush White = Frozen(new SolidColorBrush(Colors.White));
    private static readonly Brush BandFill = Frozen(new SolidColorBrush(Color.FromArgb(0x2A, 0x2E, 0x7D, 0x52)));
    private static readonly Pen Halo = FrozenPen(White, 3);
    private static readonly Pen Frame = FrozenPen(Accent, 1);
    private static readonly Pen DashedFrame = FrozenPen(AccentLight, 1, new System.Windows.Media.DashStyle(new double[] { 4, 3 }, 0));
    private static readonly Pen DashedHalo = FrozenPen(White, 3);
    private static readonly Pen GripPen = FrozenPen(Accent, 1.5);

    public static void Draw(DrawingContext dc, IReadOnlyList<AnnotationObject> selected, CoreRect? band, Func<CorePoint, Point> toView, double rotateOffset)
    {
        var single = selected.Count == 1;
        foreach (var obj in selected)
        {
            if (obj is not (ArrowObject or LineObject)) DrawFrame(dc, obj, toView);
            if (obj is MagnifierObject m) DrawSourceFrame(dc, m, toView);
            if (single) DrawGrips(dc, obj, toView, rotateOffset);
        }

        if (!single && selected.Count > 1)
        {
            var union = Union(selected);
            var a = toView(new CorePoint(union.X, union.Y));
            var b = toView(new CorePoint(union.X + union.W, union.Y + union.H));
            var rect = new Rect(a, b);
            dc.DrawRectangle(null, DashedHalo, rect);
            dc.DrawRectangle(null, DashedFrame, rect);
        }

        if (band is { } r)
        {
            var rect = new Rect(toView(new CorePoint(r.X, r.Y)), toView(new CorePoint(r.X + r.W, r.Y + r.H)));
            dc.DrawRectangle(BandFill, DashedFrame, rect);
        }
    }

    private static void DrawFrame(DrawingContext dc, AnnotationObject obj, Func<CorePoint, Point> toView)
    {
        var f = HitTesting.FrameOf(obj);
        var corners = new[]
        {
            new CorePoint(f.X, f.Y), new CorePoint(f.X + f.W, f.Y), new CorePoint(f.X + f.W, f.Y + f.H), new CorePoint(f.X, f.Y + f.H),
        };
        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            ctx.BeginFigure(toView(HitTesting.ToWorld(obj, corners[0])), false, true);
            for (var i = 1; i < 4; i++) ctx.LineTo(toView(HitTesting.ToWorld(obj, corners[i])), true, false);
        }
        geometry.Freeze();
        dc.DrawGeometry(null, Halo, geometry);
        dc.DrawGeometry(null, Frame, geometry);
    }

    private static void DrawSourceFrame(DrawingContext dc, MagnifierObject m, Func<CorePoint, Point> toView)
    {
        var s = m.SourceBounds;
        var rect = new Rect(toView(new CorePoint(s.X, s.Y)), toView(new CorePoint(s.X + s.W, s.Y + s.H)));
        dc.DrawRectangle(null, DashedHalo, rect);
        dc.DrawRectangle(null, DashedFrame, rect);
    }

    private static void DrawGrips(DrawingContext dc, AnnotationObject obj, Func<CorePoint, Point> toView, double rotateOffset)
    {
        Point? top = null;
        foreach (var (handle, position) in HitTesting.HandlesOf(obj, rotateOffset))
        {
            var p = toView(position);
            if (handle == Handle.Top) top = p;
            if (handle == Handle.Rotate)
            {
                var from = top ?? toView(HitTesting.ToWorld(obj, new CorePoint(HitTesting.CenterOf(obj).X, HitTesting.FrameOf(obj).Y)));
                dc.DrawLine(Halo, from, p);
                dc.DrawLine(Frame, from, p);
                dc.DrawEllipse(White, GripPen, p, GripSize / 2 + 1, GripSize / 2 + 1);
            }
            else
            {
                DrawSquare(dc, p, GripSize);
            }
        }
        if (obj is MagnifierObject m)
            foreach (var (_, position) in HitTesting.SourceHandlesOf(m))
                DrawSquare(dc, toView(position), SourceGripSize);
    }

    private static void DrawSquare(DrawingContext dc, Point center, double size) =>
        dc.DrawRectangle(White, GripPen, new Rect(center.X - size / 2, center.Y - size / 2, size, size));

    private static CoreRect Union(IReadOnlyList<AnnotationObject> objects)
    {
        double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
        foreach (var o in objects)
        {
            var b = HitTesting.BoundsOf(o);
            minX = Math.Min(minX, b.X);
            minY = Math.Min(minY, b.Y);
            maxX = Math.Max(maxX, b.X + b.W);
            maxY = Math.Max(maxY, b.Y + b.H);
        }
        return new CoreRect(minX, minY, maxX - minX, maxY - minY);
    }

    private static T Frozen<T>(T freezable) where T : Freezable
    {
        freezable.Freeze();
        return freezable;
    }

    private static Pen FrozenPen(Brush brush, double thickness, System.Windows.Media.DashStyle? dash = null)
    {
        var pen = new Pen(brush, thickness);
        if (dash is not null) pen.DashStyle = dash;
        pen.Freeze();
        return pen;
    }
}
