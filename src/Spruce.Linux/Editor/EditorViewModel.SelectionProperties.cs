using System;
using System.Collections.Generic;
using System.Linq;
using Spruce.Core.Annotations;
using Spruce.Core.Editing;

namespace Spruce.Linux.Editor;

/// <summary>
/// Property bar, common part: colour, width, dash, shadow and opacity. The bar edits the selected objects; with nothing
/// selected it edits the remembered defaults of the active drawing tool (the prototype of the next object). Reads come
/// from the first target that supports a property, writes go to all targets that do, through <see cref="Mutate"/> for
/// document objects. The properties specific to single object types are in EditorViewModel.ObjectProperties.cs.
/// </summary>
public sealed partial class EditorViewModel
{
    public const double MinWidth = 1;
    public const double MaxWidth = 40;
    public const double MinOpacityPercent = 0;
    public const double MaxOpacityPercent = 100;

    public static readonly IReadOnlyList<string> Palette =
    [
        "#1F5C3A", "#2E7D52", "#00897B", "#1A73E8",
        "#F9AB00", "#E8710A", "#D93025", "#EC407A",
        "#8E44AD", "#1C1F1D", "#6B726E", "#FFFFFF",
    ];

    // While the property bar is refreshed from a new selection, controls may push a coerced value back (a slider
    // clamping to its range). Such echoes are not user edits and must never change the document.
    private bool refreshingFromModel;

    /// <summary>What the bar shows and edits: the selection, else the prototype of the active tool (none for the selection tool).</summary>
    private IReadOnlyList<AnnotationObject> Targets =>
        SelectedIds.Count > 0 ? SelectedObjects
        : Defaults.Prototype(ActiveTool.Id) is { } prototype ? [prototype]
        : [];

    public bool ShowColor => Targets.Any(ObjectProperties.SupportsColor);
    public bool ShowWidth => Targets.Any(ObjectProperties.SupportsWidth);
    public bool ShowDash => Targets.Any(ObjectProperties.SupportsDash);
    public bool ShowShadow => Targets.Any(ObjectProperties.SupportsShadow);
    public bool ShowOpacity => Targets.Any(ObjectProperties.SupportsOpacity);
    public bool HasSelection => SelectedIds.Count > 0;

    /// <summary>The bar shows the defaults of a drawing tool, not of an object.</summary>
    public bool ShowsToolDefaults => SelectedIds.Count == 0 && Defaults.Has(ActiveTool.Id);

    /// <summary>The "nothing to show" hint of the selection tool.</summary>
    public bool ShowEmptyHint => Targets.Count == 0;

    public string SelectionColor
    {
        get => Read(ObjectProperties.SupportsColor, ObjectProperties.GetColor, AnnotationObject.DefaultColor);
        set
        {
            if (!IsHexColor(value)) { OnChanged(nameof(SelectionColor)); return; }
            var color = value.ToUpperInvariant();
            ChangeTargets(ObjectProperties.SupportsColor, o => !string.Equals(ObjectProperties.GetColor(o), color, StringComparison.OrdinalIgnoreCase),
                o => ObjectProperties.SetColor(o, color), "color");
        }
    }

    public double SelectionWidth
    {
        get => Read(ObjectProperties.SupportsWidth, o => o.Width, 4.0);
        set
        {
            var width = Math.Clamp(Math.Round(value), MinWidth, MaxWidth);
            ChangeTargets(ObjectProperties.SupportsWidth, o => Math.Abs(o.Width - width) > 1e-9, o => o.Width = width, "width");
        }
    }

    public DashStyle SelectionDash
    {
        get => Read(ObjectProperties.SupportsDash, o => o.Dash, DashStyle.Solid);
        set => ChangeTargets(ObjectProperties.SupportsDash, o => o.Dash != value, o => o.Dash = value, "dash");
    }

    public bool SelectionShadow
    {
        get => Read(ObjectProperties.SupportsShadow, o => o.Shadow, false);
        set => ChangeTargets(ObjectProperties.SupportsShadow, o => o.Shadow != value, o => o.Shadow = value, "shadow");
    }

