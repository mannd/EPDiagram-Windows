using EPDiagram.Core.Geometry;
using EPDiagram.Core.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace EPDiagram.Views;

internal sealed partial class BasicLadderDrawing
{
    private const double IntervalMargin = 10;
    private readonly LadderIntervalCache intervalCache = new();
    private readonly Dictionary<Region, IntervalRow> intervalRows = [];
    private Canvas? intervalSurface;
    private Brush? intervalInk;

    public IntervalGrouping IntervalGrouping { get; set; } = IntervalGrouping.FullInterior;

    public void ClearIntervalCache() => intervalCache.Clear();

    private void RefreshIntervals()
    {
        if (intervalSurface is not { } surface || measurementCalibration is not { IsCalibrated: true } calibration)
        {
            return;
        }

        for (int rowIndex = 0; rowIndex < rows.Count; rowIndex++)
        {
            var (region, top, bottom) = rows[rowIndex];
            var intervals = intervalCache.GetIntervals(region);
            if (intervalRows.TryGetValue(region, out var previous))
            {
                if (ReferenceEquals(previous.Intervals, intervals) && previous.Grouping == IntervalGrouping)
                {
                    continue;
                }

                foreach (var label in previous.Labels)
                {
                    surface.Children.Remove(label.Text);
                }
            }

            var labels = new List<IntervalLabel>();
            foreach (LadderInterval interval in intervals)
            {
                var placement = interval.GetPlacement(IntervalGrouping, rowIndex == 0, rowIndex == rows.Count - 1);
                if (placement == IntervalPlacement.Hidden
                    || calibration.MeasureHorizontalDistance(interval.EndX - interval.StartX) is not long value)
                {
                    continue;
                }

                var text = new TextBlock
                {
                    Text = value.ToString(),
                    FontSize = 15,
                    FontWeight = Microsoft.UI.Text.FontWeights.Medium,
                    Foreground = intervalInk,
                    IsHitTestVisible = false
                };
                text.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                Size size = text.DesiredSize;
                double boundaryY = interval.Boundary == IntervalBoundary.Proximal ? top : bottom;
                Canvas.SetTop(text, placement == IntervalPlacement.Above ? boundaryY - size.Height : boundaryY);
                surface.Children.Add(text);
                labels.Add(new IntervalLabel(interval, text, size.Width));
            }

            intervalRows[region] = new IntervalRow(intervals, IntervalGrouping, labels);
        }
    }

    private void PositionIntervalLabels(DiagramHorizontalViewport viewport)
    {
        foreach (var row in intervalRows.Values)
        {
            foreach (var (interval, text, width) in row.Labels)
            {
                double start = viewport.ToViewportX(interval.StartX);
                double end = viewport.ToViewportX(interval.EndX);
                double left = start + (end - start - width) / 2;
                Canvas.SetLeft(text, left);
                text.Visibility = left > gutterWidth && end - start > width + IntervalMargin
                    ? Visibility.Visible : Visibility.Collapsed;
            }
        }
    }

    public void RefreshIntervals(DiagramHorizontalViewport viewport)
    {
        RefreshIntervals();
        PositionIntervalLabels(viewport);
    }

    private sealed record IntervalRow(
        IReadOnlyList<LadderInterval> Intervals, IntervalGrouping Grouping, List<IntervalLabel> Labels);

    private readonly record struct IntervalLabel(LadderInterval Interval, TextBlock Text, double Width);
}
