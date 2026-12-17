namespace EPDiagram.Core.Models;

public enum IntervalBoundary { Proximal, Distal }

public enum IntervalGrouping { FullInterior, FullExterior, PartialAbove, PartialBelow }

public enum IntervalPlacement { Above, Below, Hidden }

/// <summary>A pair of neighboring marks on one region boundary, in document coordinates.</summary>
public readonly record struct LadderInterval(IntervalBoundary Boundary, double StartX, double EndX)
{
    public const int MaximumMarkCount = 199;
    private const double BoundaryTolerance = 0.01;

    public static IReadOnlyList<LadderInterval> Calculate(IReadOnlyList<Segment> segments)
    {
        if (segments.Count is < 2 or > MaximumMarkCount)
        {
            return [];
        }

        var intervals = new List<LadderInterval>();
        AddPairs(segments.Where(s => s.Proximal.Y <= BoundaryTolerance).Select(s => s.Proximal.X),
            IntervalBoundary.Proximal);
        AddPairs(segments.Where(s => s.Distal.Y >= 1 - BoundaryTolerance).Select(s => s.Distal.X),
            IntervalBoundary.Distal);
        return intervals;

        void AddPairs(IEnumerable<double> endpoints, IntervalBoundary boundary)
        {
            double[] sorted = endpoints.Order().ToArray();
            for (int i = 1; i < sorted.Length; i++)
            {
                intervals.Add(new LadderInterval(boundary, sorted[i - 1], sorted[i]));
            }
        }
    }

    public IntervalPlacement GetPlacement(IntervalGrouping grouping, bool firstRow, bool lastRow) =>
        (grouping, Boundary) switch
        {
            (IntervalGrouping.FullExterior, IntervalBoundary.Proximal) when firstRow => IntervalPlacement.Above,
            (IntervalGrouping.FullExterior, IntervalBoundary.Distal) when lastRow => IntervalPlacement.Below,
            (IntervalGrouping.PartialAbove, IntervalBoundary.Proximal) when !firstRow => IntervalPlacement.Hidden,
            (IntervalGrouping.PartialAbove, _) => IntervalPlacement.Above,
            (IntervalGrouping.PartialBelow, IntervalBoundary.Distal) when !lastRow => IntervalPlacement.Hidden,
            (IntervalGrouping.PartialBelow, _) => IntervalPlacement.Below,
            (_, IntervalBoundary.Proximal) => IntervalPlacement.Below,
            _ => IntervalPlacement.Above
        };
}
