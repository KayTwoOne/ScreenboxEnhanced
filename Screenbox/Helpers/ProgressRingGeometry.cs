using System;
using Windows.Foundation;
using Windows.UI.Xaml.Media;

namespace Screenbox.Helpers;

/// <summary>
/// Draws progress as a 16 px ring for an icon: a hairline circle with a thicker arc inside it. A navigation item only
/// takes an icon, not a progress ring.
/// </summary>
internal static class ProgressRingGeometry
{
    public static Geometry Create(int percentage)
    {
        // Never quite empty, so it still reads as progress, and never closed, as an arc cannot end where it starts.
        double angle = Math.Clamp(percentage, 4, 99) / 100d * 2 * Math.PI;
        var geometry = new GeometryGroup { FillRule = FillRule.EvenOdd };
        geometry.Children.Add(new EllipseGeometry { Center = new Point(8, 8), RadiusX = 8, RadiusY = 8 });
        geometry.Children.Add(new EllipseGeometry { Center = new Point(8, 8), RadiusX = 7, RadiusY = 7 });

        bool isLarge = angle > Math.PI;
        var arc = new PathFigure { StartPoint = At(7, 0), IsClosed = true };
        arc.Segments.Add(new ArcSegment { Point = At(7, angle), Size = new Size(7, 7), IsLargeArc = isLarge, SweepDirection = SweepDirection.Clockwise });
        arc.Segments.Add(new LineSegment { Point = At(4.5, angle) });
        arc.Segments.Add(new ArcSegment { Point = At(4.5, 0), Size = new Size(4.5, 4.5), IsLargeArc = isLarge, SweepDirection = SweepDirection.Counterclockwise });
        var path = new PathGeometry();
        path.Figures.Add(arc);
        geometry.Children.Add(path);
        return geometry;
    }

    private static Point At(double radius, double angle) => new(8 + radius * Math.Sin(angle), 8 - radius * Math.Cos(angle));
}
