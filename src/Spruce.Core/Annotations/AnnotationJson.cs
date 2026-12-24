using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Spruce.Core.Geometry;

namespace Spruce.Core.Annotations;

/// <summary>Reads and writes the annotation sidecar file (JSON format v1).</summary>
public static class AnnotationJson
{
    public const int CurrentFormat = 1;

    /// <summary>The single name-to-type map. Adding a tool means adding one line here.</summary>
    private static readonly Dictionary<string, Type> ObjectTypes = new()
    {
        ["arrow"] = typeof(ArrowObject),
        ["line"] = typeof(LineObject),
        ["rect"] = typeof(RectObject),
        ["ellipse"] = typeof(EllipseObject),
        ["freehand"] = typeof(FreehandObject),
        ["step"] = typeof(StepObject),
        ["text"] = typeof(TextObject),
        ["callout"] = typeof(CalloutObject),
        ["highlight"] = typeof(HighlightObject),
        ["blur"] = typeof(ObfuscateObject),
        ["redact"] = typeof(RedactObject),
        ["magnifier"] = typeof(MagnifierObject),
    };

    private static readonly JsonSerializerOptions Options = CreateOptions();

    public static string Serialize(AnnotationDocument document) =>
        JsonSerializer.Serialize(document, Options);

    public static AnnotationDocument Deserialize(string json)
    {
        try
        {
            var root = JsonNode.Parse(json) as JsonObject
                ?? throw new UnsupportedFormatException("Die Annotationsdatei enthält kein JSON-Objekt.");

            var formatNode = root["format"];
            int? format = formatNode is JsonValue v && v.TryGetValue<int>(out var f) ? f : null;
            if (format != CurrentFormat)
                throw new UnsupportedFormatException(
                    $"Annotationsformat {(formatNode?.ToJsonString() ?? "(fehlt)")} wird nicht unterstützt; erwartet wird Format {CurrentFormat}.");

            return root.Deserialize<AnnotationDocument>(Options)!;
        }
        catch (JsonException ex)
        {
            throw new UnsupportedFormatException($"Die Annotationsdatei ist kein gültiges JSON: {ex.Message}", ex);
        }
    }

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        };
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
        options.Converters.Add(new PointConverter());
        options.Converters.Add(new RectConverter());
        options.Converters.Add(new AnnotationObjectConverter());
        return options;
    }

    /// <summary>Dispatches on the "type" field. Applies to the base type only, so concrete types serialize normally.</summary>
    private sealed class AnnotationObjectConverter : JsonConverter<AnnotationObject>
    {
        public override AnnotationObject Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            var node = JsonNode.Parse(ref reader) as JsonObject
                ?? throw new UnsupportedFormatException("Ein Annotationsobjekt muss ein JSON-Objekt sein.");
            var typeNode = node["type"];
            // a number, object or array is an unknown type, not a crash
            var name = typeNode is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;
            if (name is null || !ObjectTypes.TryGetValue(name, out var type))
                throw new UnsupportedFormatException(
                    $"Unbekannter Objekttyp {(name is not null ? $"\"{name}\"" : typeNode?.ToJsonString() ?? "(fehlt)")} in der Annotationsdatei.");
            return (AnnotationObject)node.Deserialize(type, options)!;
        }

        public override void Write(Utf8JsonWriter writer, AnnotationObject value, JsonSerializerOptions options)
        {
            var type = value.GetType();
            var name = ObjectTypes.FirstOrDefault(p => p.Value == type).Key
                ?? throw new UnsupportedFormatException($"Der Typ {type.Name} ist nicht registriert.");
            var body = (JsonObject)JsonSerializer.SerializeToNode(value, type, options)!;
            var result = new JsonObject { ["type"] = name };
            foreach (var (key, child) in body.ToList())
            {
                body.Remove(key);
                result[key] = child;
            }
            result.WriteTo(writer, options);
        }
    }

    /// <summary>Points as [x, y].</summary>
    private sealed class PointConverter : JsonConverter<Point>
    {
        public override Point Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            var values = JsonSerializer.Deserialize<double[]>(ref reader);
            if (values is not { Length: 2 })
                throw new JsonException("Ein Punkt muss die Form [x, y] haben.");
            return new Point(values[0], values[1]);
        }

        public override void Write(Utf8JsonWriter writer, Point value, JsonSerializerOptions options)
        {
            writer.WriteStartArray();
            writer.WriteNumberValue(value.X);
            writer.WriteNumberValue(value.Y);
            writer.WriteEndArray();
        }
    }

    /// <summary>Rectangles as [x, y, w, h].</summary>
    private sealed class RectConverter : JsonConverter<Rect>
    {
        public override Rect Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            var values = JsonSerializer.Deserialize<double[]>(ref reader);
            if (values is not { Length: 4 })
                throw new JsonException("Ein Rechteck muss die Form [x, y, w, h] haben.");
            return new Rect(values[0], values[1], values[2], values[3]);
        }

        public override void Write(Utf8JsonWriter writer, Rect value, JsonSerializerOptions options)
        {
            writer.WriteStartArray();
            writer.WriteNumberValue(value.X);
            writer.WriteNumberValue(value.Y);
            writer.WriteNumberValue(value.W);
            writer.WriteNumberValue(value.H);
            writer.WriteEndArray();
        }
    }
}
