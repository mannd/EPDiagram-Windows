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
    private readonly (Mark Mark, bool Proximal)[] proximalGroup;
    private readonly (Mark Mark, bool Proximal)[] distalGroup;
    private (Mark Mark, Segment Segment)[] after = [];
    private AdjacentMarkSnap? snap;

    public LadderMarkDrag(Ladder ladder, Mark mark, bool allowVerticalOverflow = false)
    {
        this.ladder = ladder;
        this.mark = mark;
        anchor = mark.Anchor;
        this.allowVerticalOverflow = allowVerticalOverflow;
        proximalGroup = GetJoinedEndpoints(proximal: true);
        distalGroup = GetJoinedEndpoints(proximal: false);
        before = new[] { mark }.Concat(ladder.Lookup(mark.LinkedMarkIds.AllMarkIds))
            .Concat(proximalGroup.Select(endpoint => endpoint.Mark))
            .Concat(distalGroup.Select(endpoint => endpoint.Mark))
            .Distinct().Select(item => (item, item.Segment)).ToArray();
    }

    /// <summary>Previews a displacement from the original pointer position in region coordinates.</summary>
    public void Preview(DiagramPoint delta)
    {
        Restore(before);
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
            // A joined endpoint can slide along the shared boundary, including at a junction with several marks.
            if (proximalGroup.Length > 1)
            {
                MoveJoinedEndpoints(proximalGroup, mark.Segment.Proximal.X);
            }

            if (distalGroup.Length > 1)
            {
                MoveJoinedEndpoints(distalGroup, mark.Segment.Distal.X);
            }

            ladder.MoveLinkedMarks(mark, original: start);
        }
    }

    public bool Commit(double zoom = 1, Func<Region, double>? rowHeight = null)
    {
        after = before.Where(entry => entry.Mark.Segment != entry.Segment)
            .Select(entry => (entry.Mark, entry.Mark.Segment)).ToArray();
        Segment original = before[0].Segment;
        if (rowHeight is not null && mark.Segment != original)
        {
            snap = AdjacentMarkSnap.Find(ladder, mark, zoom, rowHeight,
                mark.Segment.Proximal != original.Proximal, mark.Segment.Distal != original.Distal);
            snap?.Apply();
        }

        return after.Length > 0;
    }

    public void Apply()
    {
        Restore(after);
        snap?.Apply();
    }

    public void Undo()
    {
        snap?.Undo();
        Restore(before);
    }

    private (Mark Mark, bool Proximal)[] GetJoinedEndpoints(bool proximal)
    {
        var endpoints = new HashSet<(Mark Mark, bool Proximal)> { (mark, proximal) };
        var pending = new Queue<(Mark Mark, bool Proximal)>(endpoints);
        while (pending.TryDequeue(out var endpoint))
        {
            var ids = endpoint.Proximal ? endpoint.Mark.LinkedMarkIds.Proximal : endpoint.Mark.LinkedMarkIds.Distal;
            long neighborIndex = endpoint.Mark.RegionIndex + (endpoint.Proximal ? -1 : 1);
            foreach (Mark linked in ladder.Lookup(ids))
            {
                var reciprocal = endpoint.Proximal ? linked.LinkedMarkIds.Distal : linked.LinkedMarkIds.Proximal;
                if (linked.RegionIndex == neighborIndex && reciprocal.Contains(endpoint.Mark.Id)
                    && endpoints.Add((linked, !endpoint.Proximal)))
                {
                    pending.Enqueue((linked, !endpoint.Proximal));
                }
            }
        }

        return endpoints.ToArray();
    }

    private static void MoveJoinedEndpoints(IEnumerable<(Mark Mark, bool Proximal)> endpoints, double x)
    {
        foreach (var (item, proximal) in endpoints)
        {
            item.Segment = proximal
                ? item.Segment with { Proximal = new DiagramPoint(x, 0) }
                : item.Segment with { Distal = new DiagramPoint(x, 1) };
        }
    }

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
