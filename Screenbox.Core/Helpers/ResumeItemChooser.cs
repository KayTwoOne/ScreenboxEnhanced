using System;
using System.Collections.Generic;
using Screenbox.Core.Models;

namespace Screenbox.Core.Helpers;

/// <summary>
/// Decides which item in a folder a Resume button should start. Pure logic with no I/O, so the rule can be verified
/// without a media file or a UWP host.
/// </summary>
public static class ResumeItemChooser
{
    /// <summary>
    /// Chooses the item in <paramref name="items"/> that was most recently left part way through.
    /// </summary>
    /// <typeparam name="T">The type of item being chosen between.</typeparam>
    /// <param name="mostRecentFirst">Everything left unfinished, anywhere, most recently played first.</param>
    /// <param name="items">The items to choose between.</param>
    /// <param name="locationOf">Gets an item's location.</param>
    /// <param name="getProgress">Gets the progress recorded for a location, from 0 to 1.</param>
    /// <returns>The item, or null when nothing in <paramref name="items"/> is in progress.</returns>
    public static T? Choose<T>(
        IEnumerable<WatchStateDto> mostRecentFirst,
        IEnumerable<T> items,
        Func<T, string> locationOf,
        Func<string, double> getProgress)
        where T : class
    {
        // Watch state keys are upper case, and the same file can be listed under any casing.
        Dictionary<string, T> itemsByLocation = new(StringComparer.OrdinalIgnoreCase);
        foreach (T item in items)
        {
            itemsByLocation[locationOf(item)] = item;
        }

        foreach (WatchStateDto state in mostRecentFirst)
        {
            if (itemsByLocation.TryGetValue(state.Location, out T? found) && getProgress(state.Location) > 0)
            {
                return found;
            }
        }

        return null;
    }
}
