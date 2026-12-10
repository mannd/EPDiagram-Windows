using System.Text.Json.Serialization;
using EPDiagram.Core.Geometry;

namespace EPDiagram.Core.Models;

/// <summary>A line segment with ordered proximal and distal endpoints.</summary>
public readonly record struct Segment(
    [property: JsonPropertyName("proximal"), JsonRequired] DiagramPoint Proximal,
    [property: JsonPropertyName("distal"), JsonRequired] DiagramPoint Distal)
{
    public const double MinLength = 0.2;

    [JsonIgnore]
    public DiagramPoint Midpoint => new(
        (Proximal.X + Distal.X) / 2,
        (Proximal.Y + Distal.Y) / 2);

    [JsonIgnore]
    public double Length => double.Hypot(Distal.X - Proximal.X, Distal.Y - Proximal.Y);

    [JsonIgnore]
    public DiagramPoint EarliestPoint => Proximal.X <= Distal.X ? Proximal : Distal;

    [JsonIgnore]
    public DiagramPoint LatestPoint => Distal.X >= Proximal.X ? Distal : Proximal;

    /// <summary>Returns the segment with both Y coordinates clamped to [0, 1].</summary>
    public Segment Normalized() => new(
        Proximal with { Y = Math.Clamp(Proximal.Y, 0, 1) },
        Distal with { Y = Math.Clamp(Distal.Y, 0, 1) });

    /// <summary>Returns the X coordinate at an interior Y, or null for no intersection or a nearly horizontal segment.</summary>
    public double? GetX(double y)
    {
        double deltaY = Distal.Y - Proximal.Y;
        if (!(Math.Abs(deltaY) > 0.001
            && y > Math.Min(Proximal.Y, Distal.Y)
            && y < Math.Max(Proximal.Y, Distal.Y)))
        {
            return null;
        }

        return Proximal.X + (Distal.X - Proximal.X) * ((y - Proximal.Y) / deltaY);
    }
}
