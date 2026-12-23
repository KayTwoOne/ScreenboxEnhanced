#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Screenbox.Core.Services;

namespace Screenbox.Core.Helpers;

/// <summary>The order the owner has put a show's folders in, by path. A folder with no place of its own comes after those with one.</summary>
internal static class FolderOrder
{
    public static readonly IReadOnlyDictionary<string, int> None = new Dictionary<string, int>();

    public static async Task<IReadOnlyDictionary<string, int>> LoadAsync(IDatabaseService database)
    {
        Dictionary<string, int> order = new(StringComparer.OrdinalIgnoreCase);
        foreach (var row in (await database.ListFolderMetadataAsync()).Where(row => row.SortOrder is not null)) order[row.Path] = row.SortOrder!.Value;
        return order;
    }

    public static int PlaceOf(this IReadOnlyDictionary<string, int> order, string path) => order.TryGetValue(path, out int place) ? place : int.MaxValue;
}
