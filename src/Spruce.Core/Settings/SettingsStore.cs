using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Spruce.Core.Geometry;
using Spruce.Core.Storage;

namespace Spruce.Core.Settings;

/// <summary>Reads and writes SpruceData/settings.json. Loading never throws: trouble means defaults.</summary>
public sealed class SettingsStore(PathLayout layout)
{
    private static readonly JsonSerializerOptions Options = CreateOptions();

    /// <summary>
    /// Missing file gives defaults. A corrupt file gives defaults too and is kept as settings.json.bak
    /// so the next save does not destroy it.
    /// </summary>
    public AppSettings Load()
    {
        var path = layout.SettingsFile;
        string json;
        try
        {
            if (!File.Exists(path)) return new AppSettings();
            json = File.ReadAllText(path, Encoding.UTF8);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new AppSettings();
        }

        try
        {
            var settings = JsonSerializer.Deserialize<AppSettings>(json, Options);
            if (settings is not null) return Sanitize(settings);
        }
        catch (JsonException)
        {
            // fall through to backup
        }

        KeepCorruptFile(path);
        return new AppSettings();
    }

    public void Save(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var json = JsonSerializer.Serialize(settings, Options);
        FileWriter.WriteAtomic(layout.SettingsFile, new UTF8Encoding(false).GetBytes(json));
    }

    /// <summary>Values that parse but make no sense (hand-edited file) are replaced or clamped.</summary>
    private static AppSettings Sanitize(AppSettings s)
    {
        if (!WorkspaceRegistry.IsValidName(s.ActiveWorkspace)) s.ActiveWorkspace = WorkspaceRegistry.DefaultWorkspace;
        if (!IsHexColor(s.DefaultAnnotationColor)) s.DefaultAnnotationColor = "#1F5C3A";
        s.ThumbnailPixels = Math.Clamp(s.ThumbnailPixels, 60, 600);
        s.DefaultStrokeWidth = Math.Clamp(s.DefaultStrokeWidth, 1, 40);
        s.CaptureDelaySeconds = Math.Clamp(s.CaptureDelaySeconds, 0, 30);
        s.EditorGridSpacing = GridGeometry.ClampSpacing(s.EditorGridSpacing);
        s.EditorGridOpacityPercent = GridGeometry.ClampOpacityPercent(s.EditorGridOpacityPercent);
        return s;
    }

    private static bool IsHexColor(string? value) =>
        value is { Length: 7 } && value[0] == '#' && value.Skip(1).All(char.IsAsciiHexDigit);

    private static void KeepCorruptFile(string path)
    {
        try
        {
            File.Move(path, path + ".bak", overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // best effort; defaults are returned either way
        }
    }

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // keeps "Ctrl+X" and umlauts readable
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        };
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
        options.Converters.Add(new HotkeyJsonConverter());
        return options;
    }

    /// <summary>Hotkeys are stored as "Ctrl+PrintScreen"; unreadable text becomes "unassigned".</summary>
    private sealed class HotkeyJsonConverter : JsonConverter<Hotkey>
    {
        public override Hotkey Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            Hotkey.Parse(reader.GetString() ?? "") ?? Hotkey.None;

        public override void Write(Utf8JsonWriter writer, Hotkey value, JsonSerializerOptions options) =>
            writer.WriteStringValue(value.ToStorageString());
    }
}
