using System;

namespace Screenbox.Core.Helpers;

/// <summary>Asks TMDB for a picture no larger than the page can show. Pure logic with no I/O.</summary>
public static class TmdbPictures
{
    private const string FullSize = "https://image.tmdb.org/t/p/original/";
    private static readonly int[] s_widths = [500, 780, 1280, 1920];

    /// <summary>Gets the address of the smallest copy that is still sharp. A full size one can be 3 MB and take longer to draw than the page.</summary>
    /// <param name="url">The full size picture. Any other address is given back as it is.</param>
    /// <param name="width">The width it is shown at, in the screen's own pixels.</param>
    public static string Fit(string url, double width)
    {
        if (!url.StartsWith(FullSize, StringComparison.Ordinal)) return url;
        int index = Array.FindIndex(s_widths, candidate => candidate >= width);
        return index < 0 ? url : $"https://image.tmdb.org/t/p/w{s_widths[index]}/{url[FullSize.Length..]}";
    }
}
