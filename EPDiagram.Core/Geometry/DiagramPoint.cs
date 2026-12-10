using System.Text.Json;
using System.Text.Json.Serialization;

namespace EPDiagram.Core.Geometry;

/// <summary>A double-precision point in diagram coordinates.</summary>
[JsonConverter(typeof(DiagramPointJsonConverter))]
public readonly record struct DiagramPoint(double X, double Y);

internal sealed class DiagramPointJsonConverter : JsonConverter<DiagramPoint>
{
    public override DiagramPoint Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartArray
            || !reader.Read() || reader.TokenType != JsonTokenType.Number || !reader.TryGetDouble(out double x)
            || !reader.Read() || reader.TokenType != JsonTokenType.Number || !reader.TryGetDouble(out double y)
            || !reader.Read() || reader.TokenType != JsonTokenType.EndArray
            || !double.IsFinite(x) || !double.IsFinite(y))
        {
            throw new JsonException("A diagram point must be an array of two finite numbers.");
        }

        return new DiagramPoint(x, y);
    }

    public override void Write(Utf8JsonWriter writer, DiagramPoint value, JsonSerializerOptions options)
    {
        writer.WriteStartArray();
        writer.WriteNumberValue(value.X);
        writer.WriteNumberValue(value.Y);
        writer.WriteEndArray();
    }
}
