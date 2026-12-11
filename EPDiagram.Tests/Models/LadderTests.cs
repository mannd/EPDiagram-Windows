using System.Text.Json;
using System.Text.Json.Nodes;
using EPDiagram.Core.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EPDiagram.Tests.Models;

[TestClass]
public sealed class LadderTests
{
    [TestMethod]
    public void RoundTripUsesCanonicalObjectsAndKeepsSavedModes()
    {
        var ladder = Ladder.DefaultLadder();
        var first = ladder.RegionAt(0);
        var second = ladder.RegionAt(1);
        Mark attached = ladder.AddMark(100, first);
        Mark connected = ladder.AddMark(100, second);
        attached.LinkedMarkIds.Distal.Add(connected.Id);
        ladder.ActiveRegion = first;
        ladder.AttachedMark = attached;
        ladder.ConnectedMarks.Add(connected);
        connected.Mode = Mark.MarkMode.Connected;
        second.Mode = Region.RegionMode.LabelSelected;
        ladder.Zone.IsVisible = true;
        ladder.Zone.Regions.Add(first);
        ladder.Zone.StartingRegion = first;
        ladder.Zone.End = 150;

        var json = JsonSerializer.SerializeToNode(ladder)!.AsObject();
        Assert.IsFalse(json.ContainsKey("zone"));
        Assert.IsFalse(json.ContainsKey("registry"));
        Assert.IsFalse(json.ContainsKey("attachedMark"));
        Assert.IsFalse(json.ContainsKey("activeRegion"));
        Assert.IsFalse(json.ContainsKey("connectedMarks"));
        Assert.AreEqual(attached.Id, json["attachedMarkID"]!.GetValue<Guid>());
        Assert.AreEqual(first.Id, json["activeRegionID"]!.GetValue<Guid>());
        Assert.AreEqual(connected.Id, json["connectedMarkIDs"]![0]!.GetValue<Guid>());
        json["zone"] = new JsonObject { ["isVisible"] = true };

        var restored = json.Deserialize<Ladder>()!;
        Assert.AreEqual(ladder.Template, restored.Template);
        Assert.AreSame(restored.RegionAt(0), restored.ActiveRegion);
        Assert.AreSame(restored.RegionAt(0).Marks[0], restored.AttachedMark);
        Assert.AreSame(restored.RegionAt(1).Marks[0], restored.ConnectedMarks.Single());
        Assert.AreSame(restored.AttachedMark, restored.Lookup(attached.Id));
        Assert.AreSame(restored.ConnectedMarks.Single(),
            restored.ResolveLinkedMarks(restored.AttachedMark!.LinkedMarkIds).Distal.Single());
        Assert.AreEqual(Mark.MarkMode.Connected, restored.ConnectedMarks.Single().Mode);
        Assert.AreEqual(Region.RegionMode.LabelSelected, restored.RegionAt(1).Mode);
        Assert.IsFalse(restored.Zone.IsVisible);
        Assert.AreEqual(0, restored.Zone.Regions.Count);
        Assert.IsNull(restored.Zone.StartingRegion);
    }

    [TestMethod]
    public void MissingReferenceKeysDefaultToEmpty()
    {
        var json = JsonSerializer.SerializeToNode(Ladder.DefaultLadder())!.AsObject();
        Assert.IsFalse(json.ContainsKey("activeRegionID"));
        Assert.IsFalse(json.ContainsKey("attachedMarkID"));
        json.Remove("connectedMarkIDs");

        var ladder = json.Deserialize<Ladder>()!;

        Assert.IsNull(ladder.ActiveRegion);
        Assert.IsNull(ladder.AttachedMark);
        Assert.AreEqual(0, ladder.ConnectedMarks.Count);
    }

    [TestMethod]
    [DataRow("activeRegionID")]
    [DataRow("attachedMarkID")]
    [DataRow("connectedMarkIDs")]
    public void RejectsUnknownReferences(string field)
    {
        var json = JsonSerializer.SerializeToNode(Ladder.DefaultLadder())!.AsObject();
        var id = JsonValue.Create(Guid.NewGuid());
        json[field] = field == "connectedMarkIDs" ? new JsonArray(id) : id;

        Assert.ThrowsException<JsonException>(() => json.Deserialize<Ladder>());
    }

    [TestMethod]
    public void RejectsDuplicateIdsAndDetachedCopies()
    {
        var ladder = Ladder.DefaultLadder();
        Mark mark = ladder.AddMark(100, ladder.RegionAt(0));
        var json = JsonSerializer.SerializeToNode(ladder)!;
        var regions = json["regions"]!.AsArray();
        regions.Add(regions[0]!.DeepClone());
        Assert.ThrowsException<JsonException>(() => json.Deserialize<Ladder>());
        regions.RemoveAt(regions.Count - 1);
        var marks = regions[0]!["marks"]!.AsArray();
        marks.Add(marks[0]!.DeepClone());
        Assert.ThrowsException<JsonException>(() => json.Deserialize<Ladder>());

        ladder.ConnectedMarks.Add(new Mark { Id = mark.Id });
        Assert.ThrowsException<JsonException>(() => JsonSerializer.Serialize(ladder));
    }

