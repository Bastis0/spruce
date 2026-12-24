using Spruce.Core.Annotations;

namespace Spruce.Core.Editing;

/// <summary>The session's start values a tool builds its prototype from (the settings' colour and stroke width).</summary>
public readonly record struct DefaultSeed(string Color, double Width);

/// <summary>
/// The remembered properties of each drawing tool for one session. Every tool owns a prototype object (never part of a
/// document), built by the factory the tool declares: a new object is a copy of it with a fresh id, and the property bar
/// edits the prototype while nothing is selected - or, when an object of the tool's own type is selected, the object and
/// the prototype together (the next object takes over what the user just changed). Other changes never touch it.
/// </summary>
public sealed class ToolDefaults
{
    private readonly Dictionary<string, AnnotationObject> prototypes = new();

    /// <param name="color">Start colour of the stroke tools (the setting).</param>
    /// <param name="strokeWidth">Start stroke width (the setting).</param>
    /// <param name="factories">Tool id to the factory of its prototype; a missing or failing factory is an error right here, not at the first click.</param>
    public ToolDefaults(string color, double strokeWidth, IEnumerable<KeyValuePair<string, Func<DefaultSeed, AnnotationObject>>> factories)
    {
        var seed = new DefaultSeed(color, strokeWidth);
        foreach (var (id, factory) in factories)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("A tool without an id cannot have defaults.", nameof(factories));
            if (factory is null) throw new ArgumentException($"Tool '{id}' declares no prototype.", nameof(factories));
            var prototype = factory(seed) ?? throw new ArgumentException($"Tool '{id}' built no prototype.", nameof(factories));
            if (!prototypes.TryAdd(id, prototype)) throw new ArgumentException($"Tool id '{id}' is registered twice.", nameof(factories));
        }
    }

    /// <summary>A prototype was edited: tool id and the prototype after the edit.</summary>
    public event Action<string, AnnotationObject>? Changed;

    public bool Has(string toolId) => prototypes.ContainsKey(toolId);

    /// <summary>The ids of all tools that have defaults.</summary>
    public IEnumerable<string> ToolIds => prototypes.Keys;

    /// <summary>
    /// Puts a stored prototype in place of a tool's start values (restoring the last session). Refused — false — for an
    /// unknown tool or an object of another type than the tool draws. Raises no <see cref="Changed"/>: restoring is no edit.
    /// </summary>
    public bool Restore(string toolId, AnnotationObject stored)
    {
        if (!prototypes.TryGetValue(toolId, out var current) || current.GetType() != stored.GetType()) return false;
        prototypes[toolId] = stored;
        return true;
    }

    /// <summary>The live prototype of a tool, or null for tools that draw nothing (selection).</summary>
    public AnnotationObject? Prototype(string toolId) => prototypes.GetValueOrDefault(toolId);

    /// <summary>A new object with the tool's remembered properties and a fresh id.</summary>
    public AnnotationObject CreateObject(string toolId)
    {
        var prototype = prototypes[toolId];
        var scratch = new AnnotationDocument();
        scratch.Objects.Add(prototype);
        var copy = AnnotationJson.Deserialize(AnnotationJson.Serialize(scratch)).Objects[0];
        copy.Id = Guid.NewGuid().ToString("N")[..8];
        return copy;
    }

    /// <summary>Changes the remembered properties of a tool; unknown tools are ignored.</summary>
    public void Edit(string toolId, Action<AnnotationObject> change)
    {
        if (!prototypes.TryGetValue(toolId, out var prototype)) return;
        change(prototype);
        Changed?.Invoke(toolId, prototype);
    }

    /// <summary>
    /// A property of already placed objects was changed: when one of them is of the type this tool draws, the same change
    /// becomes the tool's default. Objects of other types and tools without defaults (selection) leave the defaults alone.
    /// </summary>
    public void EditFromSelection(string toolId, IEnumerable<AnnotationObject> selection, Action<AnnotationObject> change)
    {
        if (!prototypes.TryGetValue(toolId, out var prototype)) return;
        if (selection.Any(o => o.GetType() == prototype.GetType())) Edit(toolId, change);
    }
}
