using EPDiagram.Core.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EPDiagram.Tests.Models;

[TestClass]
public sealed class DiagramCalibrationEditTests
{
    [TestMethod]
    public void SetAndClearCanBeUndoneAndRedone()
    {
        var diagram = new Diagram();
        var set = DiagramCalibrationEdit.FromCaliper(diagram, 2, 400)!;
        set.Apply();
        Assert.IsTrue(diagram.Calibration.IsCalibrated);
        Assert.AreEqual(2.5, diagram.Calibration.CurrentCalFactor);

        var clear = DiagramCalibrationEdit.Clear(diagram);
        clear.Apply();
        Assert.IsFalse(diagram.Calibration.IsCalibrated);
        clear.Undo();
        Assert.AreEqual(2.5, diagram.Calibration.CurrentCalFactor);
        set.Undo();
        Assert.IsFalse(diagram.Calibration.IsCalibrated);
        set.Apply();
        Assert.AreEqual(2.5, diagram.Calibration.CurrentCalFactor);
        clear.Apply();
        Assert.IsFalse(diagram.Calibration.IsCalibrated);
    }

    [TestMethod]
    public void CalibrationKeepsTheSameIntervalAfterZoomAndVersionFiveRoundTrip()
    {
        var diagram = new Diagram();
        DiagramCalibrationEdit.FromCaliper(diagram, 2, 400)!.Apply();
        diagram.ImageScale = 4;
        diagram.Calibration.CurrentZoom = 4;
        var reopened = DiagramJsonCodec.Read(DiagramJsonCodec.Write(diagram));
        Assert.IsTrue(reopened.Calibration.IsCalibrated);
        Assert.AreEqual(2.0, reopened.Calibration.OriginalZoom);
        Assert.AreEqual(4.0, reopened.Calibration.CurrentZoom);
        Assert.AreEqual(1000.0, 800 * reopened.Calibration.CurrentCalFactor);
    }

    [TestMethod]
    [DataRow(1.0, 0.0)]
    [DataRow(1.0, double.PositiveInfinity)]
    [DataRow(0.0, 100.0)]
    public void InvalidCaliperDoesNotChangeCalibration(double zoom, double width)
    {
        var diagram = new Diagram();
        Assert.IsNull(DiagramCalibrationEdit.FromCaliper(diagram, zoom, width));
        Assert.IsFalse(diagram.Calibration.IsCalibrated);
    }
}
