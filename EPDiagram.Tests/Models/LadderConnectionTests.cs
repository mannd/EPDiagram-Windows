using EPDiagram.Core.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EPDiagram.Tests.Models;

[TestClass]
public sealed class LadderConnectionTests
{
    [TestMethod]
    public void BridgeWorksFromBottomUpAndRestoresReciprocalLinksOnRedo()
    {
        var ladder = Ladder.DefaultLadder();
        Mark upper = ladder.AddMark(30, ladder.RegionAt(0));
        Mark lower = ladder.AddMark(50, ladder.RegionAt(2));
        var edit = LadderConnection.Between(ladder, lower, new(50, 0.5), upper, new(30, 0.5), 1, 80)!;
        Mark connector = edit.Connector;

        edit.Apply();
        Assert.AreSame(connector, ladder.RegionAt(1).Marks.Single());
        Assert.AreEqual(new Segment(new(30, 0), new(50, 1)), connector.Segment);
        CollectionAssert.AreEquivalent(new[] { upper.Id }, connector.LinkedMarkIds.Proximal.ToArray());
        CollectionAssert.AreEquivalent(new[] { lower.Id }, connector.LinkedMarkIds.Distal.ToArray());
        Assert.IsTrue(upper.LinkedMarkIds.Distal.Contains(connector.Id));
        Assert.IsTrue(lower.LinkedMarkIds.Proximal.Contains(connector.Id));

        edit.Undo();
        Assert.IsNull(ladder.Lookup(connector.Id));
        Assert.AreEqual(0, upper.LinkedMarkIds.Count);
        Assert.AreEqual(0, lower.LinkedMarkIds.Count);
        edit.Apply();
        Assert.AreSame(connector, ladder.Lookup(connector.Id));
        Assert.IsTrue(upper.LinkedMarkIds.Distal.Contains(connector.Id));
        Assert.IsTrue(lower.LinkedMarkIds.Proximal.Contains(connector.Id));

        var drag = new LadderMarkDrag(ladder, upper);
        drag.Preview(new(12, 0));
        Assert.AreEqual(upper.Segment.Distal.X, connector.Segment.Proximal.X);
        Assert.AreEqual(lower.Segment.Proximal.X, connector.Segment.Distal.X);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AdjacentMarksJoinAtTheLowerTapRegardlessOfTapOrder(bool reverse)
    {
        var ladder = Ladder.DefaultLadder();
        Mark upper = ladder.AddMark(20, ladder.RegionAt(0));
        Mark lower = ladder.AddMark(50, ladder.RegionAt(1));
        var edit = reverse
            ? LadderConnection.Between(ladder, lower, new(54, 0.4), upper, new(20, 0.8), 2, 50)!
            : LadderConnection.Between(ladder, upper, new(20, 0.8), lower, new(54, 0.4), 2, 50)!;

        edit.Apply();
        Assert.AreEqual(new Segment(new(20, 0), new(50, 0.4)), edit.Connector.Segment);
        Assert.IsTrue(edit.Connector.LinkedMarkIds.Middle.Contains(lower.Id));
        Assert.IsTrue(lower.LinkedMarkIds.Middle.Contains(edit.Connector.Id));

        var dragBranch = new LadderMarkDrag(ladder, edit.Connector);
        dragBranch.Preview(new(10, 0));
        Assert.AreEqual(new Segment(new(30, 0), new(50, 0.4)), edit.Connector.Segment);
        dragBranch.Undo();

        var dragLower = new LadderMarkDrag(ladder, lower);
        dragLower.Preview(new(10, 0));
        Assert.AreEqual(new Segment(new(20, 0), new(60, 0.4)), edit.Connector.Segment);
        dragLower.Undo();

        edit.Undo();
        Assert.AreEqual(0, lower.LinkedMarkIds.Count);
    }

    [TestMethod]
    [DataRow(0, 1, Mark.Endpoint.Distal)]
    [DataRow(1, 0, Mark.Endpoint.Proximal)]
    public void EmptyAdjacentRowCreatesABlockedMark(int sourceRow, int targetRow, Mark.Endpoint block)
    {
        var ladder = Ladder.DefaultLadder();
        Mark first = ladder.AddMark(20, ladder.RegionAt(sourceRow));
        var edit = LadderConnection.ToEmptySpace(ladder, first, ladder.RegionAt(targetRow), new(40, 0.5))!;
        edit.Apply();

        Mark connector = ladder.RegionAt(targetRow).Marks.Single();
        Assert.AreEqual(block, connector.BlockSite);
        Assert.AreEqual(block == Mark.Endpoint.Proximal
            ? new Segment(new(40, 0.5), new(20, 1))
            : new Segment(new(20, 0), new(40, 0.5)), connector.Segment);
        Assert.IsTrue(first.LinkedMarkIds.AllMarkIds.Contains(connector.Id));
        edit.Undo();
        Assert.AreEqual(0, ladder.RegionAt(targetRow).Marks.Count);
        Assert.AreEqual(0, first.LinkedMarkIds.Count);
    }

    [TestMethod]
    public void IneligibleTargetsLeaveTheLadderUntouched()
    {
        var ladder = Ladder.DefaultLadder();
        Mark first = ladder.AddMark(new Segment(new(20, 0.2), new(20, 0.8)), ladder.RegionAt(0));
        Mark sameRow = ladder.AddMark(50, ladder.RegionAt(0));
        Assert.IsNull(LadderConnection.Between(ladder, first, new(20, 0.5), sameRow, new(50, 0.5), 1, 80));
        Assert.IsNull(LadderConnection.ToEmptySpace(ladder, first, ladder.RegionAt(1), new(30, 0.5)));
        Assert.IsNull(LadderConnection.ToEmptySpace(ladder, first, ladder.RegionAt(2), new(30, 0.5)));
        Assert.AreEqual(2, ladder.AllMarks().Count());
    }

    [TestMethod]
    public void BlockAndReciprocalLinksSurviveVersionFiveRoundTrip()
    {
        var diagram = new Diagram();
        Ladder ladder = diagram.Ladder;
        Mark first = ladder.AddMark(20, ladder.RegionAt(0));
        var edit = LadderConnection.ToEmptySpace(ladder, first, ladder.RegionAt(1), new(40, 0.5))!;
        edit.Apply();

        Diagram reopened = DiagramJsonCodec.Read(DiagramJsonCodec.Write(diagram));
        Mark loaded = reopened.Ladder.Lookup(edit.Connector.Id)!;
        Assert.AreEqual(edit.Connector.Segment, loaded.Segment);
        Assert.AreEqual(Mark.Endpoint.Distal, loaded.BlockSite);
        Assert.IsTrue(loaded.LinkedMarkIds.Proximal.Contains(first.Id));
        Assert.IsTrue(reopened.Ladder.Lookup(first.Id)!.LinkedMarkIds.Distal.Contains(loaded.Id));
        Assert.AreEqual(0, reopened.Ladder.ConnectedMarks.Count);
    }
}
