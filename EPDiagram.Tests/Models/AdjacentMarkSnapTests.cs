using EPDiagram.Core.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EPDiagram.Tests.Models;

[TestClass]
public sealed class AdjacentMarkSnapTests
{
    [TestMethod]
    public void DragSnapsToNearestFacingEndpointAndUndoRestoresBothMarks()
    {
        var ladder = Ladder.DefaultLadder();
        Mark moving = ladder.AddMark(new Segment(new(30, 0), new(30, 0.97)), ladder.RegionAt(0));
        moving.Anchor = Anchor.Distal;
        Mark farther = ladder.AddMark(49, ladder.RegionAt(1));
        Mark nearest = ladder.AddMark(new Segment(new(43, 0.02), new(43, 1)), ladder.RegionAt(1));
        var drag = new LadderMarkDrag(ladder, moving);
        drag.Preview(new(10, 0));

        Assert.IsTrue(drag.Commit(1, _ => 100));
        Assert.AreEqual(new Segment(new(30, 0), new(43, 1)), moving.Segment);
        Assert.AreEqual(new Segment(new(43, 0), new(43, 1)), nearest.Segment);
        CollectionAssert.AreEquivalent(new[] { nearest.Id }, moving.LinkedMarkIds.Distal.ToArray());
        Assert.IsTrue(nearest.LinkedMarkIds.Proximal.Contains(moving.Id));
        Assert.AreEqual(0, farther.LinkedMarkIds.Count);

        drag.Undo();
        Assert.AreEqual(new Segment(new(30, 0), new(30, 0.97)), moving.Segment);
        Assert.AreEqual(0.02, nearest.Segment.Proximal.Y);
        Assert.AreEqual(0, moving.LinkedMarkIds.Count);
        Assert.AreEqual(0, nearest.LinkedMarkIds.Count);
        drag.Apply();
        Assert.IsTrue(nearest.LinkedMarkIds.Proximal.Contains(moving.Id));
        Assert.AreEqual(43, moving.Segment.Distal.X);

        nearest.Anchor = Anchor.Proximal;
        var reverseDrag = new LadderMarkDrag(ladder, nearest);
        reverseDrag.Preview(new(20, 0.4));
        Assert.AreEqual(new Segment(new(63, 0), new(43, 1)), nearest.Segment);
        Assert.AreEqual(new Segment(new(30, 0), new(63, 1)), moving.Segment);
    }

    [TestMethod]
    public void FreeFormMarkSnapsAtBothBoundariesAndRestoresLinksOnRedo()
    {
        var ladder = Ladder.DefaultLadder();
        Mark above = ladder.AddMark(10, ladder.RegionAt(0));
        Mark below = ladder.AddMark(40, ladder.RegionAt(2));
        Region middle = ladder.RegionAt(1);
        var creation = new LadderMarkCreation(ladder, middle, new(12, 0.1));
        creation.Apply();
        creation.Preview(new(37, 1));

        Assert.IsTrue(creation.Commit(1, _ => 100));
        Mark created = middle.Marks.Single();
        Assert.AreEqual(new Segment(new(10, 0), new(40, 1)), created.Segment);
        Assert.IsTrue(above.LinkedMarkIds.Distal.Contains(created.Id));
        Assert.IsTrue(below.LinkedMarkIds.Proximal.Contains(created.Id));
        creation.Undo();
        Assert.AreEqual(0, above.LinkedMarkIds.Count);
        Assert.AreEqual(0, below.LinkedMarkIds.Count);
        Assert.AreEqual(0, middle.Marks.Count);
        creation.Apply();
        Assert.IsTrue(above.LinkedMarkIds.Distal.Contains(created.Id));
        Assert.IsTrue(below.LinkedMarkIds.Proximal.Contains(created.Id));
        Assert.AreEqual(new Segment(new(10, 0), new(40, 1)), created.Segment);
    }

    [TestMethod]
    public void SnapToleranceIsMeasuredAtTheCurrentZoom()
    {
        var ladder = Ladder.DefaultLadder();
        Mark moving = ladder.AddMark(20, ladder.RegionAt(0));
        Mark candidate = ladder.AddMark(39, ladder.RegionAt(1));
        var drag = new LadderMarkDrag(ladder, moving);
        drag.Preview(new(10, 0));

        Assert.IsTrue(drag.Commit(2, _ => 100));
        Assert.AreEqual(0, moving.LinkedMarkIds.Count);
        Assert.AreEqual(0, candidate.LinkedMarkIds.Count);
    }
}
