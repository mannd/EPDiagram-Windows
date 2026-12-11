using System.Text.Json;
using System.Text.Json.Serialization;

namespace EPDiagram.Core.Models;

/// <summary>Reusable metadata and ordered region templates for creating a ladder.</summary>
public sealed record LadderTemplate : IJsonOnDeserialized
{
    private readonly IReadOnlyList<RegionTemplate> regionTemplates = [];

    [JsonPropertyName("id"), JsonRequired]
    public Guid Id { get; init; } = Guid.NewGuid();

    [JsonPropertyName("name"), JsonRequired]
    public string Name { get; init; } = "";

    [JsonPropertyName("description"), JsonRequired]
    public string Description { get; init; } = "";

    [JsonPropertyName("leftMargin"), JsonRequired]
    public double LeftMargin { get; init; } = 50;

    [JsonPropertyName("regionTemplates"), JsonRequired]
    public IReadOnlyList<RegionTemplate> RegionTemplates
    {
        get => regionTemplates;
        init => regionTemplates = value is null
            ? throw new JsonException("A ladder template requires a region template array.")
            : Array.AsReadOnly(value.ToArray());
    }

    public static LadderTemplate DefaultTemplate() => CreateAAvV();

    public static IReadOnlyList<LadderTemplate> DefaultTemplates() =>
        [CreateAAvV(), CreateSaAAvnV(), CreateAAvnHV(), CreateAV()];

    public static LadderTemplate CreateAAvV() => new()
    {
        Name = "A-AV-V Ladder",
        Description = "Basic ladder with commonly used regions",
        RegionTemplates =
        [
            new() { Name = "A", Description = "Atrium", UnitHeight = 1 },
            new() { Name = "AV", Description = "Atrioventricular", UnitHeight = 2 },
            new() { Name = "V", Description = "Ventricular", UnitHeight = 1 }
        ]
    };

    public static LadderTemplate CreateSaAAvnV() => new()
    {
        Name = "SA-A-AVN-V Ladder",
        Description = "Ladder that includes SA region",
        RegionTemplates =
        [
            new() { Name = "SA", Description = "Sino-atrium", UnitHeight = 1 },
            new() { Name = "A", Description = "Atrium", UnitHeight = 2 },
            new() { Name = "AVN", Description = "AV node", UnitHeight = 2 },
            new() { Name = "V", Description = "Ventricular", UnitHeight = 1 }
        ]
    };

    public static LadderTemplate CreateAAvnHV() => new()
    {
        Name = "A-AVN-H-V Ladder",
        Description = "Ladder that includes His region",
        RegionTemplates =
        [
            new() { Name = "A", Description = "Atrium", UnitHeight = 2 },
            new() { Name = "AVN", Description = "AV node", UnitHeight = 4 },
            new() { Name = "H", Description = "His", UnitHeight = 1 },
            new() { Name = "V", Description = "Ventricular", UnitHeight = 2 }
        ]
    };

    public static LadderTemplate CreateAV() => new()
    {
        Name = "A-V Ladder",
        Description = "Ladder useful for pacing diagrams",
        RegionTemplates =
        [
            new() { Name = "A", Description = "Atrium", UnitHeight = 1 },
            new() { Name = "V", Description = "Ventricular", UnitHeight = 1 }
        ]
    };

    public bool Equals(LadderTemplate? other) =>
        other is not null && Id == other.Id && Name == other.Name
        && Description == other.Description && LeftMargin.Equals(other.LeftMargin)
        && RegionTemplates.SequenceEqual(other.RegionTemplates);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Id);
        hash.Add(Name);
        hash.Add(Description);
        hash.Add(LeftMargin);
        foreach (RegionTemplate template in RegionTemplates)
        {
            hash.Add(template);
        }

        return hash.ToHashCode();
    }

    void IJsonOnDeserialized.OnDeserialized()
    {
        if (Name is null || Description is null || !double.IsFinite(LeftMargin))
        {
            throw new JsonException("A ladder template requires a name, a description, and a finite left margin.");
        }
    }
}
