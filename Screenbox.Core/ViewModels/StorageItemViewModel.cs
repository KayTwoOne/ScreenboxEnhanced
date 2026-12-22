using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;
using Screenbox.Core.Factories;
using Screenbox.Core.Helpers;
using Screenbox.Core.Models;
using Screenbox.Core.Services;
using Windows.Storage;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Media.Imaging;

namespace Screenbox.Core.ViewModels;

public sealed partial class StorageItemViewModel : ObservableObject
{
    public string Name { get; }

    public string Path { get; }

    public DateTimeOffset DateCreated { get; }

    public IStorageItem StorageItem { get; }

    public MediaViewModel? Media { get; }

    public bool IsFile { get; }

    /// <summary>
    /// <see langword="true"/> when this item is a folder; the complement of <see cref="IsFile"/>.
    /// Used by the view layer to show folder-only affordances such as the edit-folder context menu item.
    /// </summary>
    public bool IsFolder => !IsFile;

    /// <summary>
    /// Gets the episode number parsed from a file's name, or an empty string when it has none or this is a folder.
    /// </summary>
    public string EpisodeNumberText { get; } = string.Empty;

    /// <summary>
    /// Gets the episode title parsed from a file's name, or an empty string when it does not carry one.
    /// </summary>
    public string EpisodeTitle { get; } = string.Empty;

    [ObservableProperty] public partial string CaptionText { get; set; }

    /// <summary>Gets or sets how many items this folder holds, or null until they have been counted.</summary>
    [ObservableProperty] public partial uint? ItemCount { get; set; }
    [ObservableProperty] public partial BitmapImage? Thumbnail { get; set; }

    /// <summary>
    /// Gets or sets whether this item was listed from the Music library, where a folder's tile counts songs and its
    /// placeholder is a music note. Set by the page before the tile is drawn.
    /// </summary>
    public bool IsInMusicLibrary { get; set; }

    /// <summary>Gets or sets whether the tile is a portrait poster rather than wide.</summary>
    [ObservableProperty] public partial bool IsPosterTile { get; set; }

    /// <summary>Gets or sets whether everything here is a film, so that a count never calls one an episode.</summary>
    [ObservableProperty] public partial bool IsFilms { get; set; }

    /// <summary>Gets whether <see cref="Thumbnail"/> is too wide for a portrait tile, such as a video frame.</summary>
    [ObservableProperty] public partial bool IsFrame { get; set; }
    [ObservableProperty] public partial string DisplayName { get; set; }
    [ObservableProperty] public partial FolderStats? Stats { get; set; }

    /// <summary>Decode width for a poster drawn as it is.</summary>
    private const int PosterDecodePixelWidth = 400;

    /// <summary>
    /// Decode width for a card: twice the 232 px wide tile, so it stays sharp at 200% display
    /// scaling. Not the card's full 928 px, which would cost four times the memory for pixels the
    /// tile cannot show.
    /// </summary>
    private const int CardDecodePixelWidth = 464;

    private readonly IFilesService _filesService;
    private readonly ISourceMetadataService _sourceMetadataService;
    private readonly ILogger<StorageItemViewModel> _logger;
    private readonly IArtworkService _artworkService;
    private readonly IDatabaseService _databaseService;
    private readonly IFolderStatsService _folderStatsService;
    private bool _artworkLoaded;
    private bool _folderStatsLoaded;

    [DynamicWindowsRuntimeCast(typeof(StorageFile))]
    public StorageItemViewModel(
        IFilesService filesService,
        ISourceMetadataService sourceMetadataService,
        MediaViewModelFactory mediaFactory,
        ILogger<StorageItemViewModel> logger,
        IStorageItem storageItem,
        IArtworkService artworkService,
        IDatabaseService databaseService,
        IFolderStatsService folderStatsService)
    {
        _filesService = filesService;
        _sourceMetadataService = sourceMetadataService;
        _logger = logger;
        _artworkService = artworkService;
        _databaseService = databaseService;
        _folderStatsService = folderStatsService;
        StorageItem = storageItem;
        CaptionText = string.Empty;
        DateCreated = storageItem.DateCreated;

        if (storageItem is StorageFile file)
        {
            IsFile = true;
            Media = mediaFactory.GetOrCreate(file);
            Name = Media.Name;
            Path = Media.Location;

            EpisodeInfo episode = EpisodeInfoParser.Parse(file.Name);
            if (episode.Episode is { } number)
            {
                EpisodeNumberText = number.ToString("00", CultureInfo.InvariantCulture);
                EpisodeTitle = episode.Title ?? string.Empty;
            }
        }
        else
        {
            Name = storageItem.Name;
            Path = storageItem.Path;
        }

        DisplayName = Name;
    }

