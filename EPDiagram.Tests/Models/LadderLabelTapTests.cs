using EPDiagram.Core.Models;
using EPDiagram.Core.Geometry;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EPDiagram.Tests.Models;

[TestClass]
public sealed class LadderLabelTapTests
{
    [TestMethod]
    public void ImageTapCreatesAnAttachedMarkAndTheNextBackgroundTapDetachesIt()
    {
        var ladder = Ladder.DefaultLadder();
        Region region = ladder.RegionAt(0);
        var add = LadderTap.OnImage(ladder, region, 42);
        add.Apply();
        Mark mark = region.Marks.Single();
        Assert.AreSame(mark, ladder.AttachedMark);
        Assert.AreEqual(42, mark.Segment.Proximal.X);

        var detach = LadderTap.OnImage(ladder, region, 50);
        detach.Apply();
        Assert.IsNull(ladder.AttachedMark);
        Assert.AreSame(mark, region.Marks.Single());
        detach.Undo();
        Assert.AreSame(mark, ladder.AttachedMark);
        add.Undo();
        Assert.AreEqual(0, region.Marks.Count);
    }

    [TestMethod]
    public void DoubleTapDeletesOnlyTheHitMarkAndUndoRestoresItsReferences()
    {
        var ladder = Ladder.DefaultLadder();
        Region first = ladder.RegionAt(0);
        Region second = ladder.RegionAt(1);
        Mark mark = ladder.AddMark(20, first);
        Mark neighbor = ladder.AddMark(40, first);
        Mark linked = ladder.AddMark(20, second);
        linked.LinkedMarkIds.Proximal.Add(mark.Id);
        mark.LinkedMarkIds.Middle.Add(mark.Id);
        mark.LinkedMarkIds.Distal.Add(linked.Id);
        ladder.ConnectedMarks.AddRange([linked, mark]);
        ladder.ActiveRegion = second;
        ladder.AttachedMark = mark;
        var edit = LadderTap.DoubleTap(ladder, first, mark, 20);

        edit.Apply();
        Assert.AreSame(neighbor, first.Marks.Single());
        Assert.IsNull(ladder.Lookup(mark.Id));
        Assert.IsNull(ladder.AttachedMark);
        Assert.IsFalse(linked.LinkedMarkIds.Proximal.Contains(mark.Id));
        Assert.AreSame(linked, ladder.ConnectedMarks.Single());
        Assert.AreSame(first, ladder.ActiveRegion);

        edit.Undo();
        CollectionAssert.AreEqual(new[] { mark, neighbor }, first.Marks);
        CollectionAssert.AreEqual(new[] { linked, mark }, ladder.ConnectedMarks);
        Assert.AreSame(mark, ladder.Lookup(mark.Id));
        Assert.AreSame(mark, ladder.AttachedMark);
        Assert.AreSame(second, ladder.ActiveRegion);
        Assert.IsTrue(linked.LinkedMarkIds.Proximal.Contains(mark.Id));
        Assert.IsTrue(mark.LinkedMarkIds.Middle.Contains(mark.Id));
        Assert.AreEqual(Mark.MarkMode.Linked, linked.Mode);

        edit.Apply();
        Assert.AreSame(neighbor, first.Marks.Single());
        Assert.IsNull(ladder.Lookup(mark.Id));
    }

    [TestMethod]
    public void EmptyDoubleTapAddsOneAttachedMarkEvenInTheAlreadyActiveRow()
    {
        var ladder = Ladder.DefaultLadder();
        Region region = ladder.RegionAt(0);
        Mark prior = ladder.AddMark(20, region);
        ladder.ActiveRegion = region;
        ladder.AttachedMark = prior;
        var edit = LadderTap.DoubleTap(ladder, region, mark: null, documentX: 40);

        edit.Apply();
        Assert.AreEqual(2, region.Marks.Count);
        Assert.AreEqual(new Segment(new(40, 0), new(40, 1)), ladder.AttachedMark!.Segment);

        edit.Undo();
        Assert.AreSame(prior, region.Marks.Single());
        Assert.AreSame(prior, ladder.AttachedMark);
    }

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
    public void EmptySpaceTapInActiveRowWithAttachedMarkOnlyDetaches()
    {
        var ladder = Ladder.DefaultLadder();
        Region first = ladder.RegionAt(0);
        Mark mark = ladder.AddMark(10, first);
        ladder.ActiveRegion = first;
        ladder.AttachedMark = mark;
        var edit = LadderTap.InEmptySpace(ladder, first, 25);

        edit.Apply();
        Assert.IsNull(ladder.AttachedMark);
        Assert.AreSame(first, ladder.ActiveRegion);
        Assert.AreSame(mark, ladder.AllMarks().Single());

        edit.Undo();
        Assert.AreSame(mark, ladder.AttachedMark);
        Assert.AreSame(first, ladder.ActiveRegion);
    }

    [TestMethod]
    public void EmptySpaceTapInInactiveRowAddsAndAttachesMarkInOneEdit()
    {
        var ladder = Ladder.DefaultLadder();
        Region first = ladder.RegionAt(0);
        Region second = ladder.RegionAt(1);
        Mark previous = ladder.AddMark(10, first);
        ladder.ActiveRegion = first;
        ladder.AttachedMark = previous;
        var edit = LadderTap.InEmptySpace(ladder, second, 25);

        edit.Apply();
        Mark added = second.Marks.Single();
        Assert.AreEqual(new Segment(new(25, 0), new(25, 1)), added.Segment);
        Assert.AreSame(second, ladder.ActiveRegion);
        Assert.AreSame(added, ladder.AttachedMark);
        Assert.AreEqual(Mark.MarkMode.Normal, previous.Mode);

        edit.Undo();
        Assert.AreSame(first, ladder.ActiveRegion);
        Assert.AreSame(previous, ladder.AttachedMark);
        Assert.AreEqual(0, second.Marks.Count);
        Assert.IsNull(ladder.Lookup(added.Id));

        edit.Apply();
        Assert.AreSame(second, ladder.ActiveRegion);
        Assert.AreSame(added, ladder.AttachedMark);
        Assert.AreSame(added, second.Marks.Single());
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
