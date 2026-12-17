namespace EPDiagram.Core.Models;

/// <summary>Reuses interval pairs until the associated region's geometry changes.</summary>
public sealed class LadderIntervalCache
{
    private readonly Dictionary<Region, (Segment[] Segments, IReadOnlyList<LadderInterval> Intervals)> cached =
        new(ReferenceEqualityComparer.Instance);

    public IReadOnlyList<LadderInterval> GetIntervals(Region region)
    {
        var marks = region.Marks;
        if (marks.Count is < 2 or > LadderInterval.MaximumMarkCount)
        {
            cached.Remove(region);
            return Array.Empty<LadderInterval>();
        }

        if (cached.TryGetValue(region, out var entry) && entry.Segments.Length == marks.Count)
        {
            int index = 0;
            while (index < marks.Count && entry.Segments[index] == marks[index].Segment)
            {
                index++;
            }

            if (index == marks.Count)
            {
                return entry.Intervals;
            }
        }

        var segments = marks.Select(mark => mark.Segment).ToArray();
        var intervals = LadderInterval.Calculate(segments);
        cached[region] = (segments, intervals);
        return intervals;
    }

    public void Clear() => cached.Clear();
}
