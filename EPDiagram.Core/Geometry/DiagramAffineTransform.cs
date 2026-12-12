using System.Text.Json;
using System.Text.Json.Serialization;

namespace EPDiagram.Core.Geometry;

/// <summary>A double-precision affine transform using Core Graphics component order.</summary>
[JsonConverter(typeof(DiagramAffineTransformJsonConverter))]
public readonly record struct DiagramAffineTransform(double A, double B, double C, double D, double Tx, double Ty)
{
    public static DiagramAffineTransform Identity { get; } = new(1, 0, 0, 1, 0, 0);

    public DiagramPoint TransformPoint(DiagramPoint point) => new(
        A * point.X + C * point.Y + Tx,
        B * point.X + D * point.Y + Ty);

    /// <summary>Concatenates a rotation in image coordinates. Positive angles rotate clockwise on screen.</summary>
    public DiagramAffineTransform RotatedBy(double degrees)
    {
        var (sin, cos) = Math.SinCos(double.DegreesToRadians(degrees));
        return new(
            A * cos + C * sin,
            B * cos + D * sin,
            C * cos - A * sin,
            D * cos - B * sin,
            Tx,
            Ty);
    }
}

internal sealed class DiagramAffineTransformJsonConverter : JsonConverter<DiagramAffineTransform>
{
    public override DiagramAffineTransform Read(
        ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        const string error = "A diagram affine transform must be an array of six finite numbers.";
        if (reader.TokenType != JsonTokenType.StartArray)
        {
            throw new JsonException(error);
        }

        Span<double> components = stackalloc double[6];
        for (int i = 0; i < components.Length; i++)
        {
            if (!reader.Read() || reader.TokenType != JsonTokenType.Number
                || !reader.TryGetDouble(out components[i]) || !double.IsFinite(components[i]))
            {
                throw new JsonException(error);
            }
        }

        if (!reader.Read() || reader.TokenType != JsonTokenType.EndArray)
        {
            throw new JsonException(error);
        }

        return new DiagramAffineTransform(
            components[0], components[1], components[2], components[3], components[4], components[5]);
    }

    public override void Write(
        Utf8JsonWriter writer, DiagramAffineTransform value, JsonSerializerOptions options)
    {
        writer.WriteStartArray();
        writer.WriteNumberValue(value.A);
        writer.WriteNumberValue(value.B);
        writer.WriteNumberValue(value.C);
        writer.WriteNumberValue(value.D);
        writer.WriteNumberValue(value.Tx);
        writer.WriteNumberValue(value.Ty);
        writer.WriteEndArray();
    }
}
