using CommunityToolkit.Mvvm.ComponentModel;
using Windows.Storage.Streams;

namespace Screenbox.Core.ViewModels;

/// <summary>
/// What the Home hero shows. Built whole and replaced whole, so the page never mixes one item's title with another's
/// artwork while a new one loads. How far through the item is comes from <see cref="Media"/>, which stays live.
/// </summary>
public sealed partial class HomeHeroViewModel : ObservableObject
{
    /// <summary>Gets the item that Resume or Play starts.</summary>
    public MediaViewModel Media { get; }

    /// <summary>Gets a value indicating whether the user is part way through the item.</summary>
    public bool IsInProgress { get; }

    /// <summary>Gets the name of the series, or of the file when it is not part of one.</summary>
    public string Title { get; }

    /// <summary>Gets the season and episode, such as "S2 E14", or an empty string when nothing parsed.</summary>
    public string EpisodeFigure { get; }

    /// <summary>Gets the episode's title, or an empty string when the file name does not carry one.</summary>
    public string EpisodeTitle { get; }

    /// <summary>Gets a value indicating whether there is a line to show below the title.</summary>
    public bool HasEpisodeLine => EpisodeFigure.Length > 0 || EpisodeTitle.Length > 0;

    /// <summary>Gets a value indicating whether the item has a folder that All episodes can open.</summary>
    public bool CanOpenFolder => FolderNavigation is not null;

    /// <summary>Gets the navigation parameter for the item's folder, or null when it has none the app can open.</summary>
    internal object? FolderNavigation { get; }

    /// <summary>Gets the address of the picture: a wide one of the title, or its poster. Null until one is known.</summary>
    [ObservableProperty]
    public partial string? ArtUrl { get; set; }

    /// <summary>Gets the address of the title's own lettering, which stands in for its name, or null when it has none.</summary>
    [ObservableProperty]
    public partial string? LogoUrl { get; set; }

    /// <summary>Gets a frame of the video, for an item without a picture.</summary>
    [ObservableProperty]
    public partial IRandomAccessStream? Frame { get; set; }

    /// <summary>Gets what the film or the show is about, or null when that is not known.</summary>
    [ObservableProperty]
    public partial string? Summary { get; set; }

    /// <summary>Gets the item's name when the title was chosen, to tell when it has been renamed since.</summary>
    internal string MediaName { get; init; } = string.Empty;

    /// <summary>Gets whether the title names one part of a show, so the show's logo would name the wrong thing.</summary>
    internal bool HasOwnName { get; init; }

    /// <summary>Gets the address of the item's poster on this PC, or null when it has none.</summary>
    internal string? PosterUrl { get; init; }

    internal HomeHeroViewModel(
        MediaViewModel media, bool isInProgress, string title, string episodeFigure, string episodeTitle, object? folderNavigation)
    {
        Media = media;
        IsInProgress = isInProgress;
        Title = title;
        EpisodeFigure = episodeFigure;
        EpisodeTitle = episodeTitle;
        FolderNavigation = folderNavigation;
    }
}
