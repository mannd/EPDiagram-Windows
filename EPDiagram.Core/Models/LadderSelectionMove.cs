namespace EPDiagram.Core.Models;

public sealed class LadderSelectionMove : ILadderEdit
{
    private readonly Ladder ladder;
    private readonly HashSet<Mark> selected;
    private readonly (Mark Mark, Segment Segment)[] before;
    private (Mark Mark, Segment Segment)[] after = [];

    public LadderSelectionMove(Ladder ladder, IEnumerable<Mark> marks)
    {
        this.ladder = ladder;
        selected = marks.ToHashSet();
        before = selected.Concat(selected.SelectMany(mark => ladder.Lookup(mark.LinkedMarkIds.AllMarkIds)))
            .Distinct().Select(mark => (mark, mark.Segment)).ToArray();
    }

    public void Preview(double deltaX)
    {
        Undo();
        if (deltaX == 0)
        {
            return;
        }

        foreach (Mark mark in selected)
        {
            Segment segment = mark.Segment;
            mark.Segment = new Segment(segment.Proximal with { X = segment.Proximal.X + deltaX },
                segment.Distal with { X = segment.Distal.X + deltaX });
        }

        foreach (Mark mark in selected)
        {
            ladder.MoveLinkedMarks(mark, (segment, linked) =>
            {
                if (!selected.Contains(linked))
                {
                    linked.Segment = segment;
                }
            });
        }
    }

    public bool Commit()
    {
        after = before.Where(item => item.Mark.Segment != item.Segment)
            .Select(item => (item.Mark, item.Mark.Segment)).ToArray();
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
}
