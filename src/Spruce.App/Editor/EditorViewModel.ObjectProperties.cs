using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Spruce.Core.Annotations;
using Spruce.Core.Editing;
using Spruce.App.Workspace;
using System.Windows.Input;

namespace Spruce.App.Editor;

/// <summary>Property bar, type-specific part: fill, arrow ends, corner radius, font, step size and numbering, obfuscation.</summary>
public sealed partial class EditorViewModel
{
    public sealed record Option<T>(T Value, string Caption);

    public static readonly IReadOnlyList<Option<ArrowHead>> HeadOptions =
    [
        new(ArrowHead.None, "keine"), new(ArrowHead.Filled, "gefüllt"), new(ArrowHead.Open, "offen"), new(ArrowHead.Line, "Strich"),
    ];

    public static readonly IReadOnlyList<Option<ObfuscateMode>> ObfuscateModes =
    [
        new(ObfuscateMode.Pixelate, "Verpixeln"), new(ObfuscateMode.Blur, "Weichzeichnen"),
    ];

    public static readonly IReadOnlyList<string> FontFamilies = ["Segoe UI", "Arial", "Calibri", "Consolas"];

    public const double MinCornerRadius = 0, MaxCornerRadius = 60;
    public const double MinFontSize = 8, MaxFontSize = 96;
    public const double MinStepSize = StepObject.MinSize, MaxStepSize = StepObject.MaxSize;
    public const double MinStrength = 4, MaxStrength = 40;
    public const int MinNumberingStart = 0, MaxNumberingStart = 999;

    public bool ShowFill => Targets.Any(ObjectProperties.SupportsFill);
    public bool ShowHeads => Targets.Any(ObjectProperties.SupportsHeads);
    public bool ShowCurved => Targets.Any(ObjectProperties.SupportsCurved);
    public bool ShowCornerRadius => Targets.Any(ObjectProperties.SupportsCornerRadius);
    public bool ShowFontFamily => Targets.Any(ObjectProperties.SupportsFontFamily);
    public bool ShowFontSize => Targets.Any(ObjectProperties.SupportsFontSize);
    public bool ShowStepSize => Targets.Any(ObjectProperties.SupportsStepSize);
    public bool ShowObfuscate => Targets.Any(ObjectProperties.SupportsObfuscate);
    public bool ShowBorder => Targets.Any(ObjectProperties.SupportsBorder);

    /// <summary>Exactly one step is selected: the bar offers "Nummer" and the context menu "Schritt früher/später".</summary>
    public bool ShowStepOrder => SelectedStep is not null;

    private StepObject? SelectedStep => SelectedObjects is [StepObject step] ? step : null;

    /// <summary>"Beginnen bei" belongs to the whole picture; it is offered while placing steps or when a step is selected.</summary>
    public bool ShowNumbering => ActiveTool.ShowsNumbering || SelectedObjects.Any(ObjectProperties.SupportsStepSize);

    /// <summary>Fill colour as #RRGGBB; null (shown as an empty hex box) means no fill.</summary>
    public string? SelectionFill
    {
        get => Read(ObjectProperties.SupportsFill, ObjectProperties.GetFill, null);
        set
        {
            string? fill = string.IsNullOrEmpty(value) ? null : value.ToUpperInvariant();
            if (fill is not null && !IsHexColor(fill)) { OnChanged(nameof(SelectionFill)); return; }
            ChangeTargets(ObjectProperties.SupportsFill, o => !string.Equals(ObjectProperties.GetFill(o), fill, StringComparison.OrdinalIgnoreCase),
                o => ObjectProperties.SetFill(o, fill), "fill");
        }
    }

    /// <summary>Frame colour of a text box as #RRGGBB; null ("kein") means no frame.</summary>
    public string? SelectionBorder
    {
        get => Read(ObjectProperties.SupportsBorder, ObjectProperties.GetBorder, null);
        set
        {
            string? border = string.IsNullOrEmpty(value) ? null : value.ToUpperInvariant();
            if (border is not null && !IsHexColor(border)) { OnChanged(nameof(SelectionBorder)); return; }
            ChangeTargets(ObjectProperties.SupportsBorder, o => !string.Equals(ObjectProperties.GetBorder(o), border, StringComparison.OrdinalIgnoreCase),
                o => ObjectProperties.SetBorder(o, border), "border");
        }
    }

