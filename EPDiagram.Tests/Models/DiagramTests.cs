using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using EPDiagram.Core.Geometry;
using EPDiagram.Core.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EPDiagram.Tests.Models;

[TestClass]
public sealed class DiagramTests
{
    [TestMethod]
    public void SwiftFixtureRoundTripsTheCompleteDocument()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "DDD Upper rate.diagram");
        byte[] original = File.ReadAllBytes(path);
        Diagram diagram = DiagramJsonCodec.Read(original);
        byte[] saved = DiagramJsonCodec.Write(diagram);
        Diagram reopened = DiagramJsonCodec.Read(saved);

        // Swift and .NET write GUIDs with different casing.
        using var expected = JsonDocument.Parse(NormalizeGuidCasing(original));
        using var actual = JsonDocument.Parse(NormalizeGuidCasing(saved));
        Assert.IsTrue(JsonElement.DeepEquals(expected.RootElement, actual.RootElement));
        Assert.AreEqual(2, reopened.Ladder.RegionCount);
        Assert.AreEqual(13, reopened.Ladder.AllMarks().Count());
        Assert.AreEqual(15, reopened.Ladder.AllMarks().Sum(mark => mark.Periods.Count));
        Assert.AreSame(reopened.Ladder.AttachedMark, reopened.Ladder.Lookup(diagram.Ladder.AttachedMark!.Id));
        Assert.AreSame(reopened.Ladder.ActiveRegion, reopened.Ladder.Regions.Single(
            r => r.Id == diagram.Ladder.ActiveRegion!.Id));
        Assert.AreEqual(50_022, reopened.ImageWrapper.EncodedBytes.Length);
        Assert.IsTrue(diagram.ImageWrapper.EncodedBytes.Span.SequenceEqual(reopened.ImageWrapper.EncodedBytes.Span));
    }

    [TestMethod]
    public void RotatingAnEcgPersistsOnlyTheImageTransform()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "DDD Upper rate.diagram");
        Diagram diagram = DiagramJsonCodec.Read(File.ReadAllBytes(path));
        var before = JsonNode.Parse(DiagramJsonCodec.Write(diagram))!.AsObject();

        diagram.Transform = diagram.Transform.RotatedBy(90).RotatedBy(-1).RotatedBy(0.1);
        byte[] saved = DiagramJsonCodec.Write(diagram);
        Diagram reopened = DiagramJsonCodec.Read(saved);
        var after = JsonNode.Parse(saved)!.AsObject();
        Assert.AreNotEqual(DiagramAffineTransform.Identity, reopened.Transform);
        Assert.AreEqual(diagram.Transform, reopened.Transform);
        before.Remove("transform");
        after.Remove("transform");
        Assert.IsTrue(JsonNode.DeepEquals(before, after));
    }

    [TestMethod]
    public void BlankDiagramAndNonIdentityViewportRoundTrip()
    {
        var diagram = new Diagram
        {
            Transform = new DiagramAffineTransform(0, 1, -1, 0, 25, 50),
            ImageScale = 1.75,
            ImageContentOffset = new DiagramPoint(35, 40),
            LeftMargin = 80
        };

        Diagram reopened = DiagramJsonCodec.Read(DiagramJsonCodec.Write(diagram));

        Assert.AreEqual(Diagram.CurrentFileVersion, reopened.FileVersion);
        Assert.IsNull(reopened.Name);
        Assert.IsFalse(reopened.ImageWrapper.HasImage);
        Assert.AreEqual(diagram.Transform, reopened.Transform);
        Assert.AreEqual(diagram.ImageScale, reopened.ImageScale);
        Assert.AreEqual(diagram.ImageContentOffset, reopened.ImageContentOffset);
        Assert.AreEqual(80.0, reopened.LeftMargin);
    }

    [TestMethod]
    public void MissingViewportFieldsUseSwiftDefaults()
    {
        var json = JsonNode.Parse(DiagramJsonCodec.Write(new Diagram()))!.AsObject();
        json.Remove("imageScale");
        json.Remove("imageContentOffset");

        var diagram = DiagramJsonCodec.Read(Encoding.UTF8.GetBytes(json.ToJsonString()));

        Assert.AreEqual(1.0, diagram.ImageScale);
        Assert.AreEqual(default, diagram.ImageContentOffset);
    }

    [TestMethod]
    [DataRow(4)]
    [DataRow(6)]
    public void UnsupportedVersionIsReportedBeforePayloadDecoding(int version)
    {
        byte[] json = Encoding.UTF8.GetBytes($$"""{"fileVersion":{{version}},"ladder":null}""");

        var error = Assert.ThrowsException<UnsupportedDiagramVersionException>(() => DiagramJsonCodec.Read(json));
        Assert.AreEqual((long)version, error.FileVersion);
        Assert.ThrowsException<UnsupportedDiagramVersionException>(() =>
            DiagramJsonCodec.Write(new Diagram { FileVersion = version }));
    }

    [TestMethod]
    [DataRow("{}")]
    [DataRow("""{"fileVersion":"5"}""")]
    [DataRow("""{"fileVersion":5}""")]
    public void RejectsMalformedDocuments(string json)
    {
        Assert.ThrowsException<JsonException>(() => DiagramJsonCodec.Read(Encoding.UTF8.GetBytes(json)));
    }

    private static string NormalizeGuidCasing(byte[] json) => Regex.Replace(
        Encoding.UTF8.GetString(json),
        """(?<=")[0-9a-fA-F]{8}(?:-[0-9a-fA-F]{4}){3}-[0-9a-fA-F]{12}(?=")""",
        match => match.Value.ToLowerInvariant());
}
