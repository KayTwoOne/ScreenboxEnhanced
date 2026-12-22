using System;

namespace Screenbox.Core.Helpers;

/// <summary>Where a sideways shelf of equal tiles goes when one of its arrows is pressed.</summary>
public static class ShelfPaging
{
    // Layout rounds tiles to whole pixels, which can leave a shelf a fraction short of a tile's edge.
    private const double Tolerance = 1;

    /// <summary>
    /// Gets the offset that moves the shelf on by the tiles in view. Going forward, the first tile that was not whole
    /// comes to the start; going back, the last such tile comes to the end. It always moves by a tile or more.
    /// </summary>
    /// <param name="offset">How far along the shelf is.</param>
    /// <param name="step">A tile's width with the gap after it.</param>
    /// <param name="room">The width that shows tiles, from where the first one starts at rest, plus one gap.</param>
    /// <param name="isForward">Whether the arrow goes towards the end.</param>
    public static double GetTarget(double offset, double step, double room, bool isForward)
    {
        if (step <= 0) return offset;

        double target;
        if (isForward)
        {
            double firstPartlyShown = Math.Floor((offset + room + Tolerance) / step);
            target = Math.Max(firstPartlyShown, Math.Floor((offset + Tolerance) / step) + 1);
        }
        else
        {
            double firstWhole = Math.Ceiling((offset - Tolerance) / step);
            target = firstWhole - Math.Max(1, Math.Floor((room + Tolerance) / step));
        }

        return Math.Max(0, target * step);
    }
}
