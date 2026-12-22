using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Screenbox.Core.Helpers;

/// <summary>One entry of a source that lists every season on its own.</summary>
/// <param name="Id">The entry's id.</param>
/// <param name="Titles">Its titles, in any language.</param>
/// <param name="Started">When it started, as year * 10000 + month * 100 + day, or null when unknown.</param>
public sealed record SeasonEntry(int Id, IReadOnlyList<string> Titles, int? Started);

/// <summary>Tells which entry is which season. Pure logic with no I/O.</summary>
public static partial class SeasonChain
{
    [GeneratedRegex(@"\bSeason\s+(\d{1,2})\b|\b(\d{1,2})(?:st|nd|rd|th)\s+Season\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NumberRegex();

    // "Kestrel Road II" and "Kestrel Road 2". One digit, or a show named for a number would count as its season.
    [GeneratedRegex(@"\s(?:([2-9])|(II|III|IV|V|VI))$", RegexOptions.CultureInvariant)]
    private static partial Regex TrailingNumberRegex();

    [GeneratedRegex(@"\b(?:Part|Cour)\s*(?:[2-9]|II|III)\b|\b(?:2nd|3rd|4th)\s+(?:Part|Cour)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LaterPartRegex();

    /// <summary>
    /// Finds a season among a show's entries. A number in the title wins. A "Part 2" belongs to the season before it, and
    /// anything else is one more than the last. Null when no entry is that season.
    /// </summary>
    public static SeasonEntry? Find(IEnumerable<SeasonEntry> entries, int season)
    {
        int number = 0;
        foreach (SeasonEntry entry in entries.OrderBy(entry => entry.Started ?? int.MaxValue).ThenBy(entry => entry.Id))
        {
            number = GetNumber(entry) ?? (number > 0 && entry.Titles.Any(LaterPartRegex().IsMatch) ? number : number + 1);
            if (number == season) return entry;
        }

        return null;
    }

    /// <summary>
    /// Finds a season counted from a chosen entry. A show that starts its numbers again, as "Kestrel Road: Dusk" and
    /// "Kestrel Road: Dusk 2" do after "Kestrel Road", has a second season of its own. Otherwise the whole show is counted.
    /// </summary>
    public static SeasonEntry? FindFrom(IReadOnlyList<SeasonEntry> entries, int id, int season)
    {
        if (entries.FirstOrDefault(entry => entry.Id == id) is { } chosen)
        {
            if (GetNumber(chosen) == season) return chosen;
            // Its first season has no number, so its second shows that it starts again.
            string suffix = string.Create(CultureInfo.InvariantCulture, $" {Math.Max(season, 2)}");
            if (entries.FirstOrDefault(entry => chosen.Titles.Any(title => entry.Titles.Contains(title + suffix, StringComparer.OrdinalIgnoreCase))) is { } next) return season == 1 ? chosen : next;
        }

        return Find(entries, season);
    }

    private static int? GetNumber(SeasonEntry entry)
    {
        foreach (string title in entry.Titles)
        {
            if (NumberRegex().Match(title) is { Success: true } named)
            {
                return int.Parse(named.Groups[1].Success ? named.Groups[1].Value : named.Groups[2].Value, CultureInfo.InvariantCulture);
            }
        }

        foreach (string title in entry.Titles)
        {
            // The 2 of "Part 2" is not a season.
            if (LaterPartRegex().IsMatch(title) || TrailingNumberRegex().Match(title) is not { Success: true } trailing) continue;
            return trailing.Groups[1].Success
                ? int.Parse(trailing.Groups[1].Value, CultureInfo.InvariantCulture)
                : trailing.Groups[2].Value switch { "II" => 2, "III" => 3, "IV" => 4, "V" => 5, _ => 6 };
        }

        return null;
    }
}
