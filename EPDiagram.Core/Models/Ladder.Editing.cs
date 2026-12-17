using EPDiagram.Core.Geometry;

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

    public void MoveLinkedMarks(Mark mark, Action<Segment, Mark>? applySegment = null, Segment? original = null)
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
            if (original is Segment before && MoveMiddleJunction(mark, before, linked, applySegment))
            {
                continue;
            }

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

    private static bool MoveMiddleJunction(Mark moved, Segment before, Mark linked, Action<Segment, Mark> applySegment)
    {
        const double contactTolerance = 1e-6;
        Segment other = linked.Segment;
        double sourceTop = SegmentGeometry.DistanceToPoint(other, before.Proximal);
        double sourceBottom = SegmentGeometry.DistanceToPoint(other, before.Distal);
        double targetTop = SegmentGeometry.DistanceToPoint(before, other.Proximal);
        double targetBottom = SegmentGeometry.DistanceToPoint(before, other.Distal);
        bool sourceTouches = Math.Min(sourceTop, sourceBottom) < contactTolerance;
        bool targetTouches = Math.Min(targetTop, targetBottom) < contactTolerance;
        // Endpoint-to-endpoint contacts can use the existing movement rules.
        if (sourceTouches == targetTouches)
        {
            return false;
        }

        if (sourceTouches)
        {
            Segment segment = moved.Segment;
            double scaleX = other.Proximal.Y == other.Distal.Y ? 1 : 0;
            // The branch tip slides along the other mark while the branch is dragged.
            moved.Segment = sourceTop < sourceBottom
                ? segment with { Proximal = SegmentGeometry.ProjectPoint(other, segment.Proximal, scaleX, 1) }
                : segment with { Distal = SegmentGeometry.ProjectPoint(other, segment.Distal, scaleX, 1) };
        }
        else
        {
            bool proximal = targetTop < targetBottom;
            DiagramPoint tip = proximal ? other.Proximal : other.Distal;
            double fraction = SegmentGeometry.ProjectionFraction(before, tip);
            DiagramPoint position = SegmentGeometry.PointAt(moved.Segment, fraction);
            applySegment(proximal ? other with { Proximal = position } : other with { Distal = position }, linked);
        }

        return true;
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
