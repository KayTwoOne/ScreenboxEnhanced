using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Screenbox.Core.Helpers;

/// <summary>
/// Builds the queue an episode plays in when it is started away from its folder, such as from Home: everything in
/// the same folder, in the order the season page lists it, so Next moves on to the following episode.
/// </summary>
public static class FolderQueue
{
    /// <summary>
    /// Gets the items in the same folder as <paramref name="location"/>, in episode order. Empty when nothing in
    /// <paramref name="items"/> is at that location.
    /// </summary>
    public static List<T> Build<T>(IEnumerable<T> items, Func<T, string> getLocation, string location)
    {
        string? folder = Path.GetDirectoryName(location);
        List<T> queue = items
            .Where(item => string.Equals(Path.GetDirectoryName(getLocation(item)), folder, StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (!queue.Any(item => string.Equals(getLocation(item), location, StringComparison.OrdinalIgnoreCase))) return [];

        queue.Sort((a, b) => EpisodeComparer.Instance.Compare(Path.GetFileName(getLocation(a)), Path.GetFileName(getLocation(b))));
        return queue;
    }
}
