using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Screenbox.Core.Helpers;

/// <summary>A chapter's name and where it sits.</summary>
public readonly record struct ChapterSpan(string Title, TimeSpan Start, TimeSpan Duration);

/// <summary>
/// Decides when Skip opening shows: only inside a chapter named as an opening, and only for its first half, since
/// someone still there halfway through is probably watching it.
/// </summary>
public static partial class OpeningChapter
{
    [GeneratedRegex(@"^(?:opening(?:\s+(?:credits|theme))?|op\s*[1-9]?|intro)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex OpeningTitleRegex();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex WhitespaceRegex();

    /// <summary>True for Opening, OP, OP1 to OP9, Intro, Opening credits and Opening theme, in any capitals.</summary>
    public static bool IsOpening(string? title) =>
        title is not null && OpeningTitleRegex().IsMatch(WhitespaceRegex().Replace(title.Trim(), " "));

    /// <summary>Whether the button shows at this position, and where it jumps to: the end of the opening.</summary>
    public static (bool Visible, TimeSpan SkipTo) Evaluate(IReadOnlyList<ChapterSpan> chapters, TimeSpan position)
    {
        foreach (ChapterSpan chapter in chapters)
        {
            if (chapter.Duration <= TimeSpan.Zero || position < chapter.Start || position >= chapter.Start + chapter.Duration) continue;
            if (!IsOpening(chapter.Title)) return (false, TimeSpan.Zero);

            return (position < chapter.Start + chapter.Duration / 2, chapter.Start + chapter.Duration);
        }

        return (false, TimeSpan.Zero);
    }
}
