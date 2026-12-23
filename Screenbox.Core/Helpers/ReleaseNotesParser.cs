#nullable enable

using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Screenbox.Core.Helpers;

/// <summary>A piece of a line with one look. A link is always https.</summary>
public sealed record ReleaseNotesRun(string Text, bool IsBold = false, Uri? Link = null);

/// <summary>One line of the notes. The marker is a list item's bullet or number, or null.</summary>
public sealed record ReleaseNotesBlock(bool IsHeading, string? Marker, IReadOnlyList<ReleaseNotesRun> Runs);

/// <summary>Reads the Markdown the release notes use: headings, flat lists, bold, code and links. Images and HTML are dropped.</summary>
public static partial class ReleaseNotesParser
{
    // shortcut: tables, quotes and nested lists are not laid out, add them when a release uses one.
    public static IReadOnlyList<ReleaseNotesBlock> Parse(string markdown)
    {
        List<ReleaseNotesBlock> blocks = [];
        foreach (string line in CommentRegex().Replace(markdown, string.Empty)
            .Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            Match prefix = PrefixRegex().Match(line);
            List<ReleaseNotesRun> runs = ParseRuns(line[prefix.Length..]);
            if (runs.Count == 0) continue;

            string marker = prefix.Value.TrimEnd();
            bool isHeading = marker.StartsWith('#');
            blocks.Add(new ReleaseNotesBlock(isHeading,
                isHeading || marker.Length == 0 ? null : char.IsDigit(marker[0]) ? marker : "\u2022", runs));
        }

        return blocks;
    }

    private static List<ReleaseNotesRun> ParseRuns(string text)
    {
        List<ReleaseNotesRun> runs = [];
        bool isBold = false;
        int start = 0;
        foreach (Match token in TokenRegex().Matches(text))
        {
            if (token.Index > start) runs.Add(new ReleaseNotesRun(text[start..token.Index], isBold));
            start = token.Index + token.Length;
            if (token.Groups["bold"].Success) isBold = !isBold;
            else if (token.Groups["code"].Success) runs.Add(new ReleaseNotesRun(token.Groups["code"].Value, true));
            else if (token.Groups["text"].Success)
                runs.Add(new ReleaseNotesRun(token.Groups["text"].Value, isBold, ParseLink(token.Groups["url"].Value)));
        }

        if (start < text.Length) runs.Add(new ReleaseNotesRun(text[start..], isBold));
        return runs;
    }

    private static Uri? ParseLink(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) && uri.Scheme == Uri.UriSchemeHttps ? uri : null;

    [GeneratedRegex(@"<!--.*?-->", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex CommentRegex();

    [GeneratedRegex(@"^(?:#{1,6}|[-*+]|[0-9]{1,9}\.)\s+", RegexOptions.CultureInvariant)]
    private static partial Regex PrefixRegex();

    // Code comes first: the notes for 1.2.0 have a lone [ in it. Images and tags match no group, which drops them.
    [GeneratedRegex(@"`(?<code>[^`]+)`|!\[[^\]]*\]\([^)]*\)|\[(?<text>[^\]]+)\]\((?<url>[^)\s]+)\)|(?<bold>\*\*)|</?[A-Za-z][^>]*>", RegexOptions.CultureInvariant)]
    private static partial Regex TokenRegex();
}
