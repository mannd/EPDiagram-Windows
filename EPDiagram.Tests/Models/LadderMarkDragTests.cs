using EPDiagram.Core.Geometry;
using EPDiagram.Core.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EPDiagram.Tests.Models;

[TestClass]
public sealed class LadderMarkDragTests
{
    [TestMethod]
    public void OmnidirectionalCursorCanMoveFullHeightMarkThroughEitherBoundary()
    {
        var ladder = Ladder.DefaultLadder();
        Mark mark = ladder.AddMark(10, ladder.RegionAt(0));
        var original = mark.Segment;
        var drag = new LadderMarkDrag(ladder, mark, allowVerticalOverflow: true);

        drag.Preview(new DiagramPoint(0, 0.25));
        Assert.AreEqual(new Segment(new(10, 0.25), new(10, 1.25)), mark.Segment);
        Assert.AreEqual(new Segment(new(10, 0.25), new(10, 1)), mark.Segment.Normalized());
        Assert.AreEqual(new DiagramPoint(10, 0.625), mark.GetAnchorPosition());

        drag.Preview(new DiagramPoint(0, -0.25));
        Assert.AreEqual(new Segment(new(10, 0), new(10, 0.75)), mark.Segment.Normalized());
        Assert.IsTrue(drag.Commit());
        drag.Undo();
        Assert.AreEqual(original, mark.Segment);
        drag.Apply();
        Assert.AreEqual(new Segment(new(10, -0.25), new(10, 0.75)), mark.Segment);
    }

    [TestMethod]
    [DataRow(Anchor.Proximal, 15.0, 0.375, 30.0, 0.75)]
    [DataRow(Anchor.Distal, 10.0, 0.25, 35.0, 0.875)]
    [DataRow(Anchor.Middle, 15.0, 0.375, 35.0, 0.875)]
    public void DragMovesTheSelectedAnchorWithUndoAndRedo(Anchor anchor, double x0, double y0, double x1, double y1)
    {
        var ladder = Ladder.DefaultLadder();
        var original = new Segment(new(10, 0.25), new(30, 0.75));
        Mark mark = ladder.AddMark(original, ladder.RegionAt(0));
        mark.Anchor = anchor;
        var drag = new LadderMarkDrag(ladder, mark);

        drag.Preview(new DiagramPoint(2, 0));
        drag.Preview(new DiagramPoint(5, 0.125));
        var moved = new Segment(new(x0, y0), new(x1, y1));
        Assert.AreEqual(moved, mark.Segment);
        Assert.IsTrue(drag.Commit());
        drag.Undo();
        Assert.AreEqual(original, mark.Segment);
        drag.Apply();
        Assert.AreEqual(moved, mark.Segment);
    }

    [TestMethod]
    public void CancelRestoresLinkedGeometryAndFullHeightMarkStaysWithinRow()
    {
        var ladder = Ladder.DefaultLadder();
        Mark mark = ladder.AddMark(10, ladder.RegionAt(0));
        Mark linked = ladder.AddMark(10, ladder.RegionAt(1));
        mark.LinkedMarkIds.Distal.Add(linked.Id);
        var original = mark.Segment;
        var linkedOriginal = linked.Segment;
        var drag = new LadderMarkDrag(ladder, mark);

        drag.Preview(new DiagramPoint(15, 0.5));
        Assert.AreEqual(new Segment(new(25, 0), new(25, 1)), mark.Segment);
        Assert.AreEqual(25, linked.Segment.Proximal.X);
        Assert.AreEqual(linkedOriginal.Distal, linked.Segment.Distal);

        drag.Undo();
        Assert.AreEqual(original, mark.Segment);
        Assert.AreEqual(linkedOriginal, linked.Segment);
        Assert.IsFalse(drag.Commit());
    }
}
