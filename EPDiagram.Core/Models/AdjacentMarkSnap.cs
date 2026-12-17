using EPDiagram.Core.Geometry;

namespace EPDiagram.Core.Models;

/// <summary>Snaps facing endpoints in adjacent regions and records both directions of the link.</summary>
internal sealed class AdjacentMarkSnap(Mark mark, Mark? above, Mark? below)
{
    private readonly Segment original = mark.Segment;
    private readonly Connection? proximal = above is null ? null : new(mark, above, proximal: true);
    private readonly Connection? distal = below is null ? null : new(mark, below, proximal: false);

    public static AdjacentMarkSnap? Find(
        Ladder ladder, Mark mark, double zoom, Func<Region, double> rowHeight,
        bool snapProximal = true, bool snapDistal = true)
    {
        const double tolerance = 15;
        Region region = ladder.RegionOf(mark);
        double height = rowHeight(region);
        Segment segment = mark.Segment.Normalized();
        Mark? above = snapProximal && mark.LinkedMarkIds.Proximal.Count == 0
            ? Closest(ladder.RegionBefore(region), segment.Proximal, proximal: true)
            : null;
        Mark? below = snapDistal && mark.LinkedMarkIds.Distal.Count == 0
            ? Closest(ladder.RegionAfter(region), segment.Distal, proximal: false)
            : null;
        return above is null && below is null ? null : new AdjacentMarkSnap(mark, above, below);

        Mark? Closest(Region? neighbor, DiagramPoint movingEndpoint, bool proximal)
        {
            if (neighbor is null || height <= 0)
            {
                return null;
            }

            double neighborHeight = rowHeight(neighbor);
            if (neighborHeight <= 0)
            {
                return null;
            }

            Mark? closest = null;
            double bestDistance = tolerance;
            foreach (Mark candidate in neighbor.Marks)
            {
                Segment other = candidate.Segment.Normalized();
                var endpoint = proximal ? other.Distal : other.Proximal;
                double gapY = proximal
                    ? movingEndpoint.Y * height + (1 - endpoint.Y) * neighborHeight
                    : (1 - movingEndpoint.Y) * height + endpoint.Y * neighborHeight;
                double distance = double.Hypot((movingEndpoint.X - endpoint.X) * zoom, gapY);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    closest = candidate;
                }
            }

            return closest;
        }
    }

    public void Apply()
    {
        proximal?.Apply();
        distal?.Apply();
    }

    public void Undo()
    {
        proximal?.Undo();
        distal?.Undo();
        mark.Segment = original;
    }

    private sealed class Connection(Mark source, Mark neighbor, bool proximal)
    {
        private readonly Segment original = neighbor.Segment;
        private readonly HashSet<Guid> sourceIds = proximal ? source.LinkedMarkIds.Proximal : source.LinkedMarkIds.Distal;
        private readonly HashSet<Guid> neighborIds = proximal ? neighbor.LinkedMarkIds.Distal : neighbor.LinkedMarkIds.Proximal;
        private readonly bool hadReciprocalId = (proximal ? neighbor.LinkedMarkIds.Distal : neighbor.LinkedMarkIds.Proximal)
            .Contains(source.Id);

        public void Apply()
        {
            var point = proximal ? original.Distal with { Y = 1 } : original.Proximal with { Y = 0 };
            source.Segment = proximal
                ? source.Segment with { Proximal = point with { Y = 0 } }
                : source.Segment with { Distal = point with { Y = 1 } };
            neighbor.Segment = proximal
                ? neighbor.Segment with { Distal = point }
                : neighbor.Segment with { Proximal = point };
            sourceIds.Add(neighbor.Id);
            neighborIds.Add(source.Id);
        }

        public void Undo()
        {
            sourceIds.Remove(neighbor.Id);
            if (!hadReciprocalId)
            {
                neighborIds.Remove(source.Id);
            }

            neighbor.Segment = original;
        }
    }
}
