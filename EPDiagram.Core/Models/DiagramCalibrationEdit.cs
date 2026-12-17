namespace EPDiagram.Core.Models;

/// <summary>Replaces a document's calibration as a single reversible edit.</summary>
public sealed class DiagramCalibrationEdit : ILadderEdit
{
    private readonly Diagram diagram;
    private readonly Calibration before;
    private readonly Calibration after;

    private DiagramCalibrationEdit(Diagram diagram, Calibration calibration)
    {
        this.diagram = diagram;
        before = diagram.Calibration;
        after = calibration;
    }

    public static DiagramCalibrationEdit? FromCaliper(Diagram diagram, double zoom, double width)
    {
        if (!double.IsFinite(zoom) || zoom <= 0 || !double.IsFinite(width) || width < 1)
        {
            return null;
        }

        var calibration = new Calibration();
        calibration.Set(zoom, width);
        return new DiagramCalibrationEdit(diagram, calibration);
    }

    public static DiagramCalibrationEdit Clear(Diagram diagram) => new(diagram, new Calibration());

    public void Apply() => diagram.Calibration = after;

    public void Undo() => diagram.Calibration = before;
}
