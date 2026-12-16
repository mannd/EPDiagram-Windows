using EPDiagram.Core.Geometry;

namespace EPDiagram.Core.Models;

/// <summary>A reversible drag of an attached mark and its linked segments.</summary>
public sealed class LadderMarkDrag : ILadderEdit
{
    private readonly Ladder ladder;
    private readonly Mark mark;
    private readonly Anchor anchor;
    private readonly bool allowVerticalOverflow;
    private readonly (Mark Mark, Segment Segment)[] before;
    private (Mark Mark, Segment Segment)[] after = [];

    public LadderMarkDrag(Ladder ladder, Mark mark, bool allowVerticalOverflow = false)
    {
        this.ladder = ladder;
        this.mark = mark;
        anchor = mark.Anchor;
        this.allowVerticalOverflow = allowVerticalOverflow;
        before = [(mark, mark.Segment), .. ladder.Lookup(mark.LinkedMarkIds.AllMarkIds)
            .Where(link => link != mark).Select(link => (link, link.Segment))];
    }

    /// <summary>Previews a displacement from the original pointer position in region coordinates.</summary>
    public void Preview(DiagramPoint delta)
    {
        Undo();
        Segment start = before[0].Segment;
        var proximal = start.Proximal;
        var distal = start.Distal;
        mark.Segment = anchor switch
        {
            Anchor.Proximal => start with { Proximal = MoveEndpoint(proximal, delta) },
            Anchor.Distal => start with { Distal = MoveEndpoint(distal, delta) },
            _ => TranslateSegment(start, delta)
        };

        if (mark.Segment != start)
        {
            ladder.MoveLinkedMarks(mark);
        }
    }

    public bool Commit()
    {
        after = before.Where(entry => entry.Mark.Segment != entry.Segment)
            .Select(entry => (entry.Mark, entry.Mark.Segment)).ToArray();
        return after.Length > 0;
    }

    public void Apply() => Restore(after);

    public void Undo() => Restore(before);

    private static void Restore(IEnumerable<(Mark Mark, Segment Segment)> geometry)
    {
        foreach (var (mark, segment) in geometry)
        {
            mark.Segment = segment;
        }
    }

    private DiagramPoint MoveEndpoint(DiagramPoint point, DiagramPoint delta)
    {
        double y = point.Y + delta.Y;
        if (!allowVerticalOverflow)
        {
            y = Math.Clamp(y, Math.Min(0, point.Y), Math.Max(1, point.Y));
        }

        return new DiagramPoint(point.X + delta.X, y);
    }

    private Segment TranslateSegment(Segment segment, DiagramPoint delta)
    {
        double minY = Math.Min(segment.Proximal.Y, segment.Distal.Y);
        double maxY = Math.Max(segment.Proximal.Y, segment.Distal.Y);
        double dy = allowVerticalOverflow
            ? delta.Y
            : Math.Clamp(delta.Y, Math.Min(0, -minY), Math.Max(0, 1 - maxY));
        return new Segment(
            new(segment.Proximal.X + delta.X, segment.Proximal.Y + dy),
            new(segment.Distal.X + delta.X, segment.Distal.Y + dy));
    }
}
