using System;
using System.Windows.Controls;
using SkiaSharp;
using Spruce.App.Editor;
using Spruce.App.Editor.Tools;
using Spruce.Core.Annotations;
using Spruce.Core.Editing;
using Spruce.Core.Storage;
using CorePoint = Spruce.Core.Geometry.Point;

namespace Spruce.App.Tests;

/// <summary>
/// Zoom 100 % = one DEVICE pixel per image pixel, on every monitor scaling (B1). The canvas is laid out nowhere here, so
/// the picture sits at the margin (24 DIPs); the tests check the one view↔image mapping and what is derived from it.
/// </summary>
public sealed class CanvasMappingTests
{
    private static void WithCanvas(double pixelsPerDip, double zoom, Action<EditorViewModel, CanvasView> body) => Sta.Run(() =>
    {
        using var vm = new EditorViewModel(WorkspaceRegistry.DefaultWorkspace, "t", new WorkspaceStore(new PathLayout(TempDirectory.NewPath("spruce-canvas")) /* never written to */, "x"),
            "t.png", new SKBitmap(800, 500), new AnnotationDocument(), null, new ToolDefaults("#1F5C3A", 4, ToolRegistry.PrototypeFactories()));
        var canvas = new CanvasView();
        canvas.Attach(vm, new ScrollViewer());
        vm.PixelsPerDip = pixelsPerDip; // what the canvas reads from the monitor
        vm.Zoom = zoom;
        body(vm, canvas);
    });

    [Theory]
    [InlineData(1.0)]
    [InlineData(1.25)]
    [InlineData(1.5)]
    public void Hundertprozent_EinBildpixelIstGenauEinGeraetepixel_UndDerUrsprungLiegtAufEinemGeraetepixel(double ppd) =>
        WithCanvas(ppd, 1, (vm, canvas) =>
        {
            var origin = canvas.ToView(new CorePoint(0, 0));
            var far = canvas.ToView(new CorePoint(100, 40));

            Assert.Equal(100, (far.X - origin.X) * ppd, 9);
            Assert.Equal(40, (far.Y - origin.Y) * ppd, 9);
            Assert.Equal(Math.Round(origin.X * ppd), origin.X * ppd, 9);
            Assert.Equal(Math.Round(origin.Y * ppd), origin.Y * ppd, 9);
            Assert.Equal(1 / ppd, vm.ViewScale, 9);
        });

    [Theory]
    [InlineData(1.0, 1)]
    [InlineData(1.25, 1)]
    [InlineData(1.5, 1)]
    [InlineData(1.5, 2)]
    [InlineData(1.25, 0.37)]
    public void ToImageIstDieUmkehrungVonToView(double ppd, double zoom) =>
        WithCanvas(ppd, zoom, (_, canvas) =>
        {
            var p = new CorePoint(123.5, 456.25);
            var back = canvas.ToImage(canvas.ToView(p));
            Assert.Equal(p.X, back.X, 9);
            Assert.Equal(p.Y, back.Y, 9);
        });

    [Theory]
    [InlineData(1.0)]
    [InlineData(1.25)]
    [InlineData(1.5)]
    public void Zweihundertprozent_ZweiGeraetepixelJeBildpixel(double ppd) =>
        WithCanvas(ppd, 2, (_, canvas) =>
        {
            var a = canvas.ToView(new CorePoint(10, 10));
            var b = canvas.ToView(new CorePoint(11, 10));
            Assert.Equal(2, (b.X - a.X) * ppd, 9);
        });

    [Theory]
    [InlineData(1.0)]
    [InlineData(1.25)]
    [InlineData(1.5)]
    public void Toleranzen_BleibenAufDemBildschirmGleichGross(double ppd) =>
        WithCanvas(ppd, 1, (vm, _) =>
        {
            // 5 / 8 / 26 DIPs, whatever the monitor scaling
            Assert.Equal(5, vm.HitTolerance * vm.ViewScale, 9);
            Assert.Equal(8, vm.HandleTolerance * vm.ViewScale, 9);
            Assert.Equal(26, vm.HandleRotateOffset * vm.ViewScale, 9);
            Assert.Equal(5 * ppd, vm.HitTolerance, 9); // in image pixels at 100 %: more image pixels per DIP on a scaled monitor
        });

    [Fact]
    public void ZoomTextZeigtGeraetepixelProzent() =>
        WithCanvas(1.5, 1, (vm, _) => Assert.Equal("100 %", vm.ZoomText));
}
