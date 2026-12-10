using System.Text.Json;
using System.Text.Json.Nodes;
using EPDiagram.Core.Geometry;
using EPDiagram.Core.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EPDiagram.Tests.Models;

[TestClass]
public sealed class MarkTests
{
    [TestMethod]
    public void NewMarksHaveSwiftDefaults()
    {
        var mark = new Mark(42);

        Assert.AreEqual(new Segment(new(42, 0), new(42, 1)), mark.Segment);
        Assert.AreEqual(default(Segment), new Mark().Segment);
        Assert.AreEqual(Anchor.Middle, mark.Anchor);
        Assert.AreEqual(Mark.MarkMode.Normal, mark.Mode);
        Assert.AreEqual(Mark.Endpoint.None, mark.BlockSite);
        Assert.AreEqual(Mark.Endpoint.Auto, mark.ImpulseOriginSetting);
        Assert.AreEqual(-1L, mark.RegionIndex);
        Assert.AreEqual(0, mark.Periods.Count);
    }

    [TestMethod]
    public void IdentityRemainsStableAfterEditing()
    {
        var mark = new Mark(1);
        var copy = new Mark(2) { Id = mark.Id };
        var marks = new HashSet<Mark> { mark, copy, new Mark(1) };

        mark.Move(Movement.Horizontal, new DiagramPoint(25, 0));

        Assert.IsTrue(mark == copy);
        Assert.AreEqual(2, marks.Count);
        Assert.IsTrue(marks.Contains(copy));
    }

    [TestMethod]
    public void GeometryKeepsRawDimensionsAndClampsAnchorPositions()
    {
        var mark = new Mark(new Segment(new(8, -2), new(4, 1)));

        Assert.AreEqual(3.0, mark.Height);
        Assert.AreEqual(4.0, mark.Width);
        Assert.AreEqual(5.0, mark.Length);
        Assert.AreEqual(new DiagramPoint(6, 0.5), mark.Midpoint);
        Assert.AreEqual(6.0, mark.MidpointX);
        Assert.AreEqual(mark.Segment.Distal, mark.EarliestPoint);
        Assert.AreEqual(mark.Segment.Proximal, mark.LatestPoint);
        Assert.AreEqual(Mark.Endpoint.Distal, mark.EarlyEndpoint);
        Assert.AreEqual(Mark.Endpoint.Proximal, mark.LateEndpoint);
        Assert.AreEqual(Mark.Endpoint.None, new Mark(4).EarlyEndpoint);
        Assert.AreEqual(Mark.Endpoint.None, new Mark(4).LateEndpoint);
        Assert.AreEqual(mark.Midpoint, mark.GetAnchorPosition());

        mark.Anchor = Anchor.Proximal;
        Assert.AreEqual(new DiagramPoint(8, 0), mark.GetAnchorPosition());
        mark.SwapAnchors();
        Assert.AreEqual(Anchor.Distal, mark.Anchor);
        Assert.AreEqual(new DiagramPoint(4, 1), mark.GetAnchorPosition());
        mark.SwapEnds();
        Assert.AreEqual(new Segment(new(4, 1), new(8, -2)), mark.Segment);
        Assert.AreEqual(Mark.Endpoint.Proximal, mark.EarlyEndpoint);
    }

    [TestMethod]
    [DataRow(Anchor.Proximal, Movement.Horizontal, 20.0, 0.25, 6.0, 0.75)]
    [DataRow(Anchor.Middle, Movement.Horizontal, 18.0, 0.25, 22.0, 0.75)]
    [DataRow(Anchor.Distal, Movement.Horizontal, 2.0, 0.25, 20.0, 0.75)]
    [DataRow(Anchor.Proximal, Movement.Omnidirectional, 20.0, 1.0, 6.0, 0.75)]
    [DataRow(Anchor.Middle, Movement.Omnidirectional, 18.0, 0.75, 22.0, 1.25)]
    [DataRow(Anchor.Distal, Movement.Omnidirectional, 2.0, 0.25, 20.0, 1.0)]
    public void MovementPreviewAndEditAgree(
        Anchor anchor, Movement movement, double x0, double y0, double x1, double y1)
    {
        var original = new Segment(new(2, 0.25), new(6, 0.75));
        var mark = new Mark(original) { Anchor = anchor };
        var position = new DiagramPoint(20, 1);
        var expected = new Segment(new(x0, y0), new(x1, y1));

        Assert.AreEqual(expected, mark.SegmentAfterMovement(movement, position));
        Assert.AreEqual(original, mark.Segment);
        mark.Move(movement, position);
        Assert.AreEqual(expected, mark.Segment);
    }

