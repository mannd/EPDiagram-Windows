using System.Text.Json;
using System.Text.Json.Serialization;

namespace EPDiagram.Core.Models;

/// <summary>A period displayed on a ladder mark.</summary>
public readonly record struct Period : IJsonOnDeserialized
{
    // The light and dark system green values recorded in the Swift v5 fixture.
    private static readonly DiagramRgbaColor DefaultColor = new(
        new SrgbColor(52 / 255.0, 199 / 255.0, 89 / 255.0, 1),
        new SrgbColor(48 / 255.0, 209 / 255.0, 88 / 255.0, 1));

    public Period()
    {
    }

    [JsonIgnore]
    public Guid Id { get; } = Guid.NewGuid();

    [JsonPropertyName("name"), JsonRequired]
    public string Name { get; init; } = "NEW PERIOD";

    [JsonPropertyName("duration"), JsonRequired]
    public double Duration { get; init; } = 500;

    [JsonPropertyName("color"), JsonRequired]
    public DiagramRgbaColor Color { get; init; } = DefaultColor;

    [JsonPropertyName("resettable"), JsonRequired]
    public bool Resettable { get; init; }

    [JsonPropertyName("offset"), JsonRequired]
    public long Offset { get; init; }

    public bool IsSimilarTo(Period other) =>
        Name == other.Name && Duration == other.Duration && Color == other.Color
        && Resettable == other.Resettable && Offset == other.Offset;

    public static bool PeriodsAreSimilar(IReadOnlyList<Period> first, IReadOnlyList<Period> second)
    {
        if (first.Count != second.Count)
        {
            return false;
        }

        for (int i = 0; i < first.Count; i++)
        {
            if (!first[i].IsSimilarTo(second[i]))
            {
                return false;
            }
        }

        return true;
    }

    void IJsonOnDeserialized.OnDeserialized()
    {
        if (Name is null || !double.IsFinite(Duration))
        {
            throw new JsonException("A period must have a name and a finite duration.");
        }
    }
}
