using System.Text.Json;
using System.Text.Json.Serialization;

namespace EPDiagram.Core.Models;

/// <summary>A ladder row containing marks and their vertical bounds.</summary>
public sealed class Region : IEquatable<Region>, IJsonOnDeserialized
{
    [JsonConstructor]
    private Region()
    {
    }

    public Region(RegionTemplate template)
    {
        Name = template.Name;
        LongDescription = template.Description;
        UnitHeight = template.UnitHeight;
        Style = template.Style;
    }

    [JsonPropertyName("id"), JsonRequired]
    public Guid Id { get; init; } = Guid.NewGuid();

    [JsonPropertyName("name"), JsonRequired]
    public string Name { get; set; } = "";

    [JsonPropertyName("longDescription"), JsonRequired]
    public string LongDescription { get; set; } = "";

    [JsonPropertyName("unitHeight"), JsonRequired]
    public long UnitHeight { get; set; } = 1;

    [JsonPropertyName("proximalBoundaryY"), JsonRequired]
    public double ProximalBoundaryY { get; set; }

    [JsonPropertyName("distalBoundaryY"), JsonRequired]
    public double DistalBoundaryY { get; set; }

    [JsonPropertyName("mode"), JsonRequired]
    public RegionMode Mode { get; set; } = RegionMode.Normal;

    [JsonPropertyName("marks"), JsonRequired]
    public List<Mark> Marks { get; init; } = [];

    // Swift's synthesized Codable includes this private field in addition to style.
    [JsonInclude, JsonPropertyName("_style"), JsonRequired]
    private Mark.MarkStyle StoredStyle { get; set; } = Mark.MarkStyle.Inherited;

    [JsonPropertyName("style"), JsonRequired]
    public Mark.MarkStyle Style { get; set; } = Mark.MarkStyle.Inherited;

    [JsonIgnore]
    public double Height => DistalBoundaryY - ProximalBoundaryY;

    public RegionTemplate ToTemplate() => new()
    {
        Name = Name,
        Description = LongDescription,
        UnitHeight = UnitHeight,
        Style = Style
    };

    public void AppendMark(Mark mark)
    {
        ArgumentNullException.ThrowIfNull(mark);
        Marks.Add(mark);
    }

    /// <summary>Returns the relative Y coordinate within the inclusive region boundaries.</summary>
    public double? RelativeYPosition(double y) =>
        y >= ProximalBoundaryY && y <= DistalBoundaryY
            ? (y - ProximalBoundaryY) / Height
            : null;

    public bool Equals(Region? other) => other is not null && Id == other.Id;
    public override bool Equals(object? obj) => obj is Region other && Equals(other);
    public override int GetHashCode() => Id.GetHashCode();
    public static bool operator ==(Region? left, Region? right) => Equals(left, right);
    public static bool operator !=(Region? left, Region? right) => !Equals(left, right);

    void IJsonOnDeserialized.OnDeserialized()
    {
        if (Name is null || LongDescription is null || Marks is null || Marks.Exists(mark => mark is null))
        {
            throw new JsonException("A region requires a name, a description, and an array of marks.");
        }

        if (!Enum.IsDefined(Mode) || !Enum.IsDefined(Style) || !Enum.IsDefined(StoredStyle)
            || !double.IsFinite(ProximalBoundaryY) || !double.IsFinite(DistalBoundaryY))
        {
            throw new JsonException("A region requires valid modes, styles, and finite boundaries.");
        }
    }

    public enum RegionMode
    {
        Active = 0,
        Selected = 1,
        LabelSelected = 2,
        Normal = 3
    }
}
