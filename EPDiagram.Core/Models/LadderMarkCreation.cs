using EPDiagram.Core.Geometry;

namespace EPDiagram.Core.Models;

/// <summary>Creates a free-form mark in the region where a Normal-mode drag began.</summary>
public sealed class LadderMarkCreation : ILadderEdit
{
    private readonly Ladder ladder;
    private readonly Region region;
    private readonly DiagramPoint fixedPoint;
    private readonly bool startsAtBottom;
    private readonly Mark mark = new();
    private readonly Region? previousRegion;
    private readonly Mark? previousMark;
    private readonly (Region Region, Region.RegionMode Mode)[] regionModes;
    private readonly (Mark Mark, Mark.MarkMode Mode)[] markModes;

    public LadderMarkCreation(Ladder ladder, Region region, DiagramPoint start)
    {
        this.ladder = ladder;
        this.region = region;
        startsAtBottom = start.Y >= 0.8;
        fixedPoint = start with { Y = startsAtBottom ? 1 : start.Y < 0.2 ? 0 : start.Y };
        previousRegion = ladder.ActiveRegion;
        previousMark = ladder.AttachedMark;
        regionModes = ladder.Regions.Select(item => (item, item.Mode)).ToArray();
        markModes = ladder.AllMarks().Select(item => (item, item.Mode)).ToArray();
        mark.Segment = new Segment(fixedPoint, fixedPoint);
    }

    public void Apply()
    {
        ladder.AddMark(mark, region);
        ladder.ActiveRegion = region;
        ladder.AttachedMark = null;
    }

    public void Preview(DiagramPoint end)
    {
        if (end.Y is >= 0 and <= 1)
        {
            mark.Segment = startsAtBottom ? new Segment(end, fixedPoint) : new Segment(fixedPoint, end);
        }
    }

    public bool Commit()
    {
        if (mark.Height < 0.1 && mark.Width < 20)
        {
            Undo();
            return false;
        }

        Segment segment = mark.Segment;
        if (segment.Proximal.Y > segment.Distal.Y)
        {
            segment = new Segment(segment.Distal, segment.Proximal);
        }

        mark.Segment = new Segment(
            segment.Proximal.Y < 0.05 ? segment.Proximal with { Y = 0 } : segment.Proximal,
            segment.Distal.Y > 0.95 ? segment.Distal with { Y = 1 } : segment.Distal);
        return true;
    }

    public void Undo()
    {
        ladder.DeleteMark(mark);
        ladder.ActiveRegion = previousRegion;
        ladder.AttachedMark = previousMark;
        foreach (var (item, mode) in regionModes)
        {
            item.Mode = mode;
        }

        foreach (var (item, mode) in markModes)
        {
            item.Mode = mode;
        }
    }
}
