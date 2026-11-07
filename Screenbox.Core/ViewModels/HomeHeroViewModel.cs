using System;
using CommunityToolkit.Mvvm.ComponentModel;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Media.Imaging;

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

    /// <summary>Gets the poster drawn sharp at the hero's right, or null when the item has no poster.</summary>
    [ObservableProperty]
    public partial BitmapImage? Poster { get; set; }

    /// <summary>Gets the soft wash of the artwork's colours that fills the rest of the hero.</summary>
    [ObservableProperty]
    public partial BitmapImage? Wash { get; set; }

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

    /// <summary>
    /// Shows <paramref name="uri"/> as both the poster and the wash. A poster that turns out to be unreadable is dropped
    /// rather than left as a blank patch on the hero.
    /// </summary>
    /// <param name="uri">The poster's address.</param>
    /// <param name="posterDecodeHeight">The height to decode the sharp layer to.</param>
    /// <param name="washDecodeWidth">The width to decode the wash to. Small, because that is what makes it soft.</param>
    internal void SetPoster(Uri uri, int posterDecodeHeight, int washDecodeWidth)
    {
        BitmapImage poster = new(uri) { DecodePixelHeight = posterDecodeHeight };
        poster.ImageFailed += Poster_OnImageFailed;
        Poster = poster;
        Wash = new BitmapImage(uri) { DecodePixelWidth = washDecodeWidth };
    }

    private void Poster_OnImageFailed(object sender, ExceptionRoutedEventArgs e)
    {
        Poster = null;
    }
}
