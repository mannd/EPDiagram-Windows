using System.Text.Json;
using System.Text.Json.Nodes;
using EPDiagram.Core.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EPDiagram.Tests.Models;

[TestClass]
public sealed class CalibrationTests
{
    [TestMethod]
    public void NewCalibrationHasSwiftDefaults()
    {
        var calibration = new Calibration();

        Assert.IsFalse(calibration.IsCalibrated);
        Assert.AreEqual(1.0, calibration.OriginalZoom);
        Assert.AreEqual(1.0, calibration.CurrentZoom);
        Assert.AreEqual(1.0, calibration.OriginalCalFactor);
        Assert.AreEqual(1.0, calibration.CurrentCalFactor);
    }

    [TestMethod]
    public void CalibrationConvertsTheReferenceDistanceAtDifferentZoomLevels()
    {
        var calibration = new Calibration();
        calibration.Set(zoom: 1.5, value: 100);

        Assert.IsTrue(calibration.IsCalibrated);
        Assert.AreEqual(1.5, calibration.OriginalZoom);
        Assert.AreEqual(1.5, calibration.CurrentZoom);
        Assert.AreEqual(10.0, calibration.OriginalCalFactor);
        Assert.AreEqual(10.0, calibration.CurrentCalFactor);

        calibration.CurrentZoom = 3;
        Assert.AreEqual(5.0, calibration.CurrentCalFactor);
        Assert.AreEqual(1000.0, 200 * calibration.CurrentCalFactor);

        calibration.CurrentZoom = 1;
        Assert.AreEqual(15.0, calibration.CurrentCalFactor);

        calibration.Set(zoom: 2, value: 250);
        Assert.AreEqual(2.0, calibration.OriginalZoom);
        Assert.AreEqual(2.0, calibration.CurrentZoom);
        Assert.AreEqual(4.0, calibration.CurrentCalFactor);
    }

    [TestMethod]
    public void SwiftFixtureCalibrationRoundTripsOnlyPersistedFields()
    {
        const string json = """
            {"originalZoom":2.8284316515258046,"currentZoom":4.913324562754879,
             "isCalibrated":true,"originalCalFactor":3.389766803533421}
            """;
        var calibration = JsonSerializer.Deserialize<Calibration>(json)!;

        Assert.IsTrue(calibration.IsCalibrated);
        Assert.AreEqual(2.8284316515258046, calibration.OriginalZoom);
        Assert.AreEqual(4.913324562754879, calibration.CurrentZoom);
        Assert.AreEqual(3.389766803533421, calibration.OriginalCalFactor);
        Assert.IsTrue(JsonNode.DeepEquals(JsonNode.Parse(json), JsonSerializer.SerializeToNode(calibration)));
    }

    [TestMethod]
    [DataRow(0.0, 0L)]
    [DataRow(0.249, 0L)]
    [DataRow(0.25, 1L)]
    [DataRow(-2.75, 6L)]
    public void ConductionTimeUsesAbsoluteHorizontalSpanAndRoundsLikeSwift(double width, long expected)
    {
        var calibration = new Calibration();
        var segment = new Segment(new(0, 0), new(width, 1));
        Assert.IsNull(calibration.ConductionTime(segment));

        calibration.Set(zoom: 2, value: 1000);
        Assert.AreEqual(expected, calibration.ConductionTime(segment));
        calibration.CurrentZoom = 3.625;
        Assert.AreEqual(expected, calibration.ConductionTime(segment));
    }
}
