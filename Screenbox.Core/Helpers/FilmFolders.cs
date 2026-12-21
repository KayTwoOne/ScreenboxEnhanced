using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Screenbox.Core.Helpers;

/// <summary>One thing an online scan looks up.</summary>
/// <param name="Path">The folder, or the file of a film that shares its folder.</param>
/// <param name="Name">The name to search for: the folder's, or the file's without its extension.</param>
/// <param name="IsFilm">Whether it is a film rather than a series.</param>
public sealed record MetadataTarget(string Path, string Name, bool IsFilm);

/// <summary>Tells a folder that is one film from a folder that holds several. Pure logic with no I/O.</summary>
public static partial class FilmFolders
{
    // Folders that say what is inside rather than which film or series it is.
    private static readonly HashSet<string> GenericNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "movie", "movies", "film", "films", "video", "videos",
        "tv", "tv show", "tv shows", "tv series", "shows", "series", "anime", "downloads"
    };

    // Two discs of one film, or the sample a release comes with, are not two films.
    [GeneratedRegex(@"[\s\-.]*\b(?:(?:cd|disc|disk)\s*\d{1,2}|sample)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PartSuffixRegex();

    /// <summary>Whether a folder is named for its kind, such as "Movies", so its name is no title.</summary>
    public static bool IsGenericName(string folderName) => GenericNames.Contains(folderName.Trim());

    /// <summary>The folders that directly hold two or more different films, which each keep their own names.</summary>
    /// <param name="filmPaths">Every film's full path.</param>
    public static IReadOnlySet<string> FindShared(IEnumerable<string> filmPaths) =>
        ByFolder(filmPaths).Where(folder => HoldsSeveral(folder.Value)).Select(folder => folder.Key)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Chooses what a scan looks up: every known folder that can be one title, the folder of each film that has one to
    /// itself, and the file of each film that does not.
    /// </summary>
    /// <param name="knownPaths">The paths metadata is already kept for.</param>
    /// <param name="filmPaths">Every film in the library.</param>
    /// <param name="episodePaths">Every numbered episode in the library.</param>
    /// <param name="libraryRoots">The library's own folders.</param>
    public static IReadOnlyList<MetadataTarget> ChooseTargets(
        IEnumerable<string> knownPaths, IEnumerable<string> filmPaths, IEnumerable<string> episodePaths, IReadOnlySet<string> libraryRoots)
    {
        Dictionary<string, List<string>> films = ByFolder(filmPaths);
        HashSet<string> seriesFolders = new(StringComparer.OrdinalIgnoreCase);
        HashSet<string> episodeFolders = new(StringComparer.OrdinalIgnoreCase);
        foreach (string episode in episodePaths)
        {
            // "Season 1" is not a title, and "Lantern Hours Season 1" has the title of the folder it is in, so the series is above.
            string series = string.Empty;
            for (string? folder = Path.GetDirectoryName(episode); !string.IsNullOrEmpty(folder) && !libraryRoots.Contains(folder); folder = Path.GetDirectoryName(folder))
            {
                string title = SeriesNameNormalizer.ToQuery(Path.GetFileName(folder)).Title;
                if (title.Length == 0) continue;
                if (series.Length > 0 && !string.Equals(title, series, StringComparison.OrdinalIgnoreCase)) break;
                series = title;
                episodeFolders.Add(folder);
            }

            for (string? folder = Path.GetDirectoryName(episode); folder is not null && seriesFolders.Add(folder);)
            {
                folder = Path.GetDirectoryName(folder);
            }
        }

        // Looked up even if they have never been opened, so the page has their posters the first time.
        IEnumerable<string> folders = knownPaths
            .Where(path => !IsVideoFile(path))
            .Select(path => path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))
            .Concat(episodeFolders)
            .Concat(films.Keys.Where(folder => !libraryRoots.Contains(folder) && !HoldsSeveral(films[folder])))
            .Distinct(StringComparer.OrdinalIgnoreCase);

        List<MetadataTarget> targets = [];
        foreach (string folder in folders)
        {
            string name = Path.GetFileName(folder);
            if (IsGenericName(name)) continue;

            bool isSeries = seriesFolders.Contains(folder);
            films.TryGetValue(folder, out List<string>? inside);

            // "Kestrel Road" with the film and its making-of inside is still that film's folder. "Collection" is nobody's.
            string title = SeriesNameNormalizer.ToQuery(name).Title;
            if (!isSeries && inside is not null && HoldsSeveral(inside)
                && !inside.Any(film => string.Equals(FilmKey(film).Title, title, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            targets.Add(new MetadataTarget(folder, name, !isSeries && inside is not null));
        }

        foreach ((string folder, List<string> inside) in films)
        {
            if (!libraryRoots.Contains(folder) && !IsGenericName(Path.GetFileName(folder)) && !HoldsSeveral(inside)) continue;
            targets.AddRange(inside.Select(film => new MetadataTarget(film, Path.GetFileNameWithoutExtension(film), true)));
        }

        return targets;
    }

    private static Dictionary<string, List<string>> ByFolder(IEnumerable<string> paths)
    {
        Dictionary<string, List<string>> folders = new(StringComparer.OrdinalIgnoreCase);
        foreach (string path in paths)
        {
            if (Path.GetDirectoryName(path) is not { Length: > 0 } folder) continue;
            if (!folders.TryGetValue(folder, out List<string>? inside)) folders[folder] = inside = [];
            inside.Add(path);
        }

        return folders;
    }

    private static bool HoldsSeveral(List<string> films) =>
        films.Count > 1 && films.Select(FilmKey).Where(key => key.Title.Length > 0).Distinct().Skip(1).Any();

    // The year is part of it, so a film and its remake are two films. Two copies of one film are not.
    private static (string Title, int? Year) FilmKey(string path)
    {
        string fileName = Path.GetFileName(path);
        string title = PartSuffixRegex().Replace(EpisodeInfoParser.CleanTitle(fileName), string.Empty);
        return (title.ToLowerInvariant(), EpisodeInfoParser.ParseReleaseYear(fileName));
    }

    private static bool IsVideoFile(string path) =>
        FilesHelpers.IsSupportedVideo(Path.GetExtension(path));
}
