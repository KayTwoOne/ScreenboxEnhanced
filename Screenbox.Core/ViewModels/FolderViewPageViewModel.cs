using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using CommunityToolkit.Mvvm.Messaging.Messages;
using CommunityToolkit.WinUI;
using Microsoft.Extensions.Logging;
using Screenbox.Core.Enums;
using Screenbox.Core.Factories;
using Screenbox.Core.Helpers;
using Screenbox.Core.Messages;
using Screenbox.Core.Models;
using Screenbox.Core.Services;
using Windows.Storage;
using Windows.Storage.Search;
using Windows.System;
using Windows.UI.Xaml.Media.Imaging;

namespace Screenbox.Core.ViewModels;

public partial class FolderViewPageViewModel : ObservableRecipient,
    IRecipient<RefreshFolderMessage>,
    IRecipient<QueueCurrentItemChangedMessage>,
    IRecipient<PropertyChangedMessage<PlayerVisibilityState>>
{
    /// <summary>Twice the column's 339 px height, so the poster stays sharp at 200% display scaling.</summary>
    private const int PosterDecodePixelHeight = 678;

    public string TitleText => BreadcrumbLocations.LastOrDefault()?.Name ?? string.Empty;

    public ObservableCollection<StorageItemViewModel> Items { get; } = [];

    // Due to some regression in BreadcrumbBar, each breadcrumb item must be a string,
    // so we need to maintain a separate list of StorageFolder for navigation.
    public string[] Breadcrumbs { get; private set; } = [];

    public StorageFolder[] BreadcrumbLocations { get; private set; } = [];

    internal NavigationMetadata? NavData { get; private set; }

    [ObservableProperty] public partial StorageItemViewModel? ContextItem { get; set; }
    [ObservableProperty] public partial bool IsEmpty { get; set; }
    [ObservableProperty] public partial bool IsLoading { get; set; }

    /// <summary>
    /// Gets how many folders this page lists, or null until they have all been read. A partial count would be a wrong
    /// number, so there is none to show while loading, or at all if reading them fails.
    /// </summary>
    [ObservableProperty] public partial int? FolderCount { get; set; }

    /// <summary>Gets the folder this page is showing, or null when it is showing something other than a folder.</summary>
    public StorageFolder? CurrentFolder => BreadcrumbLocations.LastOrDefault();

    /// <summary>
    /// Gets the poster for the column beside the episodes: this folder's, else its parent's, or null when neither has
    /// one and the column closes up.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPoster))]
    public partial BitmapImage? Poster { get; set; }

    /// <summary>Gets a value indicating whether there is a poster to show.</summary>
    public bool HasPoster => Poster is not null;

    /// <summary>Gets the item in this folder that was most recently left part way through, if there is one.</summary>
    [ObservableProperty] public partial StorageItemViewModel? ResumeItem { get; set; }

    private readonly IFilesService _filesService;
    private readonly INavigationService _navigationService;
    private readonly StorageItemViewModelFactory _storageVmFactory;
    private readonly IArtworkService _artworkService;
    private readonly IDatabaseService _databaseService;
    private readonly IFolderStatsService _folderStatsService;
    private readonly IWatchStateService _watchStateService;
    private readonly ILogger<FolderViewPageViewModel> _logger;
    private readonly DispatcherQueue _dispatcherQueue;
    private readonly DispatcherQueueTimer _loadingTimer;
    private readonly List<MediaViewModel> _playableItems = [];
    private bool _isActive;
    private object? _source;
    private int _posterGeneration;

    public FolderViewPageViewModel(IFilesService filesService, INavigationService navigationService,
        StorageItemViewModelFactory storageVmFactory, IArtworkService artworkService, IDatabaseService databaseService,
        IFolderStatsService folderStatsService, IWatchStateService watchStateService,
        ILogger<FolderViewPageViewModel> logger)
    {
        _filesService = filesService;
        _storageVmFactory = storageVmFactory;
        _navigationService = navigationService;
        _artworkService = artworkService;
        _databaseService = databaseService;
        _folderStatsService = folderStatsService;
        _watchStateService = watchStateService;
        _logger = logger;
        _dispatcherQueue = DispatcherQueue.GetForCurrentThread();
        _loadingTimer = _dispatcherQueue.CreateTimer();

        Messenger.Register<RefreshFolderMessage>(this);
        Messenger.Register<QueueCurrentItemChangedMessage>(this);
        Messenger.Register<PropertyChangedMessage<PlayerVisibilityState>>(this);
    }

    public void Receive(QueueCurrentItemChangedMessage message)
    {
        // Playback may have moved on to, or finished, something in this folder.
        if (!_isActive) return;
        _dispatcherQueue.TryEnqueue(UpdateResumeItem);
    }

    public void Receive(PropertyChangedMessage<PlayerVisibilityState> message)
    {
        // Coming back from the player is when an episode has most likely just been left part way through.
        if (!_isActive) return;
        _dispatcherQueue.TryEnqueue(UpdateResumeItem);
    }

    public void Receive(RefreshFolderMessage message)
    {
        if (!_isActive) return;
        // Watch state (and possibly the library itself) may have changed since the cache was
        // filled, so drop it here, right before the view re-reads its items. The next per-tile
        // stats request recomputes. This is an accepted limitation: counts refresh when the
        // folder view refreshes, not the instant an episode crosses the watched threshold
        // mid-playback.
        _folderStatsService.Invalidate();
        _dispatcherQueue.TryEnqueue(RefreshFolderContent);
    }

    public async Task OnNavigatedTo(object? parameter)
    {
        _isActive = true;
        _source = parameter;
        NavData = parameter as NavigationMetadata;
        await FetchContentAsync(NavData?.Parameter ?? parameter);
    }

    public void OnBreadcrumbBarItemClicked(int index)
    {
        IReadOnlyList<StorageFolder> crumbs = BreadcrumbLocations.Take(index + 1).ToArray();
        if (NavData != null)
        {
            if (index == 0)
            {
                _navigationService.Navigate(NavData.RootViewModelType);
            }
            else
            {
                _navigationService.Navigate(typeof(FolderViewPageViewModel),
                    new NavigationMetadata(NavData.RootViewModelType, crumbs));
            }
        }
        else
        {
            _navigationService.Navigate(typeof(FolderViewPageViewModel),
                new NavigationMetadata(typeof(FolderViewPageViewModel), crumbs));
        }
    }

    [DynamicWindowsRuntimeCast(typeof(StorageLibrary))]
    [DynamicWindowsRuntimeCast(typeof(StorageFileQueryResult))]
    private async Task FetchContentAsync(object? parameter)
    {
        FolderCount = null;
        switch (parameter)
        {
            case IReadOnlyList<StorageFolder> { Count: > 0 } breadcrumbs:
                BreadcrumbLocations = [.. breadcrumbs];
                Breadcrumbs = breadcrumbs.Select(f => f.DisplayName).ToArray();
                await FetchFolderContentAsync(breadcrumbs.Last());
                break;
            case StorageLibrary library:
                await FetchFolderContentAsync(library);
                break;
            case StorageFileQueryResult queryResult:
                await FetchQueryItemAsync(queryResult);
                break;
            case "VideosLibrary":   // Special case for VideosPage
                // VideosPage needs to serialize navigation state so it cannot set nav data
                try
                {
                    BreadcrumbLocations = [SystemInformation.IsXbox ? KnownFolders.RemovableDevices : KnownFolders.VideosLibrary];
                    Breadcrumbs = [BreadcrumbLocations[0].DisplayName];
                    NavData = new NavigationMetadata(typeof(VideosPageViewModel), BreadcrumbLocations);
                    await FetchFolderContentAsync(BreadcrumbLocations[0]);
                }
                catch (Exception)
                {
                    // pass
                }
                break;
        }

        // The column belongs to a real folder, and the library's root list has none of its own to show.
        await LoadPosterAsync();
        await LoadResumeItemAsync();
    }

    /// <summary>
    /// Finds the poster for the column. Neither of these can stop the page opening: a failure only closes the column.
    /// </summary>
    public async Task LoadPosterAsync()
    {
        int generation = ++_posterGeneration;
        string? posterFile = null;
        try
        {
            for (int i = BreadcrumbLocations.Length - 1; i >= 0 && i >= BreadcrumbLocations.Length - 2 && posterFile is null; i--)
            {
                StorageFolder folder = BreadcrumbLocations[i];

                // The library root is a virtual folder with no path of its own.
                if (string.IsNullOrEmpty(folder.Path)) continue;
                FolderMetadataDto? metadata = await _databaseService.LoadFolderMetadataAsync(folder.Path);
                posterFile = await _artworkService.GetKeyArtFileNameAsync(folder, metadata);
            }
        }
        catch (Exception e)
        {
            _logger.LogError(e, "Failed to find a poster for the folder page.");
        }

        if (generation != _posterGeneration) return;

        if (posterFile is null)
        {
            Poster = null;
            return;
        }

        BitmapImage poster = new(new Uri($"ms-appdata:///local/{ArtworkService.ArtworkFolderName}/{posterFile}"))
        {
            DecodePixelHeight = PosterDecodePixelHeight
        };
        poster.ImageFailed += (_, _) =>
        {
            if (ReferenceEquals(Poster, poster)) Poster = null;
        };
        Poster = poster;
    }

    private async Task LoadResumeItemAsync()
    {
        try
        {
            // Self-guarding, and the watch state may not have been read yet on a folder opened at launch.
            await _watchStateService.LoadAsync();
            UpdateResumeItem();
        }
        catch (Exception e)
        {
            _logger.LogError(e, "Failed to look for an episode to resume.");
        }
    }

    private void UpdateResumeItem()
    {
        StorageItemViewModel? item = ResumeItemChooser.Choose(
            _watchStateService.GetContinueWatching(int.MaxValue),
            Items.Where(i => i.Media is not null),
            i => i.Media!.Location,
            _watchStateService.GetProgress);

        // An episode further down the page has not been drawn yet, so nothing has given it its watch state.
        item?.Media?.RefreshWatchState(_watchStateService);
        ResumeItem = item;
    }

    public void OnNavigatedFrom()
    {
        _isActive = false;
    }

    /// <summary>
    /// Persists an edited folder title and, when supplied, a new manual poster, or removes the
    /// existing manual poster when <paramref name="removePoster"/> is set.
    /// An empty title, or a title that matches the folder's on-disk name, clears the custom
    /// title so the folder name is used again (and stays in sync if the folder is later renamed).
    /// A chosen <paramref name="poster"/> wins over <paramref name="removePoster"/>: replacing the
    /// old image already removes it.
    /// </summary>
    public async Task ApplyFolderEditAsync(StorageFolder folder, string title, StorageFile? poster, bool removePoster)
    {
        // Writes the title column only. Reading the row, editing it in memory and writing it back
        // whole would race the artwork writer, which shares this row, and would undo a poster
        // recorded while the dialog was open.
        bool isDefaultTitle = string.IsNullOrWhiteSpace(title) || title == folder.Name;
        await _databaseService.SetFolderCustomTitleAsync(folder.Path, isDefaultTitle ? null : title);

        if (poster is not null)
        {
            await _artworkService.SetManualPosterAsync(folder, poster);
        }
        else if (removePoster)
        {
            await _artworkService.RemoveManualPosterAsync(folder.Path);
        }
    }

    /// <summary>
    /// Gets what the edit dialog should offer as a folder's title: its custom title, or else its name.
    /// </summary>
    public async Task<string> GetFolderTitleAsync(StorageFolder folder)
    {
        FolderMetadataDto? metadata = await _databaseService.LoadFolderMetadataAsync(folder.Path);
        return metadata?.CustomTitle is { Length: > 0 } title ? title : folder.Name;
    }

    /// <summary>
    /// Whether the folder's stored poster is one the user chose themselves. The edit dialog offers
    /// to remove a custom image only when this is true, because a manual poster is the only kind
    /// that removal applies to and the only kind nothing else can ever replace.
    /// </summary>
    public async Task<bool> HasManualPosterAsync(StorageFolder folder)
    {
        FolderMetadataDto? metadata = await _databaseService.LoadFolderMetadataAsync(folder.Path);
        return metadata is { PosterSource: PosterSource.Manual };
    }

    protected virtual void Navigate(object? parameter = null)
    {
        // _navigationService.NavigateExisting(typeof(FolderViewPageViewModel), parameter);
        _navigationService.Navigate(typeof(FolderViewPageViewModel),
            new NavigationMetadata(NavData?.RootViewModelType ?? typeof(FolderViewPageViewModel), parameter));
    }

    /// <summary>The Resume button: like <see cref="Play"/>, but it starts at the saved position.</summary>
    [RelayCommand]
    private void Resume(StorageItemViewModel? item)
    {
        if (item?.Media is { IsMediaActive: false } media) Messenger.Send(new ResumeRequestMessage(media));
        Play(item);
    }

    [RelayCommand]
    private void Play(StorageItemViewModel? item)
    {
        if (item?.Media == null) return;
        Messenger.SendQueueAndPlay(item.Media, _playableItems, true);
    }

    [RelayCommand]
    private void PlayNext(StorageItemViewModel? item)
    {
        if (item?.Media == null) return;
        Messenger.SendPlayNext(item.Media);
    }

    [RelayCommand]
    private void AddToQueue(StorageItemViewModel? item)
    {
        if (item?.Media == null) return;
        Messenger.SendAddToQueue(item.Media);
    }

    [RelayCommand]
    [DynamicWindowsRuntimeCast(typeof(StorageFolder))]
    private void Click(StorageItemViewModel? item)
    {
        if (item?.Media != null)
        {
            Play(item);
        }
        else if (item?.StorageItem is StorageFolder folder)
        {
            StorageFolder[] crumbs = BreadcrumbLocations.Append(folder).ToArray();
            Navigate(crumbs);
        }
    }

    private async Task FetchQueryItemAsync(StorageFileQueryResult query)
    {
        Items.Clear();
        _playableItems.Clear();

        uint fetchIndex = 0;
        while (_isActive)
        {
            _loadingTimer.Debounce(() => IsLoading = true, TimeSpan.FromMilliseconds(800));
            IReadOnlyList<StorageFile> items = await query.GetFilesAsync(fetchIndex, 30);
            if (items.Count == 0) break;
            fetchIndex += (uint)items.Count;
            foreach (StorageFile storageFile in items)
            {
                StorageItemViewModel item = _storageVmFactory.GetInstance(storageFile);
                Items.Add(item);
                if (item.Media != null) _playableItems.Add(item.Media);
            }
        }

        _loadingTimer.Stop();
        IsLoading = false;
        IsEmpty = Items.Count == 0;
    }

    private async Task FetchFolderContentAsync(StorageFolder folder)
    {
        Items.Clear();
        _playableItems.Clear();

        StorageItemQueryResult itemQuery = _filesService.GetSupportedItems(folder);
        uint fetchIndex = 0;
        while (_isActive)
        {
            _loadingTimer.Debounce(() => IsLoading = true, TimeSpan.FromMilliseconds(800));
            IReadOnlyList<IStorageItem> items = await itemQuery.GetItemsAsync(fetchIndex, 30);
            if (items.Count == 0) break;
            fetchIndex += (uint)items.Count;
            foreach (IStorageItem storageItem in items)
            {
                StorageItemViewModel item = _storageVmFactory.GetInstance(storageItem);
                Items.Add(item);
                if (item.Media != null) _playableItems.Add(item.Media);
            }
        }

        // Separate folders (keep in original order) and files (sort by episode)
        List<StorageItemViewModel> folders = [];
        List<StorageItemViewModel> files = [];
        foreach (StorageItemViewModel item in Items)
        {
            if (item.IsFile)
                files.Add(item);
            else
                folders.Add(item);
        }

        // Sort files using EpisodeComparer
        files.Sort((a, b) => EpisodeComparer.Instance.Compare(a.Name, b.Name));

        // Rebuild: folders first, then sorted files
        List<StorageItemViewModel> ordered = [..folders, ..files];

        // Only rebuild Items if order actually changed
        if (!ordered.SequenceEqual(Items))
        {
            Items.Clear();
            foreach (StorageItemViewModel item in ordered)
                Items.Add(item);
        }

        // Always rebuild _playableItems from the sorted order to match Items.
        // This ensures the queue follows the same ordering as the UI, so when a user
        // finishes playing one episode, the next one in the queue is the next one on screen.
        _playableItems.Clear();
        foreach (StorageItemViewModel item in ordered)
        {
            if (item.Media != null)
                _playableItems.Add(item.Media);
        }

        _loadingTimer.Stop();
        IsLoading = false;
        IsEmpty = Items.Count == 0;

        // Leaving the page stops the loop above early, which leaves the list short.
        FolderCount = _isActive ? folders.Count : null;
    }

    private async Task FetchFolderContentAsync(StorageLibrary library)
    {
        if (library.Folders.Count <= 0)
        {
            IsEmpty = true;
            return;
        }

        if (library.Folders.Count == 1)
        {
            // StorageLibrary is always the root
            // Fetch content of the only folder if applicable
            StorageFolder folder = library.Folders[0];
            BreadcrumbLocations = [folder];
            Breadcrumbs = [folder.DisplayName];
            await FetchFolderContentAsync(folder);
        }
        else
        {
            Items.Clear();
            foreach (StorageFolder folder in library.Folders)
            {
                StorageItemViewModel item = _storageVmFactory.GetInstance(folder);
                Items.Add(item);
                await item.UpdateCaptionAsync();
            }

            IsEmpty = Items.Count == 0;
            FolderCount = Items.Count;
        }
    }

    private async void RefreshFolderContent()
    {
        await FetchContentAsync(NavData?.Parameter ?? _source);
    }
}
