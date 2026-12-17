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

    /// <summary>Returns the rounded time in milliseconds between endpoints in document coordinates.</summary>
    public long? ConductionTime(Segment segment) =>
        MeasureHorizontalDistance(Math.Abs(segment.Distal.X - segment.Proximal.X));

    public long? MeasureHorizontalDistance(double distance)
    {
        if (!IsCalibrated)
        {
            return null;
        }

        // The segment is unscaled. Swift multiplies the scaled width by CurrentCalFactor,
        // so the current zoom cancels out.
        double milliseconds = distance * OriginalZoom * OriginalCalFactor;
        double rounded = Math.Round(milliseconds, MidpointRounding.AwayFromZero);
        return rounded >= 0 && rounded < (double)long.MaxValue ? (long)rounded : null;
    }

    /// <summary>Calibrates using the measured distance for a 1000 ms interval at the given zoom.</summary>
    public void Set(double zoom, double value)
    {
        OriginalZoom = zoom;
        CurrentZoom = zoom;
        OriginalCalFactor = StandardInterval / value;
        IsCalibrated = true;
    }
}