    [TestMethod]
    public void DistanceAngleAndEndpointOrderingMatchSwift()
    {
        var mark = new Mark(2);
        Assert.AreEqual(3.0, mark.DistanceTo(new DiagramPoint(5, 4)), 1e-12);
        Assert.IsTrue(double.IsNaN(new Mark().DistanceTo(default)));

        mark.ApplyAngle(45);
        Assert.AreEqual(3.0, mark.Segment.Distal.X, 1e-12);
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => mark.ApplyAngle(90));
        Assert.IsTrue(mark.IsEarlierThan(new Mark(4)));
        Assert.IsFalse(mark.IsEarlierThan(new Mark(new Segment(new(1, 0), new(4, 1)))));
    }

    [TestMethod]
    public void SwiftMarkJsonRoundTripsWithPeriodsAndLinks()
    {
        const string json = """
            {
              "impulseOriginSetting":"auto","blockSite":"none","regionIndex":0,
              "distalLabel":null,"leftLabel":null,"emphasis":0,
              "segment":{"distal":[62.83523142085438,1],"proximal":[62.83523142085438,0]},
              "linkedMarkIDs":{"proximal":["7816dAb7-2b00-4a31-b474-54c2db4a126f"],"middle":[],"distal":[]},
              "proximalLabel":"As","style":0,"blockSetting":"auto","mode":4,"anchor":1,
              "id":"dafc3f45-d1b6-4235-9668-f0f89d4065be","impulseOriginSite":"proximal",
              "periods":[{"name":"SAV","resettable":false,"offset":0,"duration":129.2616729736328,
                "color":{"dark":{"space":"srgb","green":0.9666075110435486,"blue":0,"red":0.9463388919830322,"alpha":1},
                "light":{"space":"srgb","green":0.9666075110435486,"blue":0,"red":0.9463388919830322,"alpha":1}}}]
            }
            """;
        var mark = JsonSerializer.Deserialize<Mark>(json)!;

        Assert.AreEqual(Guid.Parse("dafc3f45-d1b6-4235-9668-f0f89d4065be"), mark.Id);
        Assert.AreEqual(Anchor.Proximal, mark.Anchor);
        Assert.AreEqual("As", mark.ProximalLabel);
        Assert.AreEqual(1, mark.Periods.Count);
        Assert.AreEqual("SAV", mark.Periods[0].Name);
        Assert.IsTrue(mark.LinkedMarkIds.Proximal.Contains(Guid.Parse("7816dab7-2b00-4a31-b474-54c2db4a126f")));

        string saved = JsonSerializer.Serialize(mark);
        var expected = JsonNode.Parse(json)!;
        expected["linkedMarkIDs"]!["proximal"]![0] = "7816dab7-2b00-4a31-b474-54c2db4a126f";
        Assert.IsTrue(JsonNode.DeepEquals(expected, JsonNode.Parse(saved)));
    }

    [TestMethod]
    public void MissingPeriodsAndMissingOrInvalidLabelsUseSwiftDefaults()
    {
        var json = JsonSerializer.SerializeToNode(new Mark())!.AsObject();
        json.Remove("periods");
        json.Remove("leftLabel");
        json["proximalLabel"] = new JsonArray(1, 2);

        var mark = json.Deserialize<Mark>()!;

        Assert.AreEqual(0, mark.Periods.Count);
        Assert.IsNull(mark.LeftLabel);
        Assert.IsNull(mark.ProximalLabel);
    }

    [TestMethod]
    [DataRow("periods", "null")]
    [DataRow("periods", "[{}]")]
    [DataRow("periods", "[null]")]
    [DataRow("blockSite", "0")]
    [DataRow("anchor", "99")]
    [DataRow("linkedMarkIDs", "null")]
    public void RejectsInvalidMarkFields(string name, string value)
    {
        var json = JsonSerializer.SerializeToNode(new Mark())!;
        json[name] = JsonNode.Parse(value);

        Assert.ThrowsException<JsonException>(() => json.Deserialize<Mark>());
    }
}
