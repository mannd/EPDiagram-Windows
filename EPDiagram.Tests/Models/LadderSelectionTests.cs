using EPDiagram.Core.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EPDiagram.Tests.Models;

[TestClass]
public sealed class LadderSelectionTests
{
    [TestMethod]
    public void GroupDeleteRestoresMarkOrderAndReciprocalLinksOnUndo()
    {
        var ladder = Ladder.DefaultLadder();
        Region upper = ladder.RegionAt(0);
        Region lower = ladder.RegionAt(1);
        Mark first = ladder.AddMark(10, upper);
        Mark second = ladder.AddMark(20, upper);
        Mark linked = ladder.AddMark(10, lower);
        first.LinkedMarkIds.Distal.Add(linked.Id);
        linked.LinkedMarkIds.Proximal.Add(first.Id);

        var edit = new LadderSelectionDelete(ladder, [first, second]);
        Assert.AreEqual(0, upper.Marks.Count);
        Assert.AreEqual(0, linked.LinkedMarkIds.Count);

        edit.Undo();
        CollectionAssert.AreEqual(new[] { first, second }, upper.Marks);
        Assert.IsTrue(first.LinkedMarkIds.Distal.Contains(linked.Id));
        Assert.IsTrue(linked.LinkedMarkIds.Proximal.Contains(first.Id));
        edit.Apply();
        Assert.AreEqual(0, upper.Marks.Count);
    }

    [TestMethod]
    public void GroupMoveTranslatesSelectedMarksAndMovesAnExternalJoinedEndpoint()
    {
        var ladder = Ladder.DefaultLadder();
        Mark first = ladder.AddMark(10, ladder.RegionAt(0));
        Mark second = ladder.AddMark(20, ladder.RegionAt(0));
        Mark linked = ladder.AddMark(10, ladder.RegionAt(1));
        first.LinkedMarkIds.Distal.Add(linked.Id);
        linked.LinkedMarkIds.Proximal.Add(first.Id);
        var edit = new LadderSelectionMove(ladder, [first, second]);

        edit.Preview(5);
        edit.Preview(15);
        Assert.AreEqual(new Segment(new(25, 0), new(25, 1)), first.Segment);
        Assert.AreEqual(new Segment(new(35, 0), new(35, 1)), second.Segment);
        Assert.AreEqual(new Segment(new(25, 0), new(10, 1)), linked.Segment);
        Assert.IsTrue(edit.Commit());

        edit.Undo();
        Assert.AreEqual(new Segment(new(10, 0), new(10, 1)), linked.Segment);
        edit.Apply();
        Assert.AreEqual(25, linked.Segment.Proximal.X);
        Assert.IsTrue(linked.LinkedMarkIds.Proximal.Contains(first.Id));
    }
}
