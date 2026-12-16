namespace EPDiagram.Core.Models;

/// <summary>A reversible Normal mode tap in the ladder.</summary>
public sealed class LadderTap : ILadderEdit
{
    private readonly Ladder ladder;
    private readonly Region? previousRegion;
    private readonly Region? nextRegion;
    private readonly Mark? previousMark;
    private readonly Mark? nextMark;
    private readonly bool createsMark;
    private readonly Mark? deletedMark;
    private readonly int deletedMarkIndex;
    private readonly HashSet<Guid>[] deletedMarkReferences = [];
    private readonly Mark[] connectedMarks = [];
    private readonly Anchor previousAnchor;
    private readonly (Region Region, Region.RegionMode Mode)[] regionModes;
    private readonly (Mark Mark, Mark.MarkMode Mode)[] markModes;

    public LadderTap(Ladder ladder, Region region, Mark? mark = null)
        : this(ladder, region, mark, emptySpaceX: null)
    {
    }

    public static LadderTap InEmptySpace(Ladder ladder, Region region, double documentX) =>
        new(ladder, region, mark: null, emptySpaceX: documentX);

    public static LadderTap OnImage(Ladder ladder, Region region, double documentX) =>
        new(ladder, region, mark: null, emptySpaceX: documentX, imageTap: true);

    public static LadderTap DoubleTap(Ladder ladder, Region region, Mark? mark, double documentX) =>
        new(ladder, region, mark, emptySpaceX: mark is null ? documentX : null, doubleTap: true);

    private LadderTap(Ladder ladder, Region region, Mark? mark, double? emptySpaceX,
        bool doubleTap = false, bool imageTap = false)
    {
        this.ladder = ladder;
        previousRegion = ladder.ActiveRegion;
        nextRegion = emptySpaceX is null && mark is null && previousRegion == region ? null : region;
        previousMark = ladder.AttachedMark;
        createsMark = emptySpaceX.HasValue && (doubleTap || previousMark is null || (!imageTap && previousRegion != region));
        deletedMark = doubleTap ? mark : null;
        nextMark = createsMark ? new Mark(emptySpaceX!.Value) : deletedMark is null ? mark : null;
        previousAnchor = mark?.Anchor ?? Anchor.Middle;
        regionModes = ladder.Regions.Select(item => (item, item.Mode)).ToArray();
        markModes = ladder.AllMarks().Select(mark => (mark, mark.Mode)).ToArray();
        if (deletedMark is not null)
        {
            deletedMarkIndex = region.Marks.IndexOf(deletedMark);
            deletedMarkReferences = ladder.AllMarks()
                .SelectMany(item => new[] { item.LinkedMarkIds.Proximal, item.LinkedMarkIds.Middle, item.LinkedMarkIds.Distal })
                .Where(ids => ids.Contains(deletedMark.Id)).ToArray();
            connectedMarks = ladder.ConnectedMarks.ToArray();
        }
    }

    public void Apply()
    {
        if (createsMark)
        {
            ladder.AddMark(nextMark!, nextRegion!);
        }

        ladder.ActiveRegion = nextRegion;
        if (deletedMark is not null)
        {
            ladder.DeleteMark(deletedMark);
            return;
        }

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

        if (deletedMark is not null)
        {
            Region region = nextRegion!;
            ladder.AddMark(deletedMark, region, newMark: false);
            region.Marks.RemoveAt(region.Marks.Count - 1);
            region.Marks.Insert(deletedMarkIndex, deletedMark);
            foreach (HashSet<Guid> ids in deletedMarkReferences)
            {
                ids.Add(deletedMark.Id);
            }

            ladder.ConnectedMarks.Clear();
            ladder.ConnectedMarks.AddRange(connectedMarks);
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
