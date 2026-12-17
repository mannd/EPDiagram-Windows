using EPDiagram.Core.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EPDiagram.Tests.Models;

[TestClass]
public sealed class LadderIntervalTests
{
    [TestMethod]
    public void PairsCrossingMarksInBoundaryOrderAndIncludesToleranceLimits()
    {
        Segment[] segments =
        [
            new(new(0, 0), new(300, 1)),
            new(new(100, 0.01), new(100, 0.99)),
            new(new(200, 0), new(200, 1)),
            new(new(150, 0.011), new(150, 0.989))
        ];

        CollectionAssert.AreEqual(new LadderInterval[]
        {
            new(IntervalBoundary.Proximal, 0, 100),
            new(IntervalBoundary.Proximal, 100, 200),
            new(IntervalBoundary.Distal, 100, 200),
            new(IntervalBoundary.Distal, 200, 300)
        }, LadderInterval.Calculate(segments).ToArray());
    }

    [TestMethod]
    public void DenseRowsStopAtTheSwiftLimit()
    {
        Segment[] segments = Enumerable.Range(0, 200)
            .Select(x => new Segment(new(x, 0), new(x, 1))).ToArray();
        Assert.AreEqual(396, LadderInterval.Calculate(segments[..199]).Count);
        Assert.AreEqual(0, LadderInterval.Calculate(segments).Count);
    }

    [TestMethod]
    [DataRow(IntervalGrouping.FullInterior, IntervalPlacement.Below, IntervalPlacement.Above,
        IntervalPlacement.Below, IntervalPlacement.Above)]
    [DataRow(IntervalGrouping.FullExterior, IntervalPlacement.Above, IntervalPlacement.Below,
        IntervalPlacement.Below, IntervalPlacement.Above)]
    [DataRow(IntervalGrouping.PartialAbove, IntervalPlacement.Above, IntervalPlacement.Above,
        IntervalPlacement.Hidden, IntervalPlacement.Above)]
    [DataRow(IntervalGrouping.PartialBelow, IntervalPlacement.Below, IntervalPlacement.Below,
        IntervalPlacement.Below, IntervalPlacement.Hidden)]
    public void GroupingPlacesLabelsAtSharedAndOuterBoundaries(IntervalGrouping grouping,
        IntervalPlacement top, IntervalPlacement bottom, IntervalPlacement sharedProximal,
        IntervalPlacement sharedDistal)
    {
        var proximal = new LadderInterval(IntervalBoundary.Proximal, 0, 100);
        var distal = new LadderInterval(IntervalBoundary.Distal, 0, 100);
        Assert.AreEqual(top, proximal.GetPlacement(grouping, firstRow: true, lastRow: false));
        Assert.AreEqual(bottom, distal.GetPlacement(grouping, firstRow: false, lastRow: true));
        Assert.AreEqual(sharedProximal, proximal.GetPlacement(grouping, firstRow: false, lastRow: true));
        Assert.AreEqual(sharedDistal, distal.GetPlacement(grouping, firstRow: true, lastRow: false));
    }

    [TestMethod]
    public void AddingDeletingAndMovingMarksOnlyInvalidatesChangedRegions()
    {
        var ladder = Ladder.DefaultLadder();
        Region first = ladder.RegionAt(0);
        Region second = ladder.RegionAt(1);
        foreach (Region region in new[] { first, second })
        {
            ladder.AddMark(0, region);
            ladder.AddMark(100, region);
        }

        var cache = new LadderIntervalCache();
        var originalFirst = cache.GetIntervals(first);
        var originalSecond = cache.GetIntervals(second);
        Mark added = ladder.AddMark(50, first);
        Assert.AreEqual(4, cache.GetIntervals(first).Count);
        Assert.AreSame(originalSecond, cache.GetIntervals(second));

        added.Segment = new Segment(new(25, 0), new(75, 1));
        Assert.AreEqual(25.0, cache.GetIntervals(first)[0].EndX);
        Assert.AreEqual(75.0, cache.GetIntervals(first)[2].EndX);
        ladder.DeleteMark(added);
        CollectionAssert.AreEqual(originalFirst.ToArray(), cache.GetIntervals(first).ToArray());
        Assert.AreSame(originalSecond, cache.GetIntervals(second));
    }

    [TestMethod]
    public void LinkedDragUndoAndRedoRefreshBothChangedRows()
    {
        var ladder = Ladder.DefaultLadder();
        Region upper = ladder.RegionAt(0);
        Region lower = ladder.RegionAt(1);
        Mark source = ladder.AddMark(100, upper);
        Mark linked = ladder.AddMark(100, lower);
        ladder.AddMark(0, upper);
        ladder.AddMark(0, lower);
        source.LinkedMarkIds.Distal.Add(linked.Id);
        linked.LinkedMarkIds.Proximal.Add(source.Id);
        var cache = new LadderIntervalCache();
        AssertSharedGap(100);

        var drag = new LadderMarkDrag(ladder, source);
        drag.Preview(new(25, 0));
        Assert.IsTrue(drag.Commit());
        AssertSharedGap(125);
        drag.Undo();
        AssertSharedGap(100);
        drag.Apply();
        AssertSharedGap(125);

        void AssertSharedGap(double end)
        {
            Assert.AreEqual(end, cache.GetIntervals(upper).Single(i => i.Boundary == IntervalBoundary.Distal).EndX);
            Assert.AreEqual(end, cache.GetIntervals(lower).Single(i => i.Boundary == IntervalBoundary.Proximal).EndX);
        }
    }
}
