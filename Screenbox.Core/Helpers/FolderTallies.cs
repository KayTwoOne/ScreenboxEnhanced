using System;
using System.Collections.Generic;
using System.IO;
using Screenbox.Core.Services;
using Screenbox.Core.ViewModels;

namespace Screenbox.Core.Helpers;

/// <summary>What a folder of the Videos library holds, for sorting and choosing folders.</summary>
/// <param name="Videos">How many videos are at or below the folder.</param>
/// <param name="Unwatched">How many of them have not been watched to the end.</param>
/// <param name="Started">How many of them have been watched, or left part way through.</param>
/// <param name="Films">How many of them are films.</param>
/// <param name="LastAdded">When the newest of them was added.</param>
/// <param name="Duration">How long they are together.</param>
public readonly record struct FolderTally(int Videos, int Unwatched, int Started, int Films, DateTimeOffset LastAdded, TimeSpan Duration)
{
    /// <summary>Whether the folder has been started and has something left to watch.</summary>
    public bool IsInProgress => Unwatched > 0 && Started > 0;
}

/// <summary>Counts every folder at once from the library already in memory, with no database query for each.</summary>
public static class FolderTallies
{
    /// <summary>Counts the videos at or below each path. A path with none, or a file, is counted the same way.</summary>
    /// <param name="paths">The folders and files to count for.</param>
    /// <param name="videos">Every video in the library.</param>
    /// <param name="watchState">What has been watched. Not read while there are no videos.</param>
    public static Dictionary<string, FolderTally> Count(IEnumerable<string> paths, IEnumerable<MediaViewModel> videos,
        IWatchStateService watchState)
    {
        var tallies = new Dictionary<string, FolderTally>(StringComparer.OrdinalIgnoreCase);
        foreach (string path in paths) tallies[path] = default;

        foreach (MediaViewModel video in videos)
        {
            // Up from the file rather than testing every folder's name against it, so "Kestrel" never counts "Kestrel Road".
            for (string? path = video.Location; !string.IsNullOrEmpty(path); path = Path.GetDirectoryName(path))
            {
                if (!tallies.TryGetValue(path, out FolderTally tally)) continue;

                bool isWatched = watchState.IsWatched(video.Location);
                bool isStarted = isWatched || watchState.GetProgress(video.Location) > 0;
                tallies[path] = new FolderTally(tally.Videos + 1,
                    tally.Unwatched + (isWatched ? 0 : 1),
                    tally.Started + (isStarted ? 1 : 0),
                    tally.Films + (video.Described?.Kind == MediaNameKind.Film ? 1 : 0),
                    video.DateAdded > tally.LastAdded ? video.DateAdded : tally.LastAdded,
                    tally.Duration + video.Duration);
            }
        }

        return tallies;
    }
}
