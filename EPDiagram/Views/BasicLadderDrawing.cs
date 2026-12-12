using EPDiagram.Core.Models;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.UI;

namespace EPDiagram.Views;

internal sealed class BasicLadderDrawing
{
    private readonly List<(Line Shape, Segment Segment)> marks = [];

    public void SetHorizontalViewport(double zoom, double offset)
    {
        foreach (var (shape, segment) in marks)
        {
            double x1 = segment.Proximal.X * zoom - offset;
            double x2 = segment.Distal.X * zoom - offset;
            double left = Math.Min(x1, x2);
            Canvas.SetLeft(shape, left);
            shape.X1 = x1 - left;
            shape.X2 = x2 - left;
        }
    }

    public void Draw(Canvas surface, Ladder ladder, ElementTheme theme)
    {
        marks.Clear();
        surface.Children.Clear();
        double width = surface.ActualWidth;
        double height = surface.ActualHeight;
        if (width <= 0 || height <= 0 || ladder.RegionCount == 0)
        {
            return;
        }

        bool dark = theme == ElementTheme.Dark;
        var ink = new SolidColorBrush(dark ? Colors.Gainsboro : Colors.Black);
        var gutter = new SolidColorBrush(dark ? Color.FromArgb(255, 43, 43, 43) : Colors.WhiteSmoke);
        var active = new SolidColorBrush(dark
            ? Color.FromArgb(255, 68, 42, 44)
            : Color.FromArgb(255, 248, 231, 232));
        var label = new SolidColorBrush(dark ? Colors.LightSkyBlue : Color.FromArgb(255, 0, 101, 184));
        double gutterWidth = Math.Clamp(ladder.LeftMargin, 0, width);
        double unit = height / (1 + ladder.Regions.Sum(region => Math.Max(1, (double)region.UnitHeight)));
        double top = unit / 2;

        foreach (Region region in ladder.Regions)
        {
            double rowHeight = unit * Math.Max(1, (double)region.UnitHeight);
            if (ReferenceEquals(region, ladder.ActiveRegion))
            {
                AddAt(surface, new Rectangle { Width = width, Height = rowHeight, Fill = active }, 0, top);
            }

            foreach (Mark mark in region.Marks)
            {
                var proximal = mark.Segment.Proximal;
                var distal = mark.Segment.Distal;
                Line shape = AddLine(surface, proximal.X, top + proximal.Y * rowHeight,
                    distal.X, top + distal.Y * rowHeight, ink);
                marks.Add((shape, mark.Segment));
            }

            // Paint the fixed gutter over any marks that extend behind it.
            var regionLabel = new Border
            {
                Width = gutterWidth,
                Height = rowHeight,
                Background = gutter,
                Padding = new Thickness(2, 0, 2, 0),
                Child = new TextBlock
                {
                    Text = region.Name,
                    Foreground = label,
                    FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    TextAlignment = TextAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
            AddAt(surface, regionLabel, 0, top);
            AddLine(surface, 0, top, width, top, ink);
            AddLine(surface, gutterWidth, top, gutterWidth, top + rowHeight, ink);
            top += rowHeight;
        }

        AddLine(surface, 0, top, width, top, ink);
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
            StrokeThickness = 1
        };
        surface.Children.Add(line);
        return line;
    }
}
