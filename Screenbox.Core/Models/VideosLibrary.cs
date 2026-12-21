using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Screenbox.Core.ViewModels;

namespace Screenbox.Core.Models;

/// <summary>
/// A snapshot of the user's videos library.
/// Replace the entire instance when the library is updated rather than modifying the collection.
/// </summary>
public sealed class VideosLibrary
{
    public static readonly VideosLibrary Empty = new VideosLibrary(new List<MediaViewModel>());

    private Dictionary<string, MediaViewModel>? _videosByLocation;

    public VideosLibrary(IReadOnlyList<MediaViewModel> videos)
    {
        All = videos;
        Videos = videos;
    }

    /// <summary>Everything in the library, what is hidden included.</summary>
    public IReadOnlyList<MediaViewModel> All { get; }

    /// <summary>What the library shows.</summary>
    public IReadOnlyList<MediaViewModel> Videos { get; private init; }

    /// <summary>Whether everything was read. After a scan that failed part way, what is missing here may still exist.</summary>
    public bool IsComplete { get; init; } = true;

    /// <summary>Gets the same library showing everything but what is hidden.</summary>
    public VideosLibrary Without(HiddenPaths hidden) => new(All)
    {
        IsComplete = IsComplete,
        Videos = hidden.Paths.Count == 0 ? All : All.Where(video => !hidden.Contains(video.Location)).ToList()
    };

    /// <summary>Whether a folder has videos and every one of them is hidden, which leaves nothing in it to open.</summary>
    public bool HidesAllIn(string folder)
    {
        if (All.Count == Videos.Count) return false;
        string prefix = HiddenPaths.Trim(folder) + '\\';
        return All.Any(IsInside) && !Videos.Any(IsInside);

        bool IsInside(MediaViewModel video) => video.Location.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Finds the first video matching <paramref name="location"/> (case-insensitive), hidden or not, in O(1) amortized time.
    /// </summary>
    public MediaViewModel? FindVideoByLocation(string location)
    {
        if (All.Count == 0)
        {
            return null;
        }

        Dictionary<string, MediaViewModel> lookup = Volatile.Read(ref _videosByLocation) ?? InitializeLocationLookup();
        return lookup.TryGetValue(location, out MediaViewModel? media) ? media : null;
    }

    private Dictionary<string, MediaViewModel> InitializeLocationLookup()
    {
        var lookup = new Dictionary<string, MediaViewModel>(All.Count, StringComparer.OrdinalIgnoreCase);
        foreach (MediaViewModel video in All)
        {
            lookup.TryAdd(video.Location, video);
        }

        return Interlocked.CompareExchange(ref _videosByLocation, lookup, null) ?? lookup;
    }
}
