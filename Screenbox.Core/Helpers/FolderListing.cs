#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Windows.Storage;

namespace Screenbox.Core.Helpers;

/// <summary>
/// Lists folders, checking the answer. With several folders being listed at once, Windows now and then gives one of them
/// the contents of another (3 of 4,047 listings in a stress test), and a poster chosen from that is kept.
/// </summary>
internal static class FolderListing
{
    /// <summary>Asks for a folder's items, and asks again when they are another folder's.</summary>
    /// <param name="folderPath">The folder's path, empty for one that has none, such as a media server's.</param>
    /// <param name="list">Asks Windows for the items.</param>
    public static async Task<IReadOnlyList<T>> ListAsync<T>(string folderPath, Func<Task<IReadOnlyList<T>>> list) where T : IStorageItem
    {
        IReadOnlyList<T> items = await list();

        // An answer that stays the same is the folder's own, under a path written another way.
        for (int retries = 2; retries > 0 && !items.All(item => IsIn(folderPath, item.Path)); retries--) items = await list();
        return items;
    }

    /// <summary>Whether a path is directly in a folder. True when either is unknown.</summary>
    public static bool IsIn(string folderPath, string itemPath) =>
        string.IsNullOrEmpty(folderPath) || string.IsNullOrEmpty(itemPath)
        || string.Equals(Path.GetDirectoryName(itemPath)?.TrimEnd('\\'), folderPath.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
}
