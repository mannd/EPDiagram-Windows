namespace EPDiagram.Core.Models;

public readonly record struct Interval(Interval.Boundary? ProximalBoundary, Interval.Boundary? DistalBoundary)
{
    public const double BoundaryTolerance = 0.01;
    public const double ProximalLimit = BoundaryTolerance;
    public const double DistalLimit = 1 - BoundaryTolerance;

    public readonly record struct Boundary(double? First, double? Second);

    public static IReadOnlyList<Interval> CreateIntervals(Region region)
    {
        var intervals = new List<Interval>();
        AddIntervals(region.Marks.Where(mark => mark.Segment.Proximal.Y <= ProximalLimit)
            .Select(mark => mark.Segment.Proximal.X).Order(), proximal: true);
        AddIntervals(region.Marks.Where(mark => mark.Segment.Distal.Y >= DistalLimit)
            .Select(mark => mark.Segment.Distal.X).Order(), proximal: false);
        return intervals;

        void AddIntervals(IEnumerable<double> positions, bool proximal)
        {
            double? previous = null;
            foreach (double position in positions)
            {
                if (previous.HasValue)
                {
                    var boundary = new Boundary(previous, position);
                    intervals.Add(proximal ? new Interval(boundary, null) : new Interval(null, boundary));
                }

                previous = position;
            }
        }
    }
}
