namespace EPDiagram.Core.Models;

/// <summary>A reversible Normal mode tap in the ladder.</summary>
public sealed class LadderTap
{
    private readonly Ladder ladder;
    private readonly Region? previousRegion;
    private readonly Region? nextRegion;
    private readonly Mark? previousMark;
    private readonly Mark? nextMark;
    private readonly bool createsMark;
    private readonly Anchor previousAnchor;
    private readonly (Region Region, Region.RegionMode Mode)[] regionModes;
    private readonly (Mark Mark, Mark.MarkMode Mode)[] markModes;

    public LadderTap(Ladder ladder, Region region, Mark? mark = null)
        : this(ladder, region, mark, emptySpaceX: null)
    {
    }

    public static LadderTap InEmptySpace(Ladder ladder, Region region, double documentX) =>
        new(ladder, region, mark: null, emptySpaceX: documentX);

    private LadderTap(Ladder ladder, Region region, Mark? mark, double? emptySpaceX)
    {
        this.ladder = ladder;
        previousRegion = ladder.ActiveRegion;
        nextRegion = emptySpaceX is null && mark is null && previousRegion == region ? null : region;
        previousMark = ladder.AttachedMark;
        createsMark = emptySpaceX.HasValue && previousMark is null;
        nextMark = createsMark ? new Mark(emptySpaceX!.Value) : mark;
        previousAnchor = mark?.Anchor ?? Anchor.Middle;
        regionModes = ladder.Regions.Select(item => (item, item.Mode)).ToArray();
        markModes = ladder.AllMarks().Select(mark => (mark, mark.Mode)).ToArray();
    }

    public void Apply()
    {
        if (createsMark)
        {
            ladder.AddMark(nextMark!, nextRegion!);
        }

        ladder.ActiveRegion = nextRegion;
        ladder.AttachedMark = nextMark;
        if (nextMark is not null)
        {
            if (ReferenceEquals(previousMark, nextMark))
            {
                Ladder.ToggleAnchor(nextMark);
            }
            else
            {
                nextMark.Anchor = Ladder.DefaultAnchor(nextMark);
            }
        }
    }

    public void Undo()
    {
        if (createsMark)
        {
            ladder.DeleteMark(nextMark!);
        }

        ladder.ActiveRegion = previousRegion;
        ladder.AttachedMark = previousMark;
        if (nextMark is not null)
        {
            nextMark.Anchor = previousAnchor;
        }
        foreach (var (region, mode) in regionModes)
        {
            region.Mode = mode;
        }

        foreach (var (mark, mode) in markModes)
        {
            mark.Mode = mode;
        }
    }
}
