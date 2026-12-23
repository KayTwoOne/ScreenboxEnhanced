using System;
using System.Collections.Generic;
using CommunityToolkit.Mvvm.ComponentModel;
using Screenbox.Core.Enums;
using Screenbox.Core.Models;
using Windows.Storage;

namespace Screenbox.Core.Contexts;

/// <summary>
/// Holds the state for library management operations
/// </summary>
public sealed partial class LibraryContext : ObservableRecipient
{
    [ObservableProperty]
    public partial StorageLibrary? MusicStorageLibrary { get; set; }

    [ObservableProperty]
    public partial StorageLibrary? VideosStorageLibrary { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedRecipients]
    public partial bool IsLoadingVideos { get; set; }

    /// <summary>Whether the videos have been read to the end since the app started, so an empty list means there are none.</summary>
    internal bool HasReadVideos { get; set; }

    /// <summary>The user's custom folder titles by folder path, which name the shows their videos belong to.</summary>
    public IReadOnlyDictionary<string, string> FolderTitles { get; set; } =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>What the user has hidden from the video library. Changed through <see cref="Services.IHiddenPathsService"/>.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedRecipients]
    public partial HiddenPaths Hidden { get; set; } = HiddenPaths.None;

    /// <summary>The video library's folders, read before the library itself when a file is opened from outside the app.</summary>
    public IReadOnlySet<string> EarlyVideoRoots { get; set; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>The folders that directly hold several films, whose names are therefore not a film's.</summary>
    public IReadOnlySet<string> SharedFilmFolders { get; set; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    [ObservableProperty]
    [NotifyPropertyChangedRecipients]
    public partial bool IsLoadingMusic { get; set; }

    /// <summary>
    /// What each library's root held when it was last listed, so the page can show it at once and check it behind.
    /// </summary>
    internal Dictionary<MediaPlaybackType, IReadOnlyList<IStorageItem>> RootListings { get; } = [];

    /// <summary>Which video folders are shown. Kept while the app is open, so Back returns to the same list, and never saved.</summary>
    internal FolderFilter VideosFilter { get; set; }

    /// <summary>The genre chosen on the home page, or null for every genre. Kept as long as <see cref="VideosFilter"/>.</summary>
    internal MediaGenre? VideosGenre { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedRecipients]
    public partial MusicLibrary Music { get; set; } = MusicLibrary.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedRecipients]
    public partial VideosLibrary Videos { get; set; } = VideosLibrary.Empty;
}

