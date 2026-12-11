using EPDiagram.Core.Geometry;

namespace EPDiagram.Core.Models;

public enum RegionRelation { Before, Same, After, Distant }

public sealed partial class Ladder
{
    public static bool MarksAreInDifferentRegions(IReadOnlyList<Mark> marks) =>
        marks.Count > 1 && marks.Skip(1).Any(mark => mark.RegionIndex != marks[0].RegionIndex);

    public bool MarksAreNotContiguous(IReadOnlyList<Mark> marks)
    {
        if (marks.Count == 0 || MarksAreInDifferentRegions(marks)
            || marks[0].RegionIndex < 0 || marks[0].RegionIndex >= RegionCount)
        {
            return true;
        }

        var selected = marks.ToHashSet();
        int previousIndex = -1;
        int matches = 0;
        var ordered = RegionOf(marks[0]).Marks.OrderBy(mark => mark.Segment.Proximal.X)
            .ThenBy(mark => mark.Segment.Distal.X);
        foreach (var (mark, index) in ordered.Select((mark, index) => (mark, index)))
        {
            if (!selected.Contains(mark))
            {
                continue;
            }

            if (previousIndex >= 0 && index != previousIndex + 1)
            {
                return true;
            }

            previousIndex = index;
            matches++;
        }

        return matches != selected.Count;
    }

    public static bool MarksIntersect(IReadOnlyList<Mark> marks) =>
        marks.Count == 2 && SegmentGeometry.Intersect(marks[0].Segment, marks[1].Segment);

    public static bool MarksAreVertical(IEnumerable<Mark> marks) => marks.All(MarkIsVertical);

    public static bool MarkIsVertical(Mark mark) => mark.Segment.Proximal.X == mark.Segment.Distal.X;

    public static bool MarksAreParallel(Mark first, Mark second) =>
        SegmentGeometry.AreParallel(first.Segment, second.Segment);

    public static double Difference(Mark first, Mark second) => Math.Min(
        Math.Abs(first.Segment.Proximal.X - second.Segment.Proximal.X),
        Math.Abs(first.Segment.Distal.X - second.Segment.Distal.X));

    public static DiagramPoint EarliestPoint(IEnumerable<Mark> marks) =>
        marks.MinBy(mark => mark.EarliestPoint.X)?.EarliestPoint ?? default;

    public static DiagramPoint LatestPoint(IEnumerable<Mark> marks) =>
        marks.MaxBy(mark => mark.LatestPoint.X)?.LatestPoint ?? default;

    public static double MeanCycleLength(IEnumerable<Mark> marks)
    {
        var positions = marks.Where(mark => mark.Segment.Proximal.Y <= 0)
            .Select(mark => mark.Segment.Proximal.X).Order().ToArray();
        return positions.Length > 1 ? (positions[^1] - positions[0]) / (positions.Length - 1) : 0;
    }

    public static RegionRelation RegionRelationBetweenMarks(Mark mark, Mark other) =>
        (other.RegionIndex - mark.RegionIndex) switch
        {
            -1 => RegionRelation.Before,
            0 => RegionRelation.Same,
            1 => RegionRelation.After,
            _ => RegionRelation.Distant
        };

    public IReadOnlyDictionary<int, IReadOnlyList<Interval>> LadderIntervals() =>
        Enumerable.Range(0, RegionCount).ToDictionary(index => index, index => RegionIntervals(RegionAt(index)));

    public static IReadOnlyList<Interval> RegionIntervals(Region region) => Interval.CreateIntervals(region);
}
