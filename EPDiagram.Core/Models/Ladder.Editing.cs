namespace EPDiagram.Core.Models;

public sealed partial class Ladder
{
    public LinkedMarks ResolveLinkedMarks(LinkedMarkIds ids)
    {
        var linked = new LinkedMarks();
        linked.Proximal.UnionWith(Lookup(ids.Proximal));
        linked.Middle.UnionWith(Lookup(ids.Middle));
        linked.Distal.UnionWith(Lookup(ids.Distal));
        return linked;
    }

    public void UnlinkAllMarks()
    {
        foreach (Mark mark in AllMarks())
        {
            mark.LinkedMarkIds = new LinkedMarkIds();
        }
    }

    public void MoveLinkedMarks(Mark mark, Action<Segment, Mark>? applySegment = null)
    {
        applySegment ??= static (segment, linkedMark) => linkedMark.Segment = segment;
        foreach (Mark linked in Lookup(mark.LinkedMarkIds.Proximal).Where(linked => linked != mark))
        {
            Segment segment = linked.Segment;
            applySegment(segment with { Distal = segment.Distal with { X = mark.Segment.Proximal.X } }, linked);
        }

        foreach (Mark linked in Lookup(mark.LinkedMarkIds.Distal).Where(linked => linked != mark))
        {
            Segment segment = linked.Segment;
            applySegment(segment with { Proximal = segment.Proximal with { X = mark.Segment.Distal.X } }, linked);
        }

        foreach (Mark linked in Lookup(mark.LinkedMarkIds.Middle).Where(linked => linked != mark))
        {
            Segment segment = linked.Segment;
            if (SegmentGeometry.DistanceToPoint(mark.Segment, segment.Proximal)
                < SegmentGeometry.DistanceToPoint(mark.Segment, segment.Distal))
            {
                if (mark.Segment.GetX(segment.Proximal.Y) is double x)
                {
                    segment = segment with { Proximal = segment.Proximal with { X = x } };
                }
            }
            else if (mark.Segment.GetX(segment.Distal.Y) is double x)
            {
                segment = segment with { Distal = segment.Distal with { X = x } };
            }

            applySegment(segment, linked);
        }
    }

    public void HideZone()
    {
        Zone.Start = 0;
        Zone.End = 0;
        Zone.IsVisible = false;
    }

    public void ClearBlock()
    {
        foreach (Mark mark in AllMarks())
        {
            mark.BlockSite = Mark.Endpoint.None;
        }
    }

    public void ClearImpulseOrigin()
    {
        foreach (Mark mark in AllMarks())
        {
            mark.ImpulseOriginSite = Mark.Endpoint.None;
        }
    }

    public void SetModeForMarkIds(Mark.MarkMode mode, LinkedMarkIds ids) =>
        SetModeForMarks(mode, Lookup(ids.AllMarkIds));

    public static void SetModeForMarks(Mark.MarkMode mode, IEnumerable<Mark> marks)
    {
        foreach (Mark mark in marks)
        {
            mark.Mode = mode;
        }
    }

    public void SetAllMarksWithMode(Mark.MarkMode mode) => SetModeForMarks(mode, AllMarks());

    public void SetAllRegionsWithMode(Region.RegionMode mode)
    {
        foreach (Region region in Regions)
        {
            region.Mode = mode;
        }
    }

    public void NormalizeAllMarks() => SetAllMarksWithMode(Mark.MarkMode.Normal);

    public void NormalizeAllMarksExceptAttachedMark()
    {
        NormalizeAllMarks();
        if (AttachedMark is not null)
        {
            AttachedMark.Mode = Mark.MarkMode.Attached;
        }
    }

    public void NormalizeRegions() => SetAllRegionsWithMode(Region.RegionMode.Normal);

    public void Normalize()
    {
        NormalizeAllMarks();
        NormalizeRegions();
    }

    public void ClearSelectedLabels()
    {
        foreach (Region region in AllRegionsWithMode(Region.RegionMode.LabelSelected))
        {
            region.Mode = Region.RegionMode.Normal;
        }
    }

    public static void SetMarksWithMode(Mark.MarkMode mode, Region region) => SetModeForMarks(mode, region.Marks);

    public static void SetMarksWithMode(Mark.MarkMode mode, IEnumerable<Region> regions) =>
        SetModeForMarks(mode, regions.SelectMany(region => region.Marks));

    public static IEnumerable<Mark> MarksWithMode(Mark.MarkMode mode, Region region) =>
        region.Marks.Where(mark => mark.Mode == mode);

    public IEnumerable<Mark> AllMarksWithMode(Mark.MarkMode mode) => AllMarks().Where(mark => mark.Mode == mode);

    public IEnumerable<Region> AllRegionsWithMode(Region.RegionMode mode) => Regions.Where(region => region.Mode == mode);

    public static Anchor[] AvailableAnchors(Mark mark) =>
        mark.LinkedMarkIds.Proximal.Count == 0 || mark.LinkedMarkIds.Distal.Count == 0
            ? [Anchor.Middle, Anchor.Proximal, Anchor.Distal]
            : [Anchor.Proximal, Anchor.Distal];

    public static Anchor DefaultAnchor(Mark mark) => AvailableAnchors(mark)[0];

    public static void ToggleAnchor(Mark? mark)
    {
        if (mark is not null)
        {
            Anchor[] anchors = AvailableAnchors(mark);
            mark.Anchor = anchors[(Array.IndexOf(anchors, mark.Anchor) + 1) % anchors.Length];
        }
    }

    public IEnumerable<Period> GetUniqueLadderPeriods() => AllMarks().SelectMany(mark => mark.Periods).Distinct();

    public static IEnumerable<Period> GetPeriodsFromIds(IEnumerable<Guid> ids, IEnumerable<Period> periods) =>
        ids.Join(periods.DistinctBy(period => period.Id), id => id, period => period.Id, (_, period) => period);
}
