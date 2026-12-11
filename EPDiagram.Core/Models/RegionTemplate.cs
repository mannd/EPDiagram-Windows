using System.Text.Json;
using System.Text.Json.Serialization;

namespace EPDiagram.Core.Models;

/// <summary>Reusable metadata for creating a ladder region.</summary>
public readonly record struct RegionTemplate : IJsonOnDeserialized
{
    public RegionTemplate()
    {
    }

    [JsonPropertyName("name"), JsonRequired]
    public string Name { get; init; } = "";

    [JsonPropertyName("description"), JsonRequired]
    public string Description { get; init; } = "";

    [JsonPropertyName("unitHeight"), JsonRequired]
    public long UnitHeight { get; init; } = 1;

    [JsonPropertyName("style"), JsonRequired]
    public Mark.MarkStyle Style { get; init; } = Mark.MarkStyle.Inherited;

    [JsonPropertyName("id"), JsonRequired]
    public Guid Id { get; init; } = Guid.NewGuid();

    void IJsonOnDeserialized.OnDeserialized()
    {
        if (Name is null || Description is null || !Enum.IsDefined(Style))
        {
            throw new JsonException("A region template requires a name, a description, and a valid mark style.");
        }
    }
}
