using System.Text.Json.Serialization;

namespace EPDiagram.Core.Models;

/// <summary>Converts distances at the current zoom to milliseconds.</summary>
public sealed class Calibration
{
    private const double StandardInterval = 1000;

    [JsonPropertyName("originalZoom"), JsonRequired]
    public double OriginalZoom { get; set; } = 1;

    [JsonPropertyName("currentZoom"), JsonRequired]
    public double CurrentZoom { get; set; } = 1;

    [JsonPropertyName("originalCalFactor"), JsonRequired]
    public double OriginalCalFactor { get; set; } = 1;

    [JsonPropertyName("isCalibrated"), JsonRequired]
    public bool IsCalibrated { get; set; }

    [JsonIgnore]
    public double CurrentCalFactor => OriginalZoom * OriginalCalFactor / CurrentZoom;

    /// <summary>Calibrates using the measured distance for a 1000 ms interval at the given zoom.</summary>
    public void Set(double zoom, double value)
    {
        OriginalZoom = zoom;
        CurrentZoom = zoom;
        OriginalCalFactor = StandardInterval / value;
        IsCalibrated = true;
    }
}
