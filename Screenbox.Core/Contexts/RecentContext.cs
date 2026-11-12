using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Screenbox.Core.ViewModels;
using Windows.Storage.AccessCache;

namespace Screenbox.Core.Contexts;

/// <summary>
/// Context for holding the application-wide recent media items and their MRU token mappings.
/// </summary>
public sealed partial class RecentContext : ObservableObject
{
    private readonly Action _clearHistory;

    /// <summary>
    /// Initializes a new instance of the <see cref="RecentContext"/> class over the app's most recently used list.
    /// </summary>
    public RecentContext() : this(static () => StorageApplicationPermissions.MostRecentlyUsedList.Clear())
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="RecentContext"/> class.
    /// </summary>
    /// <param name="clearHistory">Empties the stored list the Recent items are read from. Tests pass their own.</param>
    public RecentContext(Action clearHistory)
    {
        _clearHistory = clearHistory;
    }

    /// <summary>
    /// Gets the collection of recent media items.
    /// </summary>
    public ObservableCollection<MediaViewModel> Recent { get; } = new();

    /// <summary>
    /// Gets the mapping from media location or path to MRU token.
    /// </summary>
    public Dictionary<string, string> PathToMruMappings { get; } = new();

    /// <summary>
    /// Gets the mapping from MRU token to media view model.
    /// </summary>
    public Dictionary<string, MediaViewModel> TokenToMediaMappings { get; } = new();

    /// <summary>
    /// Gets or sets a value indicating whether the recent media list has been loaded from storage.
    /// </summary>
    [ObservableProperty]
    public partial bool IsLoaded { get; set; }

    /// <summary>
    /// Empties the Recent list and the stored list behind it, so it stays empty until something is played. Files,
    /// watch progress and Continue watching are not touched.
    /// </summary>
    public void Clear()
    {
        ClearLoaded();
        _clearHistory();
    }

    /// <summary>
    /// Empties the Recent list in memory only, so the stored list shows again when Recent is turned back on.
    /// </summary>
    public void ClearLoaded()
    {
        lock (Recent)
        {
            Recent.Clear();
            PathToMruMappings.Clear();
            TokenToMediaMappings.Clear();
            IsLoaded = true;
        }
    }
}
