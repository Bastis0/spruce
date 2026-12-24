using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Spruce.Core.Annotations;
using Spruce.Core.Storage;

namespace Spruce.Core.Editing;

/// <summary>
/// Keeps the last used properties of every tool across restarts, in SpruceData/tool-defaults.json:
/// <c>{ "format": 1, "tools": { "rect": { "type": "rect", ... }, ... } }</c>. Each entry is an annotation object in the
/// sidecar format (<see cref="AnnotationJson"/>), so every property an object has — colour, corners, fill, arrow heads,
/// font size, step size … — is kept without a list to maintain. Reading never fails: a missing or broken file, an unknown
/// tool or an entry of the wrong type simply leaves those tools at their start values.
/// </summary>
public static class ToolDefaultsStore
{
    private const int Format = 1;

    /// <summary>Writes the current prototypes of all tools (atomically).</summary>
    public static void Save(string path, ToolDefaults defaults)
    {
        var tools = new JsonObject();
        foreach (var id in defaults.ToolIds.OrderBy(i => i, StringComparer.Ordinal))
        {
            if (defaults.Prototype(id) is not { } prototype) continue;
            var document = new AnnotationDocument();
            document.Objects.Add(prototype);
            var node = JsonNode.Parse(AnnotationJson.Serialize(document))!["objects"]![0]!;
            tools[id] = node.DeepClone();
        }
        var root = new JsonObject { ["format"] = Format, ["tools"] = tools };
        var json = root.ToJsonString(new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        FileWriter.WriteAtomic(path, Encoding.UTF8.GetBytes(json));
    }

    /// <summary>Restores the stored prototypes into <paramref name="defaults"/>; returns how many tools were restored.</summary>
    public static int Load(string path, ToolDefaults defaults)
    {
        JsonObject? tools;
        try
        {
            if (!File.Exists(path)) return 0;
            var root = JsonNode.Parse(File.ReadAllText(path)) as JsonObject;
            if (root?["format"]?.GetValueKind() != JsonValueKind.Number || root["format"]!.GetValue<int>() != Format) return 0;
            tools = root["tools"] as JsonObject;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException or FormatException)
        {
            return 0;
        }
        if (tools is null) return 0;

        var restored = 0;
        foreach (var (id, node) in tools)
        {
            if (node is not JsonObject entry || !defaults.Has(id)) continue;
            try
            {
                var wrapper = new JsonObject { ["format"] = Format, ["objects"] = new JsonArray(entry.DeepClone()) };
                var stored = AnnotationJson.Deserialize(wrapper.ToJsonString()).Objects[0];
                if (defaults.Restore(id, stored)) restored++;
            }
            catch (Exception ex) when (ex is UnsupportedFormatException or JsonException or InvalidOperationException or FormatException)
            {
                // one unreadable entry costs only that tool its remembered values
            }
        }
        return restored;
    }
}
