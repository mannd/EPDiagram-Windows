using EPDiagram.Core.Geometry;
using EPDiagram.Core.Models;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.UI;

namespace EPDiagram.Views;

internal sealed partial class BasicLadderDrawing
{
    private const double HitRadius = 10;
    private const double AnchorDiameter = 8;
    private const double BlockWidth = 20;
    private const double MeasurementOffset = 13;
    private const double MeasurementLineHeight = 18;
    private readonly List<(Line Shape, Region Region, Mark Mark, double Top, double Bottom)> marks = [];
    private readonly List<(Line Shape, Mark Mark, double Top, double Height)> blocks = [];
    private readonly List<(TextBlock Text, Mark Mark, double Top, double Height)> conductionLabels = [];
    private readonly List<(Region Region, double Top, double Bottom)> rows = [];
    private (Ellipse Shape, Mark Mark, Region Region, double Top, double Height)? anchor;
    private Calibration? measurementCalibration;
    private double gutterWidth;

    public void SetHorizontalViewport(DiagramHorizontalViewport viewport)
    {
        foreach (var (shape, _, mark, _, _) in marks)
        {
            Segment segment = mark.Segment;
            double x1 = viewport.ToViewportX(segment.Proximal.X);
            double x2 = viewport.ToViewportX(segment.Distal.X);
            double left = Math.Min(x1, x2);
            Canvas.SetLeft(shape, left);
            shape.X1 = x1 - left;
            shape.X2 = x2 - left;
        }

        if (anchor is { } indicator)
        {
            Canvas.SetLeft(indicator.Shape, viewport.ToViewportX(indicator.Mark.GetAnchorPosition().X) - AnchorDiameter / 2);
        }

        foreach (var (shape, mark, _, _) in blocks)
        {
            Canvas.SetLeft(shape, viewport.ToViewportX(BlockPoint(mark).X) - BlockWidth / 2);
        }

        foreach (var (text, mark, _, _) in conductionLabels)
        {
            double x = viewport.ToViewportX(mark.Segment.Midpoint.X) + MeasurementOffset;
            Canvas.SetLeft(text, x);
            text.Visibility = x > gutterWidth && viewport.ToViewportX(mark.Segment.LatestPoint.X) > gutterWidth
                && text.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        PositionIntervalLabels(viewport);
    }

    public void UpdateMarkGeometry(DiagramHorizontalViewport viewport)
    {
        foreach (var (shape, _, mark, top, bottom) in marks)
        {
            Segment visible = mark.Segment.Normalized();
            shape.Y1 = top + visible.Proximal.Y * (bottom - top);
            shape.Y2 = top + visible.Distal.Y * (bottom - top);
        }

        if (anchor is { } indicator)
        {
            Canvas.SetTop(indicator.Shape, indicator.Top + indicator.Mark.GetAnchorPosition().Y
                * indicator.Height - AnchorDiameter / 2);
        }

        foreach (var (shape, mark, top, height) in blocks)
        {
            Canvas.SetTop(shape, top + BlockPoint(mark).Y * height);
        }

        foreach (var (text, mark, top, height) in conductionLabels)
        {
            UpdateConductionLabel(text, mark, top, height);
        }

        SetHorizontalViewport(viewport);
    }

    public (Region Region, Mark Mark, double RowHeight)? HitMark(Point position)
    {
        if (position.X < gutterWidth)
        {
            return null;
        }

        (Region Region, Mark Mark, double RowHeight)? nearest = null;
        double bestDistance = HitRadius * HitRadius;
        foreach (var (line, region, mark, top, bottom) in marks)
        {
            if (position.Y < top || position.Y > bottom)
            {
                continue;
            }

            double dx = line.X2 - line.X1;
            double dy = line.Y2 - line.Y1;
            double x = position.X - Canvas.GetLeft(line) - line.X1;
            double y = position.Y - line.Y1;
            double length = dx * dx + dy * dy;
            double fraction = length > 0 ? Math.Clamp((x * dx + y * dy) / length, 0, 1) : 0;
            double distanceX = x - fraction * dx;
            double distanceY = y - fraction * dy;
            double distance = distanceX * distanceX + distanceY * distanceY;
            if (distance < bestDistance)
            {
                bestDistance = distance;
                nearest = (region, mark, bottom - top);
            }
        }

        return nearest;
    }

    public Region? HitRegion(Point position) => HitRow(position)?.Region;

    public double GetRowHeight(Region region)
    {
        foreach (var (item, top, bottom) in rows)
        {
            if (ReferenceEquals(item, region))
            {
                return bottom - top;
            }
        }

        return 0;
    }

    public (Region Region, double Height, double AnchorY)? GetAttachedAnchor()
    {
        if (anchor is not { } indicator)
        {
            return null;
        }

        return (indicator.Region, indicator.Height, indicator.Top + indicator.Mark.GetAnchorPosition().Y * indicator.Height);
    }

    public (Region Region, double Top, double Height)? HitRow(Point position)
    {
        if (position.X >= gutterWidth)
        {
            foreach (var (region, top, bottom) in rows)
            {
                if (position.Y >= top && position.Y < bottom)
                {
                    return (region, top, bottom - top);
                }
            }
        }

        return null;
    }

    public IEnumerable<Region> RowsIntersecting(double top, double bottom) =>
        rows.Where(row => row.Top <= bottom && row.Bottom >= top).Select(row => row.Region);

    public void Draw(Canvas surface, Ladder ladder, Calibration calibration, ElementTheme theme, Action<Region> onLabelTap,
        IReadOnlySet<Mark>? selection = null, IReadOnlySet<Region>? selectedRegions = null,
        IReadOnlySet<Mark>? connections = null)
    {
        marks.Clear();
        blocks.Clear();
        conductionLabels.Clear();
        measurementCalibration = calibration;
        rows.Clear();
        intervalRows.Clear();
        anchor = null;
        surface.Children.Clear();
        double width = surface.ActualWidth;
        double height = surface.ActualHeight;
        if (width <= 0 || height <= 0 || ladder.RegionCount == 0)
        {
            return;
        }

        bool dark = theme == ElementTheme.Dark;
        var ink = new SolidColorBrush(dark ? Colors.Gainsboro : Colors.Black);
        var gutter = new SolidColorBrush(dark
            ? Color.FromArgb(255, 43, 43, 43)
            : Color.FromArgb(255, 236, 236, 236));
        var active = new SolidColorBrush(dark
            ? Color.FromArgb(255, 68, 42, 44)
            : Color.FromArgb(255, 248, 231, 232));
        var label = new SolidColorBrush(dark ? Colors.LightSkyBlue : Color.FromArgb(255, 0, 101, 184));
        var connected = new SolidColorBrush(dark ? Colors.LightGreen : Colors.DarkGreen);
        var activeLabel = new SolidColorBrush(dark
            ? Color.FromArgb(255, 247, 154, 149)
            : Color.FromArgb(255, 212, 128, 123));
        gutterWidth = Math.Clamp(ladder.LeftMargin, 0, width);
        double unit = height / (1 + ladder.Regions.Sum(region => Math.Max(1, (double)region.UnitHeight)));
        double top = unit / 2;

        foreach (Region region in ladder.Regions)
        {
            double rowHeight = unit * Math.Max(1, (double)region.UnitHeight);
            rows.Add((region, top, top + rowHeight));
            bool isActive = selection is null && connections is null && ReferenceEquals(region, ladder.ActiveRegion);
            bool isSelected = selectedRegions?.Contains(region) == true;
            if (isActive || isSelected)
            {
                AddAt(surface, new Rectangle { Width = width, Height = rowHeight, Fill = active, IsHitTestVisible = false }, 0, top);
            }

            foreach (Mark mark in region.Marks)
            {
                Segment visible = mark.Segment.Normalized();
                var proximal = visible.Proximal;
                var distal = visible.Distal;
                bool attached = selection is null && connections is null && ReferenceEquals(mark, ladder.AttachedMark);
                bool selected = selection?.Contains(mark) == true;
                bool connecting = connections?.Contains(mark) == true;
                var stroke = connecting ? connected : attached || selected ? label : ink;
                Line shape = AddLine(surface, proximal.X, top + proximal.Y * rowHeight,
                    distal.X, top + distal.Y * rowHeight, stroke);
                shape.StrokeThickness = selected || connecting ? 2.5 : 1;
                marks.Add((shape, region, mark, top, top + rowHeight));
                if (mark.BlockSite is Mark.Endpoint.Proximal or Mark.Endpoint.Distal)
                {
                    var block = AddLine(surface, 0, 0, BlockWidth, 0, stroke);
                    block.StrokeThickness = shape.StrokeThickness;
                    Canvas.SetTop(block, top + BlockPoint(mark).Y * rowHeight);
                    blocks.Add((block, mark, top, rowHeight));
                }
                if (attached)
                {
                    var position = mark.GetAnchorPosition();
                    var dot = new Ellipse { Width = AnchorDiameter, Height = AnchorDiameter, Fill = label, IsHitTestVisible = false };
                    AddAt(surface, dot, position.X, top + position.Y * rowHeight - AnchorDiameter / 2);
                    anchor = (dot, mark, region, top, rowHeight);
                }

                if (calibration.IsCalibrated)
                {
                    var text = new TextBlock
                    {
                        FontSize = 15,
                        FontWeight = Microsoft.UI.Text.FontWeights.Medium,
                        LineHeight = MeasurementLineHeight,
                        LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
                        Foreground = ink,
                        IsHitTestVisible = false
                    };
                    surface.Children.Add(text);
                    UpdateConductionLabel(text, mark, top, rowHeight);
                    conductionLabels.Add((text, mark, top, rowHeight));
                }
            }

            // Paint the fixed gutter over any marks that extend behind it.
            var regionLabel = new Border
            {
                IsDoubleTapEnabled = false,
                Width = gutterWidth,
                Height = rowHeight,
                Background = gutter,
                Padding = new Thickness(2, 0, 2, 0),
                Child = new TextBlock
                {
                    Text = region.Name,
                    Foreground = isActive ? activeLabel : label,
                    FontWeight = Microsoft.UI.Text.FontWeights.Bold,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    TextAlignment = TextAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
            regionLabel.Tapped += (_, args) =>
            {
                args.Handled = true;
                onLabelTap(region);
            };
            AddAt(surface, regionLabel, 0, top);
            AddLine(surface, 0, top, width, top, ink);
            AddLine(surface, gutterWidth, top, gutterWidth, top + rowHeight, ink);
            top += rowHeight;
        }

        AddLine(surface, 0, top, width, top, ink);
        intervalSurface = surface;
        intervalInk = ink;
        RefreshIntervals();
    }

    private void UpdateConductionLabel(TextBlock text, Mark mark, double top, double height)
    {
        string value = measurementCalibration?.ConductionTime(mark.Segment)?.ToString() ?? string.Empty;
        if (text.Text != value)
        {
            text.Text = value;
        }

        // Use the visible midpoint for positioning, while the value uses the full horizontal span.
        double centerY = top + mark.Segment.Normalized().Midpoint.Y * height;
        Canvas.SetTop(text, centerY - MeasurementLineHeight / 2);
    }

    private static DiagramPoint BlockPoint(Mark mark)
    {
        Segment visible = mark.Segment.Normalized();
        return mark.BlockSite == Mark.Endpoint.Proximal ? visible.Proximal : visible.Distal;
    }

    private static void AddAt(Canvas surface, FrameworkElement element, double x, double y)
    {
        Canvas.SetLeft(element, x);
        Canvas.SetTop(element, y);
        surface.Children.Add(element);
    }

    private static Line AddLine(Canvas surface, double x1, double y1, double x2, double y2, Brush stroke)
    {
        var line = new Line
        {
            X1 = x1,
            Y1 = y1,
            X2 = x2,
            Y2 = y2,
            Stroke = stroke,
            StrokeThickness = 1,
            IsHitTestVisible = false
        };
        surface.Children.Add(line);
        return line;
    }
}