    /// <summary>Opacity in percent (0–100).</summary>
    public double SelectionOpacity
    {
        get => Math.Round(Read(ObjectProperties.SupportsOpacity, o => o.Opacity, 1.0) * 100);
        set
        {
            var opacity = Math.Clamp(value, MinOpacityPercent, MaxOpacityPercent) / 100;
            ChangeTargets(ObjectProperties.SupportsOpacity, o => Math.Abs(o.Opacity - opacity) > 1e-9, o => o.Opacity = opacity, "opacity");
        }
    }

    private T Read<T>(Func<AnnotationObject, bool> supports, Func<AnnotationObject, T> get, T fallback)
    {
        foreach (var target in Targets)
            if (supports(target)) return get(target);
        return fallback;
    }

    /// <summary>
    /// Changes only targets whose value really differs, and does not even push an undo step when there are none.
    /// Nothing selected: edits the active tool's defaults instead (no undo step, never the document); a selected object
    /// is changed and, when it is of the active tool's type, the tool's defaults follow (<see cref="ToolDefaults.EditFromSelection"/>).
    /// </summary>
    private void ChangeTargets(Func<AnnotationObject, bool> supports, Func<AnnotationObject, bool> differs, Action<AnnotationObject> apply, string key)
    {
        if (refreshingFromModel) return;
        if (SelectedIds.Count == 0)
        {
            if (Defaults.Prototype(ActiveTool.Id) is { } prototype && supports(prototype) && differs(prototype))
            {
                Defaults.Edit(ActiveTool.Id, apply);
                RaiseSelectionProperties();
            }
            return;
        }

        var ids = SelectedIds.ToHashSet();
        if (!Document.Objects.Any(o => ids.Contains(o.Id) && supports(o) && differs(o))) return;
        var edited = SelectedObjects.Where(supports).ToList();
        Mutate(d =>
        {
            foreach (var o in d.Objects.Where(o => ids.Contains(o.Id) && supports(o))) apply(o);
        }, key);
        // Recolouring an arrow with the arrow tool active also colours the next arrow; other types and the selection tool leave the defaults alone.
        Defaults.EditFromSelection(ActiveTool.Id, edited, apply);
    }

    private static readonly string[] PropertyNames =
    [
        nameof(HasSelection), nameof(ShowsToolDefaults), nameof(ShowEmptyHint),
        nameof(ShowColor), nameof(ShowWidth), nameof(ShowDash), nameof(ShowShadow), nameof(ShowOpacity),
        nameof(SelectionColor), nameof(SelectionWidth), nameof(SelectionDash), nameof(SelectionShadow), nameof(SelectionOpacity),
        nameof(ShowFill), nameof(ShowHeads), nameof(ShowCurved), nameof(ShowCornerRadius), nameof(ShowFontFamily), nameof(ShowFontSize),
        nameof(ShowStepSize), nameof(ShowNumbering), nameof(ShowObfuscate),
        nameof(SelectionFill), nameof(SelectionStartHead), nameof(SelectionEndHead), nameof(SelectionCurved), nameof(SelectionCornerRadius),
        nameof(SelectionFontFamily), nameof(SelectionFontSize), nameof(SelectionStepSize), nameof(NumberingStart),
        nameof(SelectionObfuscateMode), nameof(SelectionStrength),
        nameof(ShowBorder), nameof(SelectionBorder), nameof(ShowStepOrder), nameof(SelectedStepNumber), nameof(SelectedStepContinueAt),
    ];

    private void RaiseSelectionProperties()
    {
        RaiseCommands();
        refreshingFromModel = true;
        try
        {
            foreach (var name in PropertyNames) OnChanged(name);
        }
        finally
        {
            refreshingFromModel = false;
        }
    }

    private static bool IsHexColor(string? value) =>
        value is { Length: 7 } && value[0] == '#' && value.Skip(1).All(Uri.IsHexDigit);
}
