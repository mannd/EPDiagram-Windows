using EPDiagram.Core.Models;
using EPDiagram.Core.Geometry;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EPDiagram.Tests.Models;

[TestClass]
public sealed class LadderLabelTapTests
{
    [TestMethod]
    public void EmptySpaceTapCreatesOneVerticalMarkAtTheProjectedPosition()
    {
        var ladder = Ladder.DefaultLadder();
        Region region = ladder.RegionAt(1);
        var viewport = new DiagramHorizontalViewport(2, 250, 50);
        var edit = LadderTap.InEmptySpace(ladder, region, viewport.ToDocumentX(160));

        edit.Apply();
        Mark mark = region.Marks.Single();
        Assert.AreEqual(new Segment(new(180, 0), new(180, 1)), mark.Segment);
        Assert.AreSame(mark, ladder.AttachedMark);
        Assert.AreSame(region, ladder.ActiveRegion);
        Assert.AreSame(mark, ladder.Lookup(mark.Id));

        edit.Undo();
        Assert.AreEqual(0, region.Marks.Count);
        Assert.IsNull(ladder.Lookup(mark.Id));
        Assert.IsNull(ladder.AttachedMark);
        Assert.IsNull(ladder.ActiveRegion);

        edit.Apply();
        Assert.AreSame(mark, region.Marks.Single());
        Assert.AreSame(mark, ladder.AttachedMark);
    }

    [TestMethod]
    public void EmptySpaceTapWithAttachedMarkOnlyDetachesAndActivatesTheTappedRow()
    {
        var ladder = Ladder.DefaultLadder();
        Region first = ladder.RegionAt(0);
        Region second = ladder.RegionAt(1);
        Mark mark = ladder.AddMark(10, first);
        ladder.ActiveRegion = first;
        ladder.AttachedMark = mark;
        var edit = LadderTap.InEmptySpace(ladder, second, 25);

        edit.Apply();
        Assert.IsNull(ladder.AttachedMark);
        Assert.AreSame(second, ladder.ActiveRegion);
        Assert.AreSame(mark, ladder.AllMarks().Single());

        edit.Undo();
        Assert.AreSame(mark, ladder.AttachedMark);
        Assert.AreSame(first, ladder.ActiveRegion);
    }

    [TestMethod]
    public void MarkTapAttachesAndSecondTapCyclesAnchorWithUndoAndRedo()
    {
        var ladder = Ladder.DefaultLadder();
        Region first = ladder.RegionAt(0);
        Region second = ladder.RegionAt(1);
        Mark prior = ladder.AddMark(10, first);
        Mark target = ladder.AddMark(40, second);
        target.Anchor = Anchor.Distal;
        ladder.ActiveRegion = first;
        ladder.AttachedMark = prior;

        var attach = new LadderTap(ladder, second, target);
        attach.Apply();
        Assert.AreSame(second, ladder.ActiveRegion);
        Assert.AreEqual(Region.RegionMode.Normal, first.Mode);
        Assert.AreEqual(Region.RegionMode.Active, second.Mode);
        Assert.AreSame(target, ladder.AttachedMark);
        Assert.AreEqual(Anchor.Middle, target.Anchor);

        var cycle = new LadderTap(ladder, second, target);
        cycle.Apply();
        Assert.AreEqual(Anchor.Proximal, target.Anchor);
        cycle.Undo();
        Assert.AreEqual(Anchor.Middle, target.Anchor);
        cycle.Apply();
        Assert.AreEqual(Anchor.Proximal, target.Anchor);
        cycle.Undo();
        attach.Undo();
        Assert.AreSame(first, ladder.ActiveRegion);
        Assert.AreEqual(Region.RegionMode.Active, first.Mode);
        Assert.AreEqual(Region.RegionMode.Normal, second.Mode);
        Assert.AreSame(prior, ladder.AttachedMark);
        Assert.AreEqual(Anchor.Distal, target.Anchor);

        attach.Apply();
        Assert.AreSame(second, ladder.ActiveRegion);
        Assert.AreEqual(Region.RegionMode.Normal, first.Mode);
        Assert.AreEqual(Region.RegionMode.Active, second.Mode);
        Assert.AreSame(target, ladder.AttachedMark);
    }

    [TestMethod]
    public void TapChangesActiveRegionAndUndoRestoresAttachmentAndModes()
    {
        var ladder = Ladder.DefaultLadder();
        Region first = ladder.RegionAt(0);
        Region second = ladder.RegionAt(1);
        Mark mark = ladder.AddMark(20, first);
        Mark selected = ladder.AddMark(40, second);
        ladder.ActiveRegion = first;
        ladder.AttachedMark = mark;
        selected.Mode = Mark.MarkMode.Selected;
        second.Mode = Region.RegionMode.LabelSelected;
        var edit = new LadderTap(ladder, second);

        edit.Apply();
        Assert.AreSame(second, ladder.ActiveRegion);
        Assert.IsNull(ladder.AttachedMark);
        Assert.AreEqual(Mark.MarkMode.Normal, selected.Mode);

        edit.Undo();
        Assert.AreSame(first, ladder.ActiveRegion);
        Assert.AreSame(mark, ladder.AttachedMark);
        Assert.AreEqual(Mark.MarkMode.Attached, mark.Mode);
        Assert.AreEqual(Mark.MarkMode.Selected, selected.Mode);
        Assert.AreEqual(Region.RegionMode.LabelSelected, second.Mode);

        edit.Apply();
        Assert.AreSame(second, ladder.ActiveRegion);
        Assert.IsNull(ladder.AttachedMark);
        Assert.AreEqual(2, ladder.AllMarks().Count());
    }

    [TestMethod]
    public void TappingTheActiveLabelClearsIt()
    {
        var ladder = Ladder.DefaultLadder();
        Region region = ladder.RegionAt(0);
        ladder.ActiveRegion = region;

        new LadderTap(ladder, region).Apply();

        Assert.IsNull(ladder.ActiveRegion);
        Assert.AreEqual(Region.RegionMode.Normal, region.Mode);
    }
}
