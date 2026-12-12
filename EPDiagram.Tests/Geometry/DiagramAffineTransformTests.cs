using System.Text.Json;
using EPDiagram.Core.Geometry;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EPDiagram.Tests.Geometry;

[TestClass]
public sealed class DiagramAffineTransformTests
{
    [TestMethod]
    public void SwiftFixtureIdentityRoundTrips()
    {
        const string json = "[1,0,0,1,0,0]";
        var transform = JsonSerializer.Deserialize<DiagramAffineTransform>(json);
        var point = new DiagramPoint(12.5, -3);

        Assert.AreEqual(DiagramAffineTransform.Identity, transform);
        Assert.AreEqual(point, transform.TransformPoint(point));
        Assert.AreEqual(json, JsonSerializer.Serialize(transform));
    }

    [TestMethod]
    public void NonIdentityTransformUsesCoreGraphicsComponentOrder()
    {
        const string json = "[0,2,-3,0,10.125,-4.0625]";
        var transform = JsonSerializer.Deserialize<DiagramAffineTransform>(json);

        Assert.AreEqual(new DiagramAffineTransform(0, 2, -3, 0, 10.125, -4.0625), transform);
        Assert.AreEqual(new DiagramPoint(1.125, -0.0625), transform.TransformPoint(new DiagramPoint(2, 3)));
        Assert.AreEqual(json, JsonSerializer.Serialize(transform));
    }

    [TestMethod]
    public void RotationUsesClockwiseScreenCoordinatesAndPreservesTranslation()
    {
        var initial = new DiagramAffineTransform(2, 0, 0, 3, 5, 6);
        var clockwise = initial.RotatedBy(90);
        var counterclockwise = initial.RotatedBy(-90);

        Assert.AreEqual(3, clockwise.B, 1e-12);
        Assert.AreEqual(-2, clockwise.C, 1e-12);
        Assert.AreEqual(-3, counterclockwise.B, 1e-12);
        Assert.AreEqual(2, counterclockwise.C, 1e-12);
        Assert.AreEqual(5, clockwise.Tx, 1e-12);
        Assert.AreEqual(6, clockwise.Ty, 1e-12);
    }

    [TestMethod]
    [DataRow("{}")]
    [DataRow("[1,0,0,1,0]")]
    [DataRow("[1,0,0,1,0,0,0]")]
    [DataRow("""[1,0,0,1,0,"0"]""")]
    [DataRow("[1,0,0,1,0,1e400]")]
    public void RejectsMalformedTransforms(string json)
    {
        Assert.ThrowsException<JsonException>(() => JsonSerializer.Deserialize<DiagramAffineTransform>(json));
    }
}