    [TestMethod]
    public void MoveLinkedMarksAppliesCallbackAndSkipsSelfLinks()
    {
        var ladder = Ladder.DefaultLadder();
        var region = ladder.RegionAt(0);
        Mark source = ladder.AddMark(new Segment(new(100, 0), new(200, 1)), region);
        Mark proximal = ladder.AddMark(new Mark(), region);
        Mark distal = ladder.AddMark(new Mark(), region);
        Mark middleProximal = ladder.AddMark(new Segment(new(125, 0.5), default), region);
        Mark middleDistal = ladder.AddMark(new Segment(default, new(175, 0.5)), region);
        Mark boundary = ladder.AddMark(new Segment(new(99, 0), default), region);
        source.LinkedMarkIds = new LinkedMarkIds
        {
            Proximal = [source.Id, proximal.Id],
            Distal = [source.Id, distal.Id],
            Middle = [source.Id, middleProximal.Id, middleDistal.Id, boundary.Id]
        };
        var changes = new Dictionary<Mark, Segment>();

        ladder.MoveLinkedMarks(source, (segment, mark) => changes.Add(mark, segment));

        Assert.AreEqual(5, changes.Count);
        Assert.AreEqual(100.0, changes[proximal].Distal.X);
        Assert.AreEqual(200.0, changes[distal].Proximal.X);
        Assert.AreEqual(new Segment(new(150, 0.5), default), changes[middleProximal]);
        Assert.AreEqual(new Segment(default, new(150, 0.5)), changes[middleDistal]);
        Assert.AreEqual(boundary.Segment, changes[boundary]);
        Assert.AreEqual(125.0, middleProximal.Segment.Proximal.X);

        ladder.MoveLinkedMarks(source);
        Assert.AreEqual(changes[middleProximal], middleProximal.Segment);
    }

    [TestMethod]
    public void EditOperationsKeepRegistryAndRegionIndicesConsistent()
    {
        var ladder = Ladder.DefaultLadder();
        var first = ladder.RegionAt(0);
        var second = ladder.RegionAt(1);
        first.Style = Mark.MarkStyle.Dotted;
        Mark removed = ladder.AddMark(20, first);
        Mark kept = ladder.AddMark(new Mark(90) { Style = Mark.MarkStyle.Dashed }, second, newMark: false);
        kept.LinkedMarkIds.Proximal.Add(removed.Id);
        ladder.AttachedMark = removed;
        ladder.ActiveRegion = first;
        ladder.ConnectedMarks.Add(removed);

        Assert.AreEqual(Mark.MarkStyle.Dotted, removed.Style);
        Assert.AreEqual(Mark.MarkStyle.Dashed, kept.Style);
        Assert.AreEqual(1L, kept.RegionIndex);
        ladder.RemoveRegion(first);
        Assert.IsNull(ladder.Lookup(removed.Id));
        Assert.IsNull(ladder.AttachedMark);
        Assert.IsNull(ladder.ActiveRegion);
        Assert.AreEqual(0, ladder.ConnectedMarks.Count);
        Assert.AreEqual(0, kept.LinkedMarkIds.Count);
        Assert.AreEqual(0L, kept.RegionIndex);
        Assert.AreSame(second, ladder.RegionOf(kept));
        Assert.AreSame(removed, first.Marks.Single());

        ladder.DeleteMarksInRegion(second);
        Assert.IsFalse(ladder.HasMarks());
        Assert.IsNull(ladder.Lookup(kept.Id));
    }

    [TestMethod]
    public void MeasurementsUseEndpointOrderForCrossingMarks()
    {
        var ladder = Ladder.DefaultLadder();
        var region = ladder.RegionAt(0);
        Mark first = ladder.AddMark(new Segment(new(10, 0), new(30, 1)), region);
        Mark second = ladder.AddMark(new Segment(new(20, 0), new(10, 1)), region);
        Mark third = ladder.AddMark(40, region);

        Assert.IsTrue(Ladder.MarksIntersect([first, second]));
        Assert.IsFalse(Ladder.MarksAreParallel(first, second));
        Assert.IsTrue(Ladder.MarksAreVertical([third]));
        Assert.IsTrue(ladder.MarksAreNotContiguous([first, third]));
        Assert.IsFalse(ladder.MarksAreNotContiguous([second, first]));
        Assert.AreEqual(15.0, Ladder.MeanCycleLength([first, second, third]));
        Assert.AreEqual(new Interval.Boundary(10, 20), Ladder.RegionIntervals(region)[0].ProximalBoundary);
        Assert.AreEqual(new Interval.Boundary(10, 30), Ladder.RegionIntervals(region)[2].DistalBoundary);
    }
}