    [DynamicWindowsRuntimeCast(typeof(StorageFolder))]
    [DynamicWindowsRuntimeCast(typeof(StorageFile))]
    public async Task UpdateCaptionAsync()
    {
        try
        {
            switch (StorageItem)
            {
                case StorageFolder folder when !string.IsNullOrEmpty(folder.Path):
                    ItemCount = await _filesService.GetSupportedItemCountAsync(folder);
                    break;
                case StorageFile when Media is not null:
                    if (!string.IsNullOrEmpty(Media.Caption))
                    {
                        CaptionText = Media.Caption;
                    }
                    else
                    {
                        (string? artist, TimeSpan duration) =
                            await _sourceMetadataService.GetSummaryPropertiesAsync(Media.Source);

                        if (!string.IsNullOrEmpty(artist))
                        {
                            CaptionText = artist;
                        }
                        else if (duration > TimeSpan.Zero)
                        {
                            CaptionText = Humanizer.ToDuration(duration);
                        }
                    }
                    break;
            }
        }
        catch (Exception e)
        {
            _logger.LogError(e, "Failed to update the caption for storage item with extension '{FileExtension}'.", System.IO.Path.GetExtension(Path));
        }
    }

    /// <summary>
    /// Reads the duration of a part watched file, which its tile needs to say how long is left. Other files skip this:
    /// it opens the file's properties, and a season can hold hundreds of them.
    /// </summary>
    public async Task LoadProgressDetailsAsync()
    {
        if (Media is not { ShouldShowProgress: true, DetailsLoaded: false } media) return;

        try
        {
            await media.LoadDetailsAsync(_sourceMetadataService);
        }
        catch (Exception e)
        {
            _logger.LogError(e, "Failed to read the details of '{Path}'.", Path);
        }
    }

    /// <summary>
    /// Loads the display artwork for this item. For files, this copies the already-loaded
    /// <see cref="MediaViewModel.Thumbnail"/>; callers must load that first (see
    /// <see cref="MediaViewModel.LoadThumbnailAsync"/>). A film that has a poster of its own shows that instead. For folders, this loads the custom
    /// title and poster artwork.
    /// </summary>
    /// <param name="force">
    /// Reload even when this item's folder artwork was already resolved. Used after the user edits
    /// the folder, which is the only time the stored values can have changed under us.
    /// </param>
    [DynamicWindowsRuntimeCast(typeof(StorageFolder))]
    [DynamicWindowsRuntimeCast(typeof(StorageFile))]
    public async Task LoadArtworkAsync(bool force = false)
    {
        if (StorageItem is StorageFile && Media?.Described?.Kind != MediaNameKind.Film)
        {
            ShowFrame();
            return;
        }

        if (string.IsNullOrEmpty(Path)) return;

        // Container realization fires on every scroll-back, and resolving folder artwork costs a
        // database read plus filesystem scans. Same early-out as MediaViewModel.LoadThumbnailAsync,
        // widened to a flag so a folder that resolved to no artwork is not re-resolved either.
        if (_artworkLoaded && !force) return;

        try
        {
            FolderMetadataDto? metadata = await _databaseService.LoadFolderMetadataAsync(Path);
            string? posterFile = metadata?.PosterFile;
            if (StorageItem is StorageFolder folder)
            {
                DisplayName = metadata?.CustomTitle is { Length: > 0 } title ? title : Name;

                // Hand over the row just read; the service would otherwise read it again.
                posterFile = await _artworkService.GetPosterFileNameAsync(folder, metadata);
            }

            if (posterFile is not { Length: > 0 })
            {
                // A film's frame may still be on its way, so only a folder is settled by having none.
                _artworkLoaded = IsFolder;
                ShowFrame();
                return;
            }

            _artworkLoaded = true;

            // What is drawn can differ from the stored poster: portrait artwork is drawn from a
            // derived wide card that shows it whole instead of centre-cropped. The service falls
            // back to the poster itself when it cannot build one, so this never costs the artwork.
            // No ConfigureAwait: Thumbnail is bound, and must be set back on the thread it always was.
            // A portrait tile is the poster's own shape, so it needs no card.
            string displayFile = IsPosterTile ? posterFile : await _artworkService.GetDisplayFileNameAsync(posterFile) ?? posterFile;
            bool isCard = !string.Equals(displayFile, posterFile, StringComparison.OrdinalIgnoreCase);

            var uri = new Uri($"ms-appdata:///local/{ArtworkService.ArtworkFolderName}/{displayFile}");
            var image = new BitmapImage(uri) { DecodePixelWidth = isCard ? CardDecodePixelWidth : PosterDecodePixelWidth };

            // A poster file can still go missing or turn unreadable between the check and the
            // decode. Dropping the failed image restores the folder glyph rather than leaving a
            // blank tile; the stored choice in the database is untouched either way.
            image.ImageFailed += OnThumbnailFailed;
            image.ImageOpened += OnThumbnailOpened;
            IsFrame = false;
            Thumbnail = image;
        }
        catch (Exception e)
        {
            _logger.LogError(e, "Failed to load folder artwork for '{Path}'.", Path);
        }
    }

