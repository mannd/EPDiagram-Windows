using System.Text.Json;
using System.Text.Json.Serialization;

namespace EPDiagram.Core.Models;

/// <summary>The light and dark appearances of a period color.</summary>
public readonly record struct DiagramRgbaColor(
    [property: JsonPropertyName("light"), JsonRequired] SrgbColor Light,
    [property: JsonPropertyName("dark"), JsonRequired] SrgbColor Dark)
{
    public DiagramRgbaColor(SrgbColor color) : this(color, color)
    {
    }
}

/// <summary>A straight-alpha sRGB color with components in [0, 1].</summary>
public readonly record struct SrgbColor(
    [property: JsonPropertyName("red"), JsonRequired] double Red,
    [property: JsonPropertyName("green"), JsonRequired] double Green,
    [property: JsonPropertyName("blue"), JsonRequired] double Blue,
    [property: JsonPropertyName("alpha"), JsonRequired] double Alpha)
    : IJsonOnDeserialized, IJsonOnSerializing
{
    [JsonPropertyName("space"), JsonRequired]
    public string Space { get; init; } = "srgb";

    void IJsonOnDeserialized.OnDeserialized() => Validate();

    void IJsonOnSerializing.OnSerializing() => Validate();

    private void Validate()
    {
        if (Space != "srgb")
        {
            throw new JsonException("A period color must use the srgb color space.");
        }

        if (!IsUnitComponent(Red) || !IsUnitComponent(Green)
            || !IsUnitComponent(Blue) || !IsUnitComponent(Alpha))
        {
            throw new JsonException("Period color components must be finite numbers between 0 and 1.");
        }
    }

    private static bool IsUnitComponent(double component) => component is >= 0 and <= 1;
}
