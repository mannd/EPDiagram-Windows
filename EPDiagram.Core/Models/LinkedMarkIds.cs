using System.Text.Json;
using System.Text.Json.Serialization;

namespace EPDiagram.Core.Models;

/// <summary>Persisted IDs of marks linked in the proximal, same, and distal regions.</summary>
public sealed class LinkedMarkIds : IJsonOnDeserialized
{
    [JsonPropertyName("proximal"), JsonRequired]
    public HashSet<Guid> Proximal { get; init; } = [];

    [JsonPropertyName("middle"), JsonRequired]
    public HashSet<Guid> Middle { get; init; } = [];

    [JsonPropertyName("distal"), JsonRequired]
    public HashSet<Guid> Distal { get; init; } = [];

    [JsonIgnore]
    public HashSet<Guid> AllMarkIds => [.. Proximal, .. Middle, .. Distal];

    [JsonIgnore]
    public int Count => AllMarkIds.Count;

    public void Remove(Guid id)
    {
        Proximal.Remove(id);
        Middle.Remove(id);
        Distal.Remove(id);
    }

    public void RemoveAll()
    {
        Proximal.Clear();
        Middle.Clear();
        Distal.Clear();
    }

    void IJsonOnDeserialized.OnDeserialized()
    {
        if (Proximal is null || Middle is null || Distal is null)
        {
            throw new JsonException("Linked mark ID sets must be arrays.");
        }
    }
}
