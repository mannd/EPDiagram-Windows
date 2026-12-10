using System.Text.Json;
using EPDiagram.Core.Geometry;
using EPDiagram.Core.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EPDiagram.Tests.Models;

[TestClass]
public sealed class SegmentTests
{
    [TestMethod]
    public void ComputesMidpointAndLength()
    {
        var segment = new Segment(new(1, 2), new(4, 6));

        Assert.AreEqual(new DiagramPoint(2.5, 4), segment.Midpoint);
        Assert.AreEqual(5, segment.Length, 1e-12);
        Assert.AreEqual(0, default(Segment).Length, 1e-12);
    }

    [TestMethod]
    public void NormalizedClampsOnlyYAndPreservesEndpointOrder()
    {
        var segment = new Segment(new(-3, 5), new(8, -1));
        var insideBounds = new Segment(new(2, 0.25), new(4, 0.75));

        Assert.AreEqual(new Segment(new(-3, 1), new(8, 0)), segment.Normalized());
        Assert.AreEqual(insideBounds, insideBounds.Normalized());
    }

    [TestMethod]
    public void EarliestAndLatestUseXWithProximalAndDistalAsTieBreakers()
    {
        var forward = new Segment(new(1, 0), new(3, 1));
        var reversed = new Segment(forward.Distal, forward.Proximal);
        var vertical = new Segment(new(3, 1), new(3, 0));

        Assert.AreEqual(forward.Proximal, forward.EarliestPoint);
        Assert.AreEqual(forward.Distal, forward.LatestPoint);
        Assert.AreEqual(reversed.Distal, reversed.EarliestPoint);
        Assert.AreEqual(reversed.Proximal, reversed.LatestPoint);
        Assert.AreEqual(vertical.Proximal, vertical.EarliestPoint);
        Assert.AreEqual(vertical.Distal, vertical.LatestPoint);
        Assert.AreNotEqual(forward, reversed);
    }

    [TestMethod]
    [DataRow(0.0, 0.0, 1.0, 1.0, 0.5, 0.5)]
    [DataRow(1.0, 1.0, 0.0, 0.0, 0.25, 0.25)]
    [DataRow(50.0, 0.1, 50.0, 0.8, 0.6, 50.0)]
    public void GetXInterpolatesInteriorY(double x0, double y0, double x1, double y1, double y, double expected)
    {
        var segment = new Segment(new(x0, y0), new(x1, y1));

        Assert.IsTrue(segment.GetX(y) is double x && Math.Abs(x - expected) < 1e-12);
    }

    [TestMethod]
    [DataRow(0.25, 0.25, 0.25)]
    [DataRow(0.0, 0.001, 0.0005)]
    [DataRow(0.1, 0.8, 0.05)]
    [DataRow(0.1, 0.8, 0.9)]
    [DataRow(0.1, 0.8, 0.1)]
    [DataRow(0.1, 0.8, 0.8)]
    public void GetXRejectsNearlyHorizontalSegmentsAndNonInteriorY(double y0, double y1, double y)
    {
        var segment = new Segment(new(0, y0), new(50, y1));

        Assert.IsNull(segment.GetX(y));
    }

    [TestMethod]
    public void RoundTripsSwiftSegmentJson()
    {
        const string json = """{"distal":[62.83523142085438,1],"proximal":[62.83523142085438,0]}""";
        var expected = new Segment(new(62.83523142085438, 0), new(62.83523142085438, 1));

        var segment = JsonSerializer.Deserialize<Segment>(json);
        Assert.AreEqual(expected, segment);

        using var serialized = JsonDocument.Parse(JsonSerializer.Serialize(segment));
        Assert.AreEqual(2, serialized.RootElement.GetPropertyCount());
        Assert.AreEqual(62.83523142085438, serialized.RootElement.GetProperty("proximal")[0].GetDouble());
        Assert.AreEqual(1, serialized.RootElement.GetProperty("distal")[1].GetDouble());
        Assert.AreEqual(expected, serialized.RootElement.Deserialize<Segment>());
    }

    [TestMethod]
    [DataRow("""{"proximal":[1,2]}""")]
    [DataRow("""{"proximal":[1],"distal":[3,4]}""")]
    [DataRow("""{"proximal":[1,2,3],"distal":[3,4]}""")]
    public void RejectsMissingOrMalformedEndpoints(string json)
    {
        Assert.ThrowsException<JsonException>(() => JsonSerializer.Deserialize<Segment>(json));
    }
}