    /// <summary>
    /// "Nummer" of the selected step: typing another number moves the step to that place in the sequence (or the closest
    /// number there is), one undo step; the other steps renumber themselves.
    /// </summary>
    public int SelectedStepNumber
    {
        get => SelectedStep is { } step ? StepOrder.NumberOf(Document, step.Id) ?? 0 : 0;
        set
        {
            if (refreshingFromModel || SelectedStep is not { } step) return;
            if (!StepOrder.WouldMoveToNumber(Document, step.Id, value))
            {
                OnChanged(nameof(SelectedStepNumber)); // an out-of-range entry snaps back
                return;
            }
            Mutate(d => StepOrder.MoveToNumber(d, step.Id, value));
        }
    }

    /// <summary>
    /// "Weiter mit" of the selected step: the count continues with this number from here on (1, 2, 3, then 5, 6 …); empty
    /// means it simply counts on. One undo step per change.
    /// </summary>
    public string SelectedStepContinueAt
    {
        get => SelectedStep?.ContinueAt?.ToString(CultureInfo.InvariantCulture) ?? "";
        set
        {
            if (refreshingFromModel || SelectedStep is not { } step) return;
            int? jump = null;
            if (!string.IsNullOrWhiteSpace(value))
                jump = int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var number)
                    ? Math.Clamp(number, MinNumberingStart, MaxNumberingStart)
                    : step.ContinueAt;
            if (jump == step.ContinueAt)
            {
                OnChanged(nameof(SelectedStepContinueAt)); // an invalid entry snaps back
                return;
            }
            Mutate(_ => step.ContinueAt = jump);
        }
    }

    /// <summary>"Schritt früher" (−1) / "Schritt später" (+1): swaps the selected step with its neighbour in the sequence; one undo step.</summary>
    public void MoveSelectedStep(int delta)
    {
        if (!CanMoveSelectedStep(delta) || SelectedStep is not { } step) return;
        Mutate(d => StepOrder.Move(d, step.Id, delta));
    }

    private bool CanMoveSelectedStep(int delta) =>
        !IsReadOnly && SelectedStep is { } step && StepOrder.CanMove(Document, step.Id, delta);

    private ICommand? stepEarlierCommand, stepLaterCommand;
    public ICommand StepEarlierCommand => stepEarlierCommand ??= new RelayCommand(_ => MoveSelectedStep(-1), () => CanMoveSelectedStep(-1));
    public ICommand StepLaterCommand => stepLaterCommand ??= new RelayCommand(_ => MoveSelectedStep(+1), () => CanMoveSelectedStep(+1));

    public ArrowHead SelectionStartHead
    {
        get => Read(ObjectProperties.SupportsHeads, StartHeadOf, ArrowHead.None);
        set => ChangeTargets(ObjectProperties.SupportsHeads, o => StartHeadOf(o) != value, o => SetStartHead(o, value), "starthead");
    }

    public ArrowHead SelectionEndHead
    {
        get => Read(ObjectProperties.SupportsHeads, EndHeadOf, ArrowHead.Filled);
        set => ChangeTargets(ObjectProperties.SupportsHeads, o => EndHeadOf(o) != value, o => SetEndHead(o, value), "endhead");
    }

    public bool SelectionCurved
    {
        get => Read(ObjectProperties.SupportsCurved, o => ((ArrowObject)o).Curved, false);
        set => ChangeTargets(ObjectProperties.SupportsCurved, o => ((ArrowObject)o).Curved != value, o => ((ArrowObject)o).Curved = value, "curved");
    }

    public double SelectionCornerRadius
    {
        get => Read(ObjectProperties.SupportsCornerRadius, o => ((RectObject)o).CornerRadius, 0.0);
        set
        {
            var radius = Math.Clamp(Math.Round(value), MinCornerRadius, MaxCornerRadius);
            ChangeTargets(ObjectProperties.SupportsCornerRadius, o => Math.Abs(((RectObject)o).CornerRadius - radius) > 1e-9, o => ((RectObject)o).CornerRadius = radius, "radius");
        }
    }

    public string SelectionFontFamily
    {
        get => Read(ObjectProperties.SupportsFontFamily, o => ((TextObject)o).FontFamily, "Segoe UI");
        set => ChangeTargets(ObjectProperties.SupportsFontFamily, o => ((TextObject)o).FontFamily != value, o => ((TextObject)o).FontFamily = value, "font");
    }

    public double SelectionFontSize
    {
        get => Read(ObjectProperties.SupportsFontSize, FontSizeOf, 18.0);
        set
        {
            var size = Math.Clamp(Math.Round(value), MinFontSize, MaxFontSize);
            ChangeTargets(ObjectProperties.SupportsFontSize, o => Math.Abs(FontSizeOf(o) - size) > 1e-9, o => SetFontSize(o, size), "fontsize");
        }
    }

    public double SelectionStepSize
    {
        get => Read(ObjectProperties.SupportsStepSize, o => ((StepObject)o).Size, 32.0);
        set
        {
            var size = Math.Clamp(Math.Round(value), MinStepSize, MaxStepSize);
            ChangeTargets(ObjectProperties.SupportsStepSize, o => Math.Abs(((StepObject)o).Size - size) > 1e-9, o => ((StepObject)o).Size = size, "stepsize");
        }
    }

    public ObfuscateMode SelectionObfuscateMode
    {
        get => Read(ObjectProperties.SupportsObfuscate, o => ((ObfuscateObject)o).Mode, ObfuscateMode.Pixelate);
        set => ChangeTargets(ObjectProperties.SupportsObfuscate, o => ((ObfuscateObject)o).Mode != value, o => ((ObfuscateObject)o).Mode = value, "obfmode");
    }

    public double SelectionStrength
    {
        get => Read(ObjectProperties.SupportsObfuscate, o => ((ObfuscateObject)o).Strength, 12.0);
        set
        {
            var strength = Math.Clamp(Math.Round(value), MinStrength, MaxStrength);
            ChangeTargets(ObjectProperties.SupportsObfuscate, o => Math.Abs(((ObfuscateObject)o).Strength - strength) > 1e-9, o => ((ObfuscateObject)o).Strength = strength, "strength");
        }
    }

    /// <summary>First number of the step sequence of this picture ("Beginnen bei"); changes the document, so it is undoable.</summary>
    public int NumberingStart
    {
        get => Document.NumberingStart;
        set
        {
            if (refreshingFromModel) return;
            var start = Math.Clamp(value, MinNumberingStart, MaxNumberingStart);
            if (start == Document.NumberingStart)
            {
                OnChanged(nameof(NumberingStart)); // an out-of-range entry snaps back
                return;
            }
            Mutate(d => d.NumberingStart = start, "numbering");
        }
    }

    private static ArrowHead StartHeadOf(AnnotationObject o) => o is ArrowObject a ? a.StartHead : ((LineObject)o).StartHead;
    private static ArrowHead EndHeadOf(AnnotationObject o) => o is ArrowObject a ? a.EndHead : ((LineObject)o).EndHead;

    private static void SetStartHead(AnnotationObject o, ArrowHead head)
    {
        if (o is ArrowObject a) a.StartHead = head;
        else ((LineObject)o).StartHead = head;
    }

    private static void SetEndHead(AnnotationObject o, ArrowHead head)
    {
        if (o is ArrowObject a) a.EndHead = head;
        else ((LineObject)o).EndHead = head;
    }

    private static double FontSizeOf(AnnotationObject o) => o is TextObject t ? t.FontSize : ((CalloutObject)o).FontSize;

    private static void SetFontSize(AnnotationObject o, double size)
    {
        if (o is TextObject t) t.FontSize = size;
        else ((CalloutObject)o).FontSize = size;
    }
}
