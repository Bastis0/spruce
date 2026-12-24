using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using Spruce.Core.Annotations;
using Spruce.Core.Editing;

namespace Spruce.App.Editor.Tools;

/// <summary>
/// The one list of tools; the toolbar, the shortcuts, the icons and the tool defaults are all generated from it.
/// New tool = one tool class (which declares its id, caption, shortcut, cursor, icon and prototype) + one line here.
/// Tools keep per-gesture state, so every editor window gets its own set of instances from <see cref="CreateTools"/>.
/// A tool that is incomplete (no prototype, duplicate id or shortcut) fails when the registry is first used, not at its first click.
/// </summary>
public static class ToolRegistry
{
    public static IReadOnlyList<Func<ITool>> All { get; } =
    [
        () => new SelectTool(),
        () => new ArrowTool(),
        () => new LineTool(),
        () => new RectTool(),
        () => new EllipseTool(),
        () => new FreehandTool(),
        () => new PolygonTool(),
        () => new StepTool(),
        () => new TextTool(),
        () => new CalloutTool(),
        () => new HighlightTool(),
        () => new ObfuscateTool(),
        () => new RedactTool(),
        () => new MagnifierTool(),
    ];

    static ToolRegistry() => Validate(CreateTools());

    public static IReadOnlyList<ITool> CreateTools() => All.Select(create => create()).ToList();

    /// <summary>The prototype factories of all drawing tools, for <see cref="ToolDefaults"/>.</summary>
    public static IEnumerable<KeyValuePair<string, Func<DefaultSeed, AnnotationObject>>> PrototypeFactories() =>
        CreateTools().Where(t => t.DrawsObjects)
            .Select(t => new KeyValuePair<string, Func<DefaultSeed, AnnotationObject>>(t.Id, seed => t.CreatePrototype(seed)!));

    /// <summary>Ids of the tools whose colour and width must not be written back to the settings.</summary>
    public static IReadOnlySet<string> ToolsWithoutColorPersistence() =>
        CreateTools().Where(t => !t.PersistsColorToSettings).Select(t => t.Id).ToHashSet();

    /// <summary>Throws InvalidOperationException naming the first problem of an incomplete tool set.</summary>
    public static void Validate(IReadOnlyList<ITool> tools)
    {
        var seed = new DefaultSeed("#1F5C3A", 4);
        var ids = new HashSet<string>();
        var keys = new HashSet<Key>();
        foreach (var tool in tools)
        {
            if (string.IsNullOrWhiteSpace(tool.Id)) throw new InvalidOperationException($"A tool ({tool.GetType().Name}) has no id.");
            if (!ids.Add(tool.Id)) throw new InvalidOperationException($"Tool id '{tool.Id}' is registered twice.");
            if (string.IsNullOrWhiteSpace(tool.Caption)) throw new InvalidOperationException($"Tool '{tool.Id}' has no caption.");
            if (string.IsNullOrWhiteSpace(tool.IconData)) throw new InvalidOperationException($"Tool '{tool.Id}' has no icon.");
            if (tool.Shortcut != Key.None && !keys.Add(tool.Shortcut)) throw new InvalidOperationException($"Shortcut {tool.Shortcut} is used by two tools.");
            if (tool.DrawsObjects && tool.CreatePrototype(seed) is null) throw new InvalidOperationException($"Tool '{tool.Id}' draws objects but declares no prototype.");
        }
    }
}
