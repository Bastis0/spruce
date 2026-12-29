using System.Linq;
using System.Windows.Input;
using Spruce.Core.Annotations;
using Spruce.Core.Editing;
using Spruce.Core.Geometry;

namespace Spruce.App.Editor.Tools;

/// <summary>
/// Numbered step: every click places the next one (the number is derived by <see cref="StepNumbering"/>, never stored).
/// The pointer can still be dragged before release to fine-tune the position. A click on an existing step selects and
/// moves that step instead of placing another one on top of it; dragging a grip of the selected step resizes it, and the
/// next steps take over that size (like the "Größe" slider).
/// </summary>
public sealed class StepTool() : ToolBase("step", "Schritt", Key.N, Cursors.Cross, Icon)
{
    private const string Icon = "M12,3 A9,9 0 1 0 12,21 A9,9 0 1 0 12,3 Z M10,10.2 L12.7,8 L12.7,16";

    private readonly SelectTool selectTool = new();
    private enum Mode { None, Placing, Selecting }

    private Mode mode;
    private string? stepId;
    private double? sizeBefore; // set while a grip of the selected step is dragged

    public override bool ShowsNumbering => true;

    public override AnnotationObject? CreatePrototype(DefaultSeed seed) =>
        new StepObject { Fill = seed.Color, TextColor = ObjectProperties.ContrastTextColor(seed.Color) };

    public override bool GrabsGrip(EditorViewModel vm, Point p) =>
        vm.SelectedObjects is [StepObject step] && HitTesting.HandleAt(step, p, vm.HandleTolerance) is not null;

    public override void OnPress(EditorViewModel vm, Point p)
    {
        sizeBefore = GrabsGrip(vm, p) ? ((StepObject)vm.SelectedObjects[0]).Size : null;
        if (sizeBefore is not null || HitTesting.Topmost(vm.Document, p, vm.HitTolerance) is StepObject)
        {
            mode = Mode.Selecting;
            selectTool.OnPress(vm, p);
            return;
        }

        var step = (StepObject)vm.CreateObject(Id);
        step.At = p;
        vm.BeginGesture();
        if (!vm.Mutate(d => d.Objects.Add(step)))
        {
            vm.EndGesture(); // read-only document
            return;
        }
        mode = Mode.Placing;
        stepId = step.Id;
        vm.Select([step.Id]);
    }

    public override void OnDrag(EditorViewModel vm, Point p)
    {
        switch (mode)
        {
            case Mode.Selecting:
                selectTool.OnDrag(vm, p);
                break;
            case Mode.Placing:
                vm.Mutate(d =>
                {
                    if (d.Objects.FirstOrDefault(o => o.Id == stepId) is StepObject step) step.At = p;
                });
                break;
        }
    }

    public override void OnRelease(EditorViewModel vm, Point p)
    {
        switch (mode)
        {
            case Mode.Selecting:
                selectTool.OnRelease(vm, p);
                if (sizeBefore is { } before && vm.SelectedObjects is [StepObject resized] && resized.Size != before)
                    vm.Defaults.Edit(Id, o => ((StepObject)o).Size = resized.Size);
                break;
            case Mode.Placing:
                vm.EndGesture();
                break;
        }
        mode = Mode.None;
    }

    public override void OnCancel(EditorViewModel vm)
    {
        if (mode == Mode.Placing) vm.CancelGesture();
        else if (mode == Mode.Selecting) selectTool.OnCancel(vm);
        mode = Mode.None;
    }
}
