using EPDiagram.Core.Geometry;

namespace EPDiagram.Core.Models;

internal static class SegmentGeometry
{
    public static DiagramPoint ProjectPoint(Segment segment, DiagramPoint point, double scaleX, double scaleY) =>
        PointAt(segment, ProjectionFraction(segment, point, scaleX, scaleY));

    public static double ProjectionFraction(Segment segment, DiagramPoint point, double scaleX = 1, double scaleY = 1)
    {
        double dx = (segment.Distal.X - segment.Proximal.X) * scaleX;
        double dy = (segment.Distal.Y - segment.Proximal.Y) * scaleY;
        double x = (point.X - segment.Proximal.X) * scaleX;
        double y = (point.Y - segment.Proximal.Y) * scaleY;
        double lengthSquared = dx * dx + dy * dy;
        return lengthSquared > 0 ? Math.Clamp((x * dx + y * dy) / lengthSquared, 0, 1) : 0;
    }

    public static DiagramPoint PointAt(Segment segment, double fraction) => new(
        segment.Proximal.X + fraction * (segment.Distal.X - segment.Proximal.X),
        segment.Proximal.Y + fraction * (segment.Distal.Y - segment.Proximal.Y));

    public static double DistanceToPoint(Segment segment, DiagramPoint point)
    {
        double dx = segment.Distal.X - segment.Proximal.X;
        double dy = segment.Distal.Y - segment.Proximal.Y;
        double px = point.X - segment.Proximal.X;
        double py = point.Y - segment.Proximal.Y;
        double lengthSquared = dx * dx + dy * dy;
        if (lengthSquared == 0)
        {
            return px * px + py * py;
        }

        double fraction = Math.Clamp((px * dx + py * dy) / lengthSquared, 0, 1);
        return double.Hypot(px - fraction * dx, py - fraction * dy);
    }

    public static bool Intersect(Segment first, Segment second)
    {
        double ax = first.Distal.X - first.Proximal.X;
        double ay = first.Distal.Y - first.Proximal.Y;
        double bx = second.Distal.X - second.Proximal.X;
        double by = second.Distal.Y - second.Proximal.Y;
        double det = ax * by - ay * bx;
        if (det == 0)
        {
            return false;
        }

        double offsetX = second.Proximal.X - first.Proximal.X;
        double offsetY = second.Proximal.Y - first.Proximal.Y;
        double firstFraction = (offsetX * by - offsetY * bx) / det;
        double secondFraction = (offsetX * ay - offsetY * ax) / det;
        return firstFraction is >= 0 and <= 1 && secondFraction is >= 0 and <= 1;
    }

    public static bool AreParallel(Segment first, Segment second)
    {
        double firstDx = first.Distal.X - first.Proximal.X;
        double secondDx = second.Distal.X - second.Proximal.X;
        if (firstDx == 0 || secondDx == 0)
        {
            return firstDx == secondDx;
        }

        double firstSlope = (first.Distal.Y - first.Proximal.Y) / firstDx;
        double secondSlope = (second.Distal.Y - second.Proximal.Y) / secondDx;
        return Math.Abs(firstSlope - secondSlope) < 0.00001;
    }
}
