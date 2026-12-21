using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Screenbox.Core.Enums;

namespace Screenbox.Core.Helpers;

/// <summary>A genre on the home page.</summary>
/// <param name="Genre">The genre.</param>
/// <param name="Titles">How many titles of the Videos library have it.</param>
/// <param name="Posters">Up to three of their posters, as file names in the local Artwork folder.</param>
public sealed record GenreCard(MediaGenre Genre, int Titles, IReadOnlyList<string> Posters);

/// <summary>Reads each source's genres as one list, and counts them over the library. Pure logic with no I/O.</summary>
public static class MediaGenres
{
    private const int CardPosters = 3;
    private const int MinGenres = 3;
    private const int MinTitles = 2;

    // TMDB joins some of its TV genres into one. Its "TV Movie" (10770) says nothing about what a film is like.
    private static readonly Dictionary<int, MediaGenre[]> TmdbIds = new()
    {
        [12] = [MediaGenre.Adventure],
        [14] = [MediaGenre.Fantasy],
        [16] = [MediaGenre.Animation],
        [18] = [MediaGenre.Drama],
        [27] = [MediaGenre.Horror],
        [28] = [MediaGenre.Action],
        [35] = [MediaGenre.Comedy],
        [36] = [MediaGenre.History],
        [37] = [MediaGenre.Western],
        [53] = [MediaGenre.Thriller],
        [80] = [MediaGenre.Crime],
        [99] = [MediaGenre.Documentary],
        [878] = [MediaGenre.ScienceFiction],
        [9648] = [MediaGenre.Mystery],
        [10402] = [MediaGenre.Music],
        [10749] = [MediaGenre.Romance],
        [10751] = [MediaGenre.Family],
        [10752] = [MediaGenre.War],
        [10759] = [MediaGenre.Action, MediaGenre.Adventure],
        [10762] = [MediaGenre.Kids],
        [10763] = [MediaGenre.News],
        [10764] = [MediaGenre.Reality],
        [10765] = [MediaGenre.ScienceFiction, MediaGenre.Fantasy],
        [10766] = [MediaGenre.Soap],
        [10767] = [MediaGenre.TalkShow],
        [10768] = [MediaGenre.War],
    };

    // AniList's and Jikan's names. One that is not here is left out rather than guessed at.
    private static readonly Dictionary<string, MediaGenre> Names = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Action"] = MediaGenre.Action,
        ["Adventure"] = MediaGenre.Adventure,
        ["Comedy"] = MediaGenre.Comedy,
        ["Drama"] = MediaGenre.Drama,
        ["Fantasy"] = MediaGenre.Fantasy,
        ["Horror"] = MediaGenre.Horror,
        ["Mahou Shoujo"] = MediaGenre.MagicalGirl,
        ["Mecha"] = MediaGenre.Mecha,
        ["Music"] = MediaGenre.Music,
        ["Mystery"] = MediaGenre.Mystery,
        ["Psychological"] = MediaGenre.Psychological,
        ["Romance"] = MediaGenre.Romance,
        ["Sci-Fi"] = MediaGenre.ScienceFiction,
        ["Slice of Life"] = MediaGenre.SliceOfLife,
        ["Sports"] = MediaGenre.Sports,
        ["Supernatural"] = MediaGenre.Supernatural,
        ["Suspense"] = MediaGenre.Thriller,
        ["Thriller"] = MediaGenre.Thriller,
    };

    /// <summary>Reads the genres TMDB gives by number.</summary>
    public static IReadOnlyList<MediaGenre> FromTmdb(IEnumerable<int>? ids) =>
        (ids ?? []).SelectMany(id => TmdbIds.GetValueOrDefault(id, [])).Distinct().ToList();

    /// <summary>Reads the genres AniList and Jikan give by name.</summary>
    public static IReadOnlyList<MediaGenre> FromNames(IEnumerable<string?>? names) =>
        (names ?? []).Where(name => name is not null && Names.ContainsKey(name)).Select(name => Names[name!]).Distinct().ToList();

    /// <summary>
    /// Gives each title of the library its genres. A title with a match of its own has that match's. One without, such as
    /// a folder of films, has those of everything matched inside it. A title with neither is left out.
    /// </summary>
    /// <param name="titles">The folders and files the library's first page lists.</param>
    /// <param name="matches">The genres of every matched path, however deep.</param>
    public static Dictionary<string, IReadOnlyCollection<MediaGenre>> ForTitles(
        IEnumerable<string> titles, IReadOnlyDictionary<string, IReadOnlyList<MediaGenre>> matches)
    {
        var known = new HashSet<string>(titles, StringComparer.OrdinalIgnoreCase);
        var found = new Dictionary<string, IReadOnlyCollection<MediaGenre>>(StringComparer.OrdinalIgnoreCase);
        foreach ((string path, IReadOnlyList<MediaGenre> genres) in matches)
        {
            string? title = path;
            while (!string.IsNullOrEmpty(title) && !known.Contains(title)) title = Path.GetDirectoryName(title);
            if (string.IsNullOrEmpty(title) || matches.ContainsKey(title)) continue;
            if (!found.TryGetValue(title, out IReadOnlyCollection<MediaGenre>? inside)) found[title] = inside = new HashSet<MediaGenre>();
            ((HashSet<MediaGenre>)inside).UnionWith(genres);
        }

        foreach (string title in known)
        {
            if (matches.TryGetValue(title, out IReadOnlyList<MediaGenre>? own)) found[title] = own;
        }

        return found;
    }

    /// <summary>What the library's first page lists: whatever each video is in directly beneath one of the library's folders.</summary>
    public static IReadOnlyCollection<string> FindTitles(IEnumerable<string> videoPaths, IReadOnlySet<string> libraryRoots)
    {
        var titles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string video in videoPaths)
        {
            string? title = video;
            while (!string.IsNullOrEmpty(title))
            {
                string? parent = Path.GetDirectoryName(title);
                if (parent is not null && libraryRoots.Contains(parent))
                {
                    titles.Add(title);
                    break;
                }

                title = parent;
            }
        }

        return titles;
    }

    /// <summary>
    /// The home page's genres, the most common first. None at all until three genres have two titles each, as a shorter
    /// row says little about a library.
    /// </summary>
    /// <param name="titles">Each title's genres, from <see cref="ForTitles"/>.</param>
    /// <param name="posters">The poster file of each title that has one.</param>
    public static IReadOnlyList<GenreCard> CreateCards(
        IReadOnlyDictionary<string, IReadOnlyCollection<MediaGenre>> titles, IReadOnlyDictionary<string, string> posters)
    {
        List<GenreCard> cards = titles
            .OrderBy(title => title.Key, StringComparer.OrdinalIgnoreCase)
            .SelectMany(title => title.Value.Select(genre => (Genre: genre, Path: title.Key)))
            .GroupBy(entry => entry.Genre)
            .Select(group => new GenreCard(group.Key, group.Count(),
                group.Where(entry => posters.ContainsKey(entry.Path)).Take(CardPosters).Select(entry => posters[entry.Path]).ToList()))
            .OrderByDescending(card => card.Titles).ThenBy(card => card.Genre)
            .ToList();
        return cards.Count(card => card.Titles >= MinTitles) >= MinGenres ? cards : [];
    }
}
