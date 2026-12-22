using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Screenbox.Core.Models;

namespace Screenbox.Core.Helpers;

/// <summary>What the Home hero shows.</summary>
/// <typeparam name="T">The type of item being chosen between.</typeparam>
/// <param name="Item">The item.</param>
/// <param name="IsInProgress">True when the user is part way through it, so the hero offers Resume rather than Play.</param>
public readonly record struct HomeHeroChoice<T>(T Item, bool IsInProgress);

/// <summary>
/// The decisions behind the Home hero: which item it shows and what it calls that item. Pure logic with no I/O, so
/// the rules can be verified without a UWP host.
/// </summary>
public static class HomeHeroChooser
{
    /// <summary>
    /// Chooses what the hero shows: what the user was last watching, else the first recent item, else nothing.
    /// </summary>
    /// <typeparam name="T">The type of item being chosen between.</typeparam>
    /// <param name="inProgress">Partly watched items, most recently played first.</param>
    /// <param name="recent">Recent items, newest first.</param>
    /// <returns>The choice, or null when both lists are empty and the page should show its welcome screen.</returns>
    public static HomeHeroChoice<T>? Choose<T>(IReadOnlyList<T> inProgress, IReadOnlyList<T> recent)
    {
        if (inProgress.Count > 0)
        {
            return new HomeHeroChoice<T>(inProgress[0], true);
        }

        return recent.Count > 0 ? new HomeHeroChoice<T>(recent[0], false) : null;
    }

    /// <summary>
    /// Formats a parsed episode as the hero's figure, such as "S2 E14". The season is left out when the file name
    /// does not carry one, and the whole figure when no episode number was found.
    /// </summary>
    /// <param name="episode">The parsed file name.</param>
    /// <returns>The figure, or an empty string when there is nothing to show.</returns>
    public static string FormatEpisodeFigure(EpisodeInfo episode)
    {
        if (episode.Episode is not { } number)
        {
            return string.Empty;
        }

        string figure = "E" + number.ToString("00", CultureInfo.InvariantCulture);
        return episode.Season is { } season
            ? "S" + season.ToString(CultureInfo.InvariantCulture) + " " + figure
            : figure;
    }

    /// <summary>
    /// True when a folder is only part of a series, such as "Season 2" or "Extras", so the series is its parent.
    /// </summary>
    /// <param name="folderName">The folder's name.</param>
    public static bool IsSeasonOrSpecialsFolder(string? folderName) =>
        !string.IsNullOrWhiteSpace(folderName) && SeriesNameNormalizer.Normalize(folderName).Length == 0;

    /// <summary>
    /// True when a folder is a part of a show with a name of its own and no season number, such as "Show: The Long Winter".
    /// The show's logo would name the wrong thing there, as on the folder's own page.
    /// </summary>
    /// <param name="folderName">The folder's name.</param>
    /// <param name="showName">The show its files are named for, or null.</param>
    public static bool IsNamedPart(string? folderName, string? showName) =>
        !string.IsNullOrEmpty(folderName) && !string.IsNullOrEmpty(showName) && !IsSeasonOrSpecialsFolder(folderName)
        && MediaNames.SeasonOf(folderName) is null && TrackDefaults.NameKey(SeriesNameNormalizer.ToQuery(folderName).Title) != TrackDefaults.NameKey(showName);

    /// <summary>
    /// Chooses the hero's title. A custom title is the user's own word for the folder, so it always wins. A folder's
    /// name only counts when the file parsed as an episode: a film sitting in a folder of unrelated files must not be
    /// called "Downloads". Everything else falls back to the file's title.
    /// </summary>
    /// <param name="customTitle">The series folder's custom title, if it has one.</param>
    /// <param name="seriesFolderName">The series folder's name, or null when the file has no such folder.</param>
    /// <param name="episode">The parsed file name.</param>
    /// <param name="mediaName">The item's display name, which is its file name unless its metadata has a title.</param>
    /// <param name="fileName">The item's file name.</param>
    /// <returns>The title to show.</returns>
    public static string ChooseTitle(
        string? customTitle, string? seriesFolderName, EpisodeInfo episode, string mediaName, string fileName)
    {
        if (!string.IsNullOrWhiteSpace(customTitle))
        {
            return customTitle;
        }

        if (episode.Episode is not null && !string.IsNullOrWhiteSpace(seriesFolderName))
        {
            return seriesFolderName;
        }

        // Only a real file name has an extension to drop: a metadata title can contain a dot of its own.
        return mediaName == fileName ? Path.GetFileNameWithoutExtension(fileName) : mediaName;
    }
}
