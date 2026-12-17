using EPDiagram.Core.Geometry;

namespace EPDiagram.Core.Models;

/// <summary>Inserts a connector and its reciprocal links as one ladder edit.</summary>
public sealed class LadderConnection : ILadderEdit
{
    private readonly Ladder ladder;
    private readonly Region region;
    private readonly Mark? proximal;
    private readonly Mark? distal;
    private readonly Mark? middle;

    private LadderConnection(Ladder ladder, int regionIndex, Segment segment,
        Mark? proximal = null, Mark? distal = null, Mark? middle = null)
    {
        this.ladder = ladder;
        region = ladder.RegionAt(regionIndex);
        this.proximal = proximal;
        this.distal = distal;
        this.middle = middle;
        Connector = new Mark(segment);
    }

    public Mark Connector { get; }

    public static LadderConnection? Between(Ladder ladder, Mark first, DiagramPoint firstTap,
        Mark second, DiagramPoint secondTap, double zoom, double lowerRowHeight)
    {
        int firstRow = checked((int)first.RegionIndex);
        int secondRow = checked((int)second.RegionIndex);
        int distance = Math.Abs(firstRow - secondRow);
        if (distance is not (1 or 2))
        {
            return null;
        }

        bool firstIsUpper = firstRow < secondRow;
        Mark upper = firstIsUpper ? first : second;
        Mark lower = firstIsUpper ? second : first;
        int connectorRow = Math.Min(firstRow, secondRow) + 1;
        var start = new DiagramPoint(upper.Segment.Distal.X, 0);
        if (distance == 2)
        {
            return new LadderConnection(ladder, connectorRow,
                new Segment(start, new(lower.Segment.Proximal.X, 1)), proximal: upper, distal: lower);
        }

        DiagramPoint end = SegmentGeometry.ProjectPoint(lower.Segment.Normalized(),
            firstIsUpper ? secondTap : firstTap, zoom, lowerRowHeight);
        if (start == end)
        {
            return null;
        }

        return new LadderConnection(ladder, connectorRow, new Segment(start, end),
            proximal: upper, middle: lower);
    }

    public static LadderConnection? ToEmptySpace(Ladder ladder, Mark first, Region target, DiagramPoint tap)
    {
        if (ladder.IndexOfRegion(target) is not int row || tap.Y is <= 0 or >= 1)
        {
            return null;
        }

        LadderConnection connection;
        if (row == first.RegionIndex + 1 && first.Segment.Distal.Y > 0.9)
        {
            connection = new LadderConnection(ladder, row,
                new Segment(new(first.Segment.Distal.X, 0), tap), proximal: first);
        }
        else if (row == first.RegionIndex - 1 && first.Segment.Proximal.Y < 0.1)
        {
            connection = new LadderConnection(ladder, row,
                new Segment(tap, new(first.Segment.Proximal.X, 1)), distal: first);
        }
        else
        {
            return null;
        }

        connection.Connector.BlockSite = connection.Connector.Segment.Proximal == tap
            ? Mark.Endpoint.Proximal : Mark.Endpoint.Distal;
        return connection;
    }

    public void Apply()
    {
        ladder.AddMark(Connector, region);
        if (proximal is not null)
        {
            Connector.LinkedMarkIds.Proximal.Add(proximal.Id);
            proximal.LinkedMarkIds.Distal.Add(Connector.Id);
        }

        if (distal is not null)
        {
            Connector.LinkedMarkIds.Distal.Add(distal.Id);
            distal.LinkedMarkIds.Proximal.Add(Connector.Id);
        }

        if (middle is not null)
        {
            Connector.LinkedMarkIds.Middle.Add(middle.Id);
            middle.LinkedMarkIds.Middle.Add(Connector.Id);
        }
    }

    public void Undo()
    {
        var modes = ladder.AllMarks().Where(mark => mark != Connector).Select(mark => (mark, mark.Mode)).ToArray();
        ladder.DeleteMark(Connector);
        foreach (var (mark, mode) in modes)
        {
            mark.Mode = mode;
        }
    }
}
