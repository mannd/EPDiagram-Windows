using System.Text.Json;
using System.Text.Json.Serialization;
using EPDiagram.Core.Geometry;

namespace EPDiagram.Core.Models;

/// <summary>A ladder diagram with its calibration, optional ECG image, and saved viewport.</summary>
public sealed class Diagram : IJsonOnDeserialized
{
    public const int CurrentFileVersion = 5;

    [JsonPropertyName("fileVersion"), JsonRequired]
    public long FileVersion { get; init; } = CurrentFileVersion;

    [JsonPropertyName("name"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Name { get; set; }

    [JsonPropertyName("longDescription"), JsonRequired]
    public string LongDescription { get; set; } = "Blank diagram";

    [JsonPropertyName("imageWrapper"), JsonRequired]
    public ImageWrapper ImageWrapper { get; set; }

    [JsonPropertyName("imageIsUpscaled"), JsonRequired]
    public bool ImageIsUpscaled { get; set; }

    [JsonPropertyName("ladder"), JsonRequired]
    public Ladder Ladder { get; set; } = Ladder.DefaultLadder();

    [JsonPropertyName("calibration"), JsonRequired]
    public Calibration Calibration { get; set; } = new();

    [JsonPropertyName("transform"), JsonRequired]
    public DiagramAffineTransform Transform { get; set; } = DiagramAffineTransform.Identity;

    [JsonPropertyName("imageScale")]
    public double ImageScale { get; set; } = 1;

    [JsonPropertyName("imageContentOffset")]
    public DiagramPoint ImageContentOffset { get; set; }

    [JsonIgnore]
    public double LeftMargin
    {
        get => Ladder.LeftMargin;
        set => Ladder.LeftMargin = value;
    }

    void IJsonOnDeserialized.OnDeserialized()
    {
        if (LongDescription is null || Ladder is null || Calibration is null || !double.IsFinite(ImageScale))
        {
            throw new JsonException("A diagram requires a description, ladder, calibration, and finite image scale.");
        }
    }
}