    // The two shapes draw different files, so artwork already read is read again.
    async partial void OnIsPosterTileChanged(bool value)
    {
        if (_artworkLoaded) await LoadArtworkAsync(force: true);
    }

    /// <summary>Shows a file's own frame, or nothing for a folder, which has none.</summary>
    private void ShowFrame()
    {
        IsFrame = true;
        Thumbnail = Media?.Thumbnail;
    }

    /// <summary>
    /// Loads aggregate statistics (episode count, total duration, unwatched count) for this
    /// item. No-op for files; the caption for files comes from <see cref="UpdateCaptionAsync"/>.
    /// </summary>
    [DynamicWindowsRuntimeCast(typeof(StorageFolder))]
    public async Task LoadFolderStatsAsync()
    {
        if (StorageItem is not StorageFolder folder || string.IsNullOrEmpty(folder.Path)) return;

        // Container realization fires on every scroll-back. Same early-out as LoadArtworkAsync,
        // widened to a flag so a folder whose stats resolved to nothing is not re-resolved either.
        // This does not defeat IFolderStatsService.Invalidate(): every invalidation (see
        // FolderViewPageViewModel.Receive(RefreshFolderMessage)) is paired with a full items
        // rebuild that hands out brand-new StorageItemViewModel instances, so no instance keeps
        // this flag latched true across an invalidation - there is nothing to force-refresh here.
        if (_folderStatsLoaded) return;

        try
        {
            FolderStats stats = await _folderStatsService.GetAsync(folder.Path);
            if (!_folderStatsLoaded) SetStats(stats);
        }
        catch (Exception e)
        {
            _logger.LogError(e, "Failed to load folder stats for '{Path}'.", Path);
        }
    }

    /// <summary>Shows statistics counted elsewhere. They then stand in for the database's, which are not asked for again.</summary>
    internal void SetStats(FolderStats stats)
    {
        Stats = stats;
        _folderStatsLoaded = true;
    }

    /// <summary>Filling a portrait tile with a picture this much wider would cut off its sides, so it is shown whole. A 4:5 poster still fills it.</summary>
    internal static bool IsTooWideForPoster(int width, int height) => width > height * 0.85;

    [DynamicWindowsRuntimeCast(typeof(BitmapImage))]
    private void OnThumbnailOpened(object sender, RoutedEventArgs e)
    {
        if (sender is not BitmapImage image) return;
        image.ImageOpened -= OnThumbnailOpened;
        if (ReferenceEquals(Thumbnail, image)) IsFrame = IsTooWideForPoster(image.PixelWidth, image.PixelHeight);
    }

    [DynamicWindowsRuntimeCast(typeof(BitmapImage))]
    private void OnThumbnailFailed(object sender, ExceptionRoutedEventArgs e)
    {
        if (sender is BitmapImage image)
        {
            image.ImageFailed -= OnThumbnailFailed;
            if (ReferenceEquals(Thumbnail, image)) ShowFrame();
        }

        _logger.LogWarning("Folder artwork failed to load for '{Path}': {Message}.", Path, e.ErrorMessage);
    }
}
