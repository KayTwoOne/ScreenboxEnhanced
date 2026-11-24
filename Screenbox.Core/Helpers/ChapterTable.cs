using System;
using System.Collections.Generic;
using System.Linq;

namespace Screenbox.Core.Helpers;

/// <summary>
/// Makes the chapter table a file brings safe to show. Files can carry any table at all: chapters out of order,
/// overlapping, or starting long after the media ends. LibVLC gives the last chapter the length minus its start,
/// so a chapter past the end comes out with a negative length, which crashed the chapter bar.
/// </summary>
public static class ChapterTable
{
    /// <summary>A chapter as LibVLC reports it, with its position in LibVLC's own list.</summary>
    public readonly record struct Chapter(int Index, long StartMs, long DurationMs, string Title);

    /// <summary>
    /// Sorts the chapters by start, drops any that start before zero or at or past the media's length, ends each one
    /// where the next begins or at the length, whichever is first, and drops any left with no length.
    /// </summary>
    /// <param name="chapters">The chapters in LibVLC's order.</param>
    /// <param name="lengthMs">The media's length, or zero or less when it is not known, which leaves ends unclamped.</param>
    public static List<Chapter> Normalise(IEnumerable<Chapter> chapters, long lengthMs)
    {
        List<Chapter> sorted = chapters
            .Where(c => c.StartMs >= 0 && (lengthMs <= 0 || c.StartMs < lengthMs))
            .OrderBy(c => c.StartMs)
            .ToList();

        List<Chapter> result = new(sorted.Count);
        for (int i = 0; i < sorted.Count; i++)
        {
            Chapter chapter = sorted[i];
            // Durations come from the file and may be anything, so the sum must not overflow.
            long end = chapter.DurationMs > long.MaxValue - chapter.StartMs ? long.MaxValue : chapter.StartMs + chapter.DurationMs;
            if (i + 1 < sorted.Count) end = Math.Min(end, sorted[i + 1].StartMs);
            if (lengthMs > 0) end = Math.Min(end, lengthMs);

            long duration = end - chapter.StartMs;
            if (duration > 0) result.Add(chapter with { DurationMs = duration });
        }

        return result;
    }
}
