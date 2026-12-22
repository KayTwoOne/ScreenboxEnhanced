using System;

namespace Screenbox.Core.Helpers;

/// <summary>Tells whether a logo can be read on the page. Pure logic with no I/O.</summary>
public static class LogoContrast
{
    // A dark logo with a pale outline is readable, so not all of it has to stand out.
    private const double NeededShare = 0.3;
    private const double NeededContrast = 3;

    /// <summary>Whether enough of a picture stands out against a plain colour.</summary>
    /// <param name="bgra">The picture, four bytes a pixel, with straight alpha.</param>
    /// <param name="r">The red of the colour behind it.</param>
    /// <param name="g">The green of the colour behind it.</param>
    /// <param name="b">The blue of the colour behind it.</param>
    public static bool IsReadable(ReadOnlySpan<byte> bgra, byte r, byte g, byte b)
    {
        double page = Luminance(r, g, b);
        int solid = 0;
        int clear = 0;
        for (int i = 0; i + 3 < bgra.Length; i += 4)
        {
            if (bgra[i + 3] < 128) continue;
            solid++;
            double pixel = Luminance(bgra[i + 2], bgra[i + 1], bgra[i]);
            if ((Math.Max(pixel, page) + 0.05) / (Math.Min(pixel, page) + 0.05) >= NeededContrast) clear++;
        }

        return solid > 0 && clear >= solid * NeededShare;
    }

    private static double Luminance(byte r, byte g, byte b) => 0.2126 * Linear(r) + 0.7152 * Linear(g) + 0.0722 * Linear(b);

    private static double Linear(byte channel)
    {
        double value = channel / 255.0;
        return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
    }
}
