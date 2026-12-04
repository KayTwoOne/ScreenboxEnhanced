using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Screenbox.Core.Models;

namespace Screenbox.Core.Helpers;

/// <summary>Audio or subtitles.</summary>
public enum TrackKind
{
    Audio,
    Subtitle
}

/// <summary>How well a track matched a show's default.</summary>
public enum TrackMatchQuality
{
    /// <summary>No track in the default's language.</summary>
    None,

    /// <summary>The same language with the nearest name: another release of the same show.</summary>
    Close,

    /// <summary>The same name and language.</summary>
    Exact
}

/// <summary>A track as the file gives it.</summary>
public readonly record struct TrackInfo(string Label, string Language, string LanguageTag);

/// <summary>
/// Chooses the track a show's default points at. Seasons often come from different releases with different track
/// names, so a default is matched by name first and then by language, and only fails when the language is missing.
/// </summary>
public static partial class TrackDefaults
{
    // Words that mark a track nobody wants by accident: signs only, songs only, forced, or a commentary.
    private static readonly HashSet<string> SpecialWords = new((string[])["signs", "songs", "forced", "commentary"], StringComparer.Ordinal);

    [GeneratedRegex(@"\[[^\]]*\]", RegexOptions.CultureInvariant)]
    private static partial Regex ReleaseTagRegex();

    // A trailing season, part or cour, so "Show S3" and "Show Season 2 Part 2" are both "Show".
    [GeneratedRegex(@"(?:^|[\s:\-\u2013_.]+)(?:season\s*\d+|\d+(?:st|nd|rd|th)\s+season|s\d{1,2}(?:\s*-\s*s?\d{1,2})?|part\s*\d+|cour\s*\d+)\s*$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TrailingSeasonRegex();

    /// <summary>A show's name reduced to lower-case letters and digits, without release tags or a trailing season.</summary>
    public static string NameKey(string folderName) =>
        new(CleanShowName(folderName).Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

    /// <summary>A show's folder name without release tags or a trailing season, as the menu shows it: "Show S3" is "Show".</summary>
    public static string CleanShowName(string folderName)
    {
        string name = ReleaseTagRegex().Replace(folderName, " ").Trim();
        string previous;
        do
        {
            previous = name;
            name = TrailingSeasonRegex().Replace(name, string.Empty).Trim();
        } while (name.Length > 0 && name != previous);

        return string.Join(' ', name.Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary>
    /// The default that applies to a show's episode: the nearest of its folders that has one, then a folder elsewhere
    /// titled as the same show.
    /// </summary>
    public static (ShowTrackDefaultsDto Row, TrackPreference Preference)? Find(ShowLocation show, IReadOnlyList<ShowTrackDefaultsDto> all, TrackKind kind)
    {
        foreach (string path in show.Paths)
        {
            foreach (ShowTrackDefaultsDto row in all)
            {
                if (string.Equals(row.ShowPath, path, StringComparison.OrdinalIgnoreCase) && Pick(row, kind) is { } preference)
                {
                    return (row, preference);
                }
            }
        }

        string key = NameKey(show.ShowName);
        if (key.Length == 0) return null;
        foreach (ShowTrackDefaultsDto row in all)
        {
            if (Pick(row, kind) is { } preference && NameKey(row.ShowName) == key) return (row, preference);
        }

        return null;
    }

    /// <summary>The track that best matches a default, or -1 with <see cref="TrackMatchQuality.None"/>.</summary>
    public static (int Index, TrackMatchQuality Quality) Match(IReadOnlyList<TrackInfo> tracks, TrackPreference preference)
    {
        if (preference.IsOff) return (-1, TrackMatchQuality.Exact);

        for (int i = 0; i < tracks.Count; i++)
        {
            if (string.Equals(tracks[i].Label, preference.Label, StringComparison.OrdinalIgnoreCase) &&
                (SameLanguage(tracks[i], preference) || (!HasLanguage(tracks[i].Language, tracks[i].LanguageTag) &&
                                                         !HasLanguage(preference.Language, preference.LanguageTag))))
            {
                return (i, TrackMatchQuality.Exact);
            }
        }

        HashSet<string> wanted = Words(preference.Label, preference.Language);
        bool wantSpecial = wanted.Overlaps(SpecialWords);
        int best = -1;
        int bestScore = int.MinValue;
        for (int i = 0; i < tracks.Count; i++)
        {
            if (!SameLanguage(tracks[i], preference)) continue;

            HashSet<string> words = Words(tracks[i].Label, tracks[i].Language);
            int score = words.Count(wanted.Contains) * 2 - (words.Overlaps(SpecialWords) != wantSpecial ? 10 : 0);
            if (score > bestScore)
            {
                best = i;
                bestScore = score;
            }
        }

        return best >= 0 ? (best, TrackMatchQuality.Close) : (-1, TrackMatchQuality.None);
    }

    private static TrackPreference? Pick(ShowTrackDefaultsDto row, TrackKind kind) => kind == TrackKind.Audio ? row.Audio : row.Subtitle;

    private static bool HasLanguage(string language, string tag) => language.Length > 0 || tag.Length > 0;

    private static bool SameLanguage(TrackInfo track, TrackPreference preference)
    {
        if (track.LanguageTag.Length > 0 && preference.LanguageTag.Length > 0)
        {
            return string.Equals(PrimaryTag(track.LanguageTag), PrimaryTag(preference.LanguageTag), StringComparison.OrdinalIgnoreCase);
        }

        return track.Language.Length > 0 && string.Equals(track.Language, preference.Language, StringComparison.CurrentCultureIgnoreCase);
    }

    private static string PrimaryTag(string tag)
    {
        int dash = tag.IndexOf('-');
        return dash < 0 ? tag : tag[..dash];
    }

    // The label's words, without the language's own name, which every track in that language shares.
    private static HashSet<string> Words(string label, string language)
    {
        HashSet<string> languageWords = Split(language).ToHashSet(StringComparer.Ordinal);
        return Split(label).Where(word => !languageWords.Contains(word)).ToHashSet(StringComparer.Ordinal);
    }

    private static IEnumerable<string> Split(string text) =>
        Regex.Split(text.ToLowerInvariant(), @"[^\p{L}\p{N}]+").Where(word => word.Length > 0);
}
