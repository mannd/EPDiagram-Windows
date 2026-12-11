namespace EPDiagram.Core.Models;

/// <summary>Temporary Edit mode selection.</summary>
public sealed class Zone
{
    public HashSet<Region> Regions { get; } = [];
    public Region? StartingRegion { get; set; }
    public double Start { get; set; }
    public double End { get; set; }
    public bool IsVisible { get; set; }
}
