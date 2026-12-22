using System;
using System.Threading.Tasks;

namespace Screenbox.Core.Services;

/// <summary>Keeps what was looked up about shows and their casts. A cache: losing it only means asking again.</summary>
public interface ITitleDetailsStore
{
    /// <summary>Loads an entry, or null when there is none or it is too old to keep.</summary>
    Task<(string Json, DateTimeOffset Fetched)?> LoadTitleDetailsAsync(string key);

    /// <summary>Saves an entry over any with the same key.</summary>
    Task SaveTitleDetailsAsync(string key, string json, DateTimeOffset fetched);
}
