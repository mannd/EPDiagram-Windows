using EPDiagram.Core.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EPDiagram.Tests.Models;

[TestClass]
public sealed class LadderMarkCreationTests
{
    [TestMethod]
    [DataRow(0.1, 0.97, 10.0, 0.0, 40.0, 1.0)]
    [DataRow(0.5, 0.25, 40.0, 0.25, 10.0, 0.5)]
    [DataRow(0.9, 0.03, 40.0, 0.0, 10.0, 1.0)]
    public void FreeFormDragUsesSwiftEndpointsAndStaysInItsStartingRegion(
        double startY, double endY, double x0, double y0, double x1, double y1)
    {
        var ladder = Ladder.DefaultLadder();
        Region first = ladder.RegionAt(0);
        Region second = ladder.RegionAt(1);
        Mark previous = ladder.AddMark(100, first);
        ladder.ActiveRegion = first;
        ladder.AttachedMark = previous;
        var drag = new LadderMarkCreation(ladder, second, new(10, startY));

        drag.Apply();
        drag.Preview(new(40, endY));
        drag.Preview(new(200, 1.25));
        Assert.IsTrue(drag.Commit());
        Mark created = second.Marks.Single();
        Assert.AreEqual(new Segment(new(x0, y0), new(x1, y1)), created.Segment);
        Assert.AreSame(second, ladder.ActiveRegion);
        Assert.IsNull(ladder.AttachedMark);

        drag.Undo();
        Assert.AreEqual(0, second.Marks.Count);
        Assert.AreSame(first, ladder.ActiveRegion);
        Assert.AreSame(previous, ladder.AttachedMark);
        drag.Apply();
        Assert.AreSame(created, second.Marks.Single());
    }

    [TestMethod]
    public void TinyDragRestoresTheOriginalLadderState()
    {
        var ladder = Ladder.DefaultLadder();
        Region region = ladder.RegionAt(0);
        var drag = new LadderMarkCreation(ladder, region, new(10, 0.5));

        drag.Apply();
        drag.Preview(new(12, 0.52));

        Assert.IsFalse(drag.Commit());
        Assert.AreEqual(0, region.Marks.Count);
        Assert.IsNull(ladder.ActiveRegion);
    }
}
