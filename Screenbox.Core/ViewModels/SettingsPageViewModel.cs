using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using CommunityToolkit.Mvvm.Messaging.Messages;
using CommunityToolkit.WinUI;
using Microsoft.Extensions.Logging;
using Screenbox.Core.Contexts;
using Screenbox.Core.Coordinators;
using Screenbox.Core.Enums;
using Screenbox.Core.Helpers;
using Screenbox.Core.Messages;
using Screenbox.Core.Models;
using Screenbox.Core.Services;
using Windows.Devices.Enumeration;
using Windows.Storage;
using Windows.System;
using Windows.UI.Xaml;

namespace Screenbox.Core.ViewModels;

public sealed partial class SettingsPageViewModel : ObservableRecipient,
    IRecipient<SettingChangedMessage<PlayerSettingsContext, int>>,
    IRecipient<DiscordStatusChangedMessage>,
    IRecipient<PropertyChangedMessage<HiddenPaths>>,
    IRecipient<PropertyChangedMessage<VideosLibrary>>
{
    public PlayerSettingsContext PlayerSettings { get; }
    public LibrarySettingsContext LibrarySettings { get; }
    public PlaybackSettingsContext PlaybackSettings { get; }
    public GeneralSettingsContext GeneralSettings { get; }

    [ObservableProperty] public partial string Language { get; set; }
    [ObservableProperty] public partial bool ShowRecent { get; set; }

    /// <summary>
    /// Gets or sets the subtitle size as a percentage. It is a double because it binds to a slider.
    /// </summary>
    [ObservableProperty] public partial double SubtitleScale { get; set; }

    /// <summary>Gets or sets the app theme, as an index into <see cref="ThemeOptionOrder"/>.</summary>
    [ObservableProperty] public partial int Theme { get; set; }

    /// <summary>Gets or sets the accent mode, as the index of an <see cref="AccentOption"/>.</summary>
    [ObservableProperty] public partial int AccentMode { get; set; }

    /// <summary>Gets or sets the custom accent colour, as <c>#RRGGBB</c>, or empty before one is picked.</summary>
    [ObservableProperty] public partial string CustomAccent { get; set; }

    /// <summary>Gets or sets the tile size, as the index of a <see cref="TileSizeOption"/>.</summary>
    [ObservableProperty] public partial int TileSize { get; set; }

    [ObservableProperty] public partial bool BackgroundGlow { get; set; }

    /// <summary>Gets or sets the colour theme, as the index of a <see cref="ColourThemeOption"/>.</summary>
    [ObservableProperty] public partial int ColourTheme { get; set; }

    /// <summary>Gets or sets the poster shape, as the index of a <see cref="PosterShapeOption"/>.</summary>
    [ObservableProperty] public partial int PosterShape { get; set; }

    /// <summary>Gets or sets the button shape, as the index of a <see cref="ButtonShapeOption"/>.</summary>
    [ObservableProperty] public partial int ButtonShape { get; set; }

    /// <summary>Gets or sets the chosen colour theme's poster corners, as the index of a <see cref="PosterCornersOption"/>.</summary>
    [ObservableProperty] public partial int PosterCorners { get; set; }

    /// <summary>Gets or sets the play bar's look, as the index of a <see cref="Enums.PlayBarStyle"/>.</summary>
    [ObservableProperty] public partial int PlayBarStyle { get; set; }

    /// <summary>Gets or sets how large the play bar's buttons are, as the index of a <see cref="PlayBarSizeOption"/>.</summary>
    [ObservableProperty] public partial int PlayBarSize { get; set; }

    [ObservableProperty] public partial bool FollowWindowsMotion { get; set; }
    [ObservableProperty] public partial bool ReduceMotion { get; set; }
    [ObservableProperty] public partial bool SearchRemovableStorage { get; set; }
    [ObservableProperty] public partial bool AdvancedMode { get; set; }
    [ObservableProperty] public partial int VideoUpscaling { get; set; }
    [ObservableProperty] public partial string GlobalArguments { get; set; } = string.Empty;
    [ObservableProperty] public partial bool IsRelaunchRequired { get; set; }
    [ObservableProperty] public partial StorageFolder? FrameCaptureFolder { get; set; }

    [ObservableProperty] public partial bool MetadataEnabled { get; set; }

    [ObservableProperty] public partial bool MetadataUseAniList { get; set; }
    [ObservableProperty] public partial bool MetadataUseJikan { get; set; }
    [ObservableProperty] public partial bool MetadataUseTmdb { get; set; }

    // PasswordBox.Password is a real DependencyProperty on this SDK, so it binds with {x:Bind, Mode=TwoWay}.
    [ObservableProperty] public partial string TmdbApiKey { get; set; }

    /// <summary>What TMDB last said about the key, until the key changes.</summary>
    [ObservableProperty] public partial TmdbKeyState TmdbKeyState { get; set; }

    /// <summary>Gets the library scan, which runs on when this page is left.</summary>
    public MetadataScanContext MetadataScan { get; }

    /// <summary>Gets or sets whether Discord shows what is playing.</summary>
    [ObservableProperty] public partial bool DiscordEnabled { get; set; }

    /// <summary>Gets or sets whether Discord shows a poster from the web.</summary>
    [ObservableProperty] public partial bool DiscordShowArtwork { get; set; }

    /// <summary>Gets or sets whether Discord shows the episode's own title.</summary>
    [ObservableProperty] public partial bool DiscordShowEpisodeTitle { get; set; }

    /// <summary>Gets where the Discord activity stands.</summary>
    [ObservableProperty] public partial DiscordStatus DiscordConnectionStatus { get; set; }

    /// <summary>Gets or sets whether to ask for the newest version once a day.</summary>
    [ObservableProperty] public partial bool CheckForUpdates { get; set; }

    /// <summary>Gets this app's version.</summary>
    public string CurrentVersion => _updateService.CurrentVersion.ToString();

    /// <summary>Gets what is known about a newer version, and how far getting it has come.</summary>
    public UpdateContext Updates { get; }

    [ObservableProperty] public partial IReadOnlyList<StorageFolder> MusicLocations { get; set; } = [];

    [ObservableProperty] public partial IReadOnlyList<StorageFolder> VideoLocations { get; set; } = [];

    /// <summary>Gets what has been hidden from the video library, by name.</summary>
    [ObservableProperty] public partial IReadOnlyList<HiddenItem> HiddenItems { get; set; } = [];

    [ObservableProperty] public partial IReadOnlyList<StorageFolder> RemovableStorageFolders { get; set; } = [];

    public IReadOnlyList<PlayerAutoResizeOption> PlayerAutoResizeOptions { get; } = Enum.GetValues<PlayerAutoResizeOption>();

    public IReadOnlyList<int> VolumeBoostOptions { get; } = _volumeOptions;

    public IReadOnlyList<int> PlayerSeekStepOptions { get; } = new[] { 5, 10, 15, 20, 30 };

    public IReadOnlyList<int> PlayerControlsHideDelayOptions { get; } = new[] { 1, 2, 3, 4, 5 };

    public IReadOnlyList<PlaybackActionKind> GestureOptions { get; } = Enum.GetValues<PlaybackActionKind>();

    private static readonly int[] _volumeOptions = [100, 125, 150, 200];

    private readonly IFilesService _filesService;
    private readonly LibraryContext _libraryContext;
    private readonly ILibraryCoordinator _libraryCoordinator;
    private readonly IMetadataScrapeCoordinator _metadataScrapeCoordinator;
    private readonly IRecentMediaCoordinator _recentMediaCoordinator;
    private readonly DispatcherQueue _dispatcherQueue;
    private readonly DispatcherQueueTimer _storageDeviceRefreshTimer;
    private readonly DeviceWatcher? _portableStorageDeviceWatcher;
    private readonly IPlaybackProgressTracker _playbackProgressTracker;
    private readonly IDiscordPresenceService _discordPresenceService;
    private readonly IUpdateService _updateService;
    private readonly IUpdateCoordinator _updateCoordinator;
    private readonly IHiddenPathsService _hiddenPathsService;
    private readonly ILogger<SettingsPageViewModel> _logger;
    private static InitialValues? _initialValues;
    private StorageLibrary? _videosLibrary;
    private StorageLibrary? _musicLibrary;

    private record InitialValues(string GlobalArguments, bool AdvancedMode, int VideoUpscaling, string Language, int AccentMode, string CustomAccent, ThemeOption Theme, int ColourTheme, int ButtonShape, int PosterCorners)
    {
        public int ColourTheme { get; } = ColourTheme;
        public int ButtonShape { get; } = ButtonShape;
        public int PosterCorners { get; } = PosterCorners;
        public ThemeOption Theme { get; } = Theme;
        public int AccentMode { get; } = AccentMode;
        public string CustomAccent { get; } = CustomAccent;
        public string GlobalArguments { get; } = GlobalArguments;
        public bool AdvancedMode { get; } = AdvancedMode;
        public int VideoUpscaling { get; } = VideoUpscaling;
        public string Language { get; } = Language;
    }

    public SettingsPageViewModel(
        PlayerSettingsContext playerSettings,
        LibrarySettingsContext librarySettings,
        PlaybackSettingsContext playbackSettings,
        GeneralSettingsContext generalSettings,
        IFilesService filesService,
        LibraryContext libraryContext,
        MetadataScanContext metadataScan,
        ILibraryCoordinator libraryCoordinator,
        IMetadataScrapeCoordinator metadataScrapeCoordinator,
        IRecentMediaCoordinator recentMediaCoordinator,
        IPlaybackProgressTracker playbackProgressTracker,
        IDiscordPresenceService discordPresenceService,
        IUpdateService updateService,
        IUpdateCoordinator updateCoordinator,
        UpdateContext updates,
        IHiddenPathsService hiddenPathsService,
        ILogger<SettingsPageViewModel> logger)
    {
        PlayerSettings = playerSettings;
        LibrarySettings = librarySettings;
        PlaybackSettings = playbackSettings;
        GeneralSettings = generalSettings;
        _filesService = filesService;
        _libraryContext = libraryContext;
        MetadataScan = metadataScan;
        _libraryCoordinator = libraryCoordinator;
        _metadataScrapeCoordinator = metadataScrapeCoordinator;
        _recentMediaCoordinator = recentMediaCoordinator;
        _playbackProgressTracker = playbackProgressTracker;
        _discordPresenceService = discordPresenceService;
        _updateService = updateService;
        _updateCoordinator = updateCoordinator;
        Updates = updates;
        _hiddenPathsService = hiddenPathsService;
        _logger = logger;
        _dispatcherQueue = DispatcherQueue.GetForCurrentThread();
        _storageDeviceRefreshTimer = _dispatcherQueue.CreateTimer();

        if (SystemInformation.IsXbox)
        {
            _portableStorageDeviceWatcher = DeviceInformation.CreateWatcher(DeviceClass.PortableStorageDevice);
            _portableStorageDeviceWatcher.Updated += OnPortableStorageDeviceChanged;
            _portableStorageDeviceWatcher.Removed += OnPortableStorageDeviceChanged;
            _portableStorageDeviceWatcher.Start();
        }

        Messenger.Register<SettingChangedMessage<PlayerSettingsContext, int>>(this);
        Messenger.Register<DiscordStatusChangedMessage>(this);
        Messenger.Register<PropertyChangedMessage<HiddenPaths>>(this);
        UpdateHiddenItems();

        // Load values
        Language = GeneralSettings.Language;
        ShowRecent = GeneralSettings.ShowRecent;
        SearchRemovableStorage = LibrarySettings.SearchRemovableStorage;
        AdvancedMode = PlayerSettings.AdvancedMode;
        VideoUpscaling = (int)PlayerSettings.VideoUpscale;
        GlobalArguments = PlayerSettings.GlobalArguments;
        SubtitleScale = PlayerSettings.SubtitleScale;
        Theme = ThemeOptionOrder.ToIndex(GeneralSettings.Theme);
        AccentMode = (int)GeneralSettings.AccentMode;
        CustomAccent = GeneralSettings.CustomAccent;
        TileSize = (int)GeneralSettings.TileSize;
        PosterShape = (int)GeneralSettings.PosterShape;
        BackgroundGlow = GeneralSettings.BackgroundGlow;
        ColourTheme = (int)GeneralSettings.ColourTheme;
        ButtonShape = (int)GeneralSettings.ButtonShape;
        ShowPosterCorners();
        PlayBarStyle = (int)GeneralSettings.PlayBarStyle;
        PlayBarSize = (int)GeneralSettings.PlayBarSize;
        FollowWindowsMotion = GeneralSettings.FollowWindowsMotion;
        ReduceMotion = GeneralSettings.ReduceMotion;
        MetadataEnabled = LibrarySettings.MetadataEnabled;
        MetadataUseAniList = LibrarySettings.MetadataUseAniList;
        MetadataUseJikan = LibrarySettings.MetadataUseJikan;
        MetadataUseTmdb = LibrarySettings.MetadataUseTmdb;
        TmdbApiKey = LibrarySettings.TmdbApiKey;
        DiscordEnabled = GeneralSettings.DiscordEnabled;
        DiscordShowArtwork = GeneralSettings.DiscordShowArtwork;
        DiscordShowEpisodeTitle = GeneralSettings.DiscordShowEpisodeTitle;
        DiscordConnectionStatus = _discordPresenceService.Status;
        CheckForUpdates = GeneralSettings.CheckForUpdates;

        // Setting initial values for relaunch check
        _initialValues ??= new InitialValues(GlobalArguments, AdvancedMode, VideoUpscaling, Language, AccentMode, CustomAccent, GeneralSettings.Theme, ColourTheme, ButtonShape, PosterCorners);
        CheckForRelaunch();
    }

    public void Receive(PropertyChangedMessage<HiddenPaths> message) => _dispatcherQueue.TryEnqueue(UpdateHiddenItems);

    public void Receive(PropertyChangedMessage<VideosLibrary> message)
    {
        // The library has the names, and may still be loading when the page opens.
        if (HiddenItems.Count > 0 && !_libraryContext.IsLoadingVideos) _dispatcherQueue.TryEnqueue(UpdateHiddenItems);
    }

    private void UpdateHiddenItems() => HiddenItems = _libraryContext.Hidden.Paths
        .Select(DescribeHidden).OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase).ToList();

    private HiddenItem DescribeHidden(string path)
    {
        MediaViewModel? video = _libraryContext.Videos.FindVideoByLocation(path);
        string name = _libraryContext.FolderTitles.TryGetValue(path, out string? title) ? title : video?.Name ?? GetName(path);
        return new HiddenItem(path, name, GetName(Path.GetDirectoryName(path) ?? string.Empty),
            // Not in the library while its drive is unplugged.
            video is not null || FilesHelpers.IsSupported(Path.GetExtension(path)));

        // The top of a drive has no name of its own.
        static string GetName(string item) => Path.GetFileName(item) is { Length: > 0 } own ? own : item;
    }

    /// <summary>Shows a hidden file or folder in the library again.</summary>
    [RelayCommand]
    private Task ShowAgainAsync(HiddenItem item) => _hiddenPathsService.SetHiddenAsync(item.Path, false);

    partial void OnLanguageChanged(string value)
    {
        GeneralSettings.Language = value;
        CheckForRelaunch();
    }

    partial void OnShowRecentChanged(bool value)
    {
        GeneralSettings.ShowRecent = value;
    }

    partial void OnThemeChanged(int value)
    {
        // A selector reports -1 while it has nothing selected. That is never a choice to save.
        if (value < 0) return;
        GeneralSettings.Theme = ThemeOptionOrder.FromIndex(value);
        CheckForRelaunch();
    }

    partial void OnAccentModeChanged(int value)
    {
        // A selector reports -1 while it has nothing selected, and loading the page sets the stored value. Neither is a change.
        if (value < 0 || (AccentOption)value == GeneralSettings.AccentMode) return;
        GeneralSettings.AccentMode = (AccentOption)value;
        CheckForRelaunch();
    }

    partial void OnCustomAccentChanged(string value)
    {
        if (value == GeneralSettings.CustomAccent) return;
        GeneralSettings.CustomAccent = value;
        CheckForRelaunch();
    }

    partial void OnTileSizeChanged(int value)
    {
        if (value < 0) return;
        GeneralSettings.TileSize = (TileSizeOption)value;
    }

    partial void OnBackgroundGlowChanged(bool value) => GeneralSettings.BackgroundGlow = value;

    partial void OnColourThemeChanged(int value)
    {
        // As above: nothing selected, or the page loading the stored value.
        if (value < 0 || (ColourThemeOption)value == GeneralSettings.ColourTheme) return;
        GeneralSettings.ColourTheme = (ColourThemeOption)value;
        ShowPosterCorners();

        // Ember was the only default before there were themes, so it follows the theme rather than clashing with it.
        if (AccentMode == (int)AccentOption.Ember) AccentMode = (int)AccentOption.Theme;
        CheckForRelaunch();
    }

    partial void OnButtonShapeChanged(int value)
    {
        if (value < 0) return;
        GeneralSettings.ButtonShape = (ButtonShapeOption)value;
        CheckForRelaunch();
    }

    partial void OnPosterCornersChanged(int value)
    {
        if (value < 0) return;
        GeneralSettings.SetPosterCorners(GeneralSettings.ColourTheme, (PosterCornersOption)value);
        CheckForRelaunch();
    }

    /// <summary>Shows the corners the colour theme in use has, as each theme keeps its own.</summary>
    private void ShowPosterCorners() => PosterCorners = (int)GeneralSettings.GetPosterCorners(GeneralSettings.ColourTheme);

    partial void OnPosterShapeChanged(int value)
    {
        if (value < 0) return;
        GeneralSettings.PosterShape = (PosterShapeOption)value;
    }

    partial void OnPlayBarStyleChanged(int value)
    {
        if (value < 0) return;
        GeneralSettings.PlayBarStyle = (PlayBarStyle)value;
    }

    partial void OnPlayBarSizeChanged(int value)
    {
        if (value < 0) return;
        GeneralSettings.PlayBarSize = (PlayBarSizeOption)value;
    }

    partial void OnFollowWindowsMotionChanged(bool value) => GeneralSettings.FollowWindowsMotion = value;

    partial void OnReduceMotionChanged(bool value) => GeneralSettings.ReduceMotion = value;

    /// <summary>Puts the look, the play bar and the motion settings back to their defaults. The app theme is left as it is.</summary>
    [RelayCommand]
    private void ResetAppearance()
    {
        foreach (ColourThemeOption theme in Enum.GetValues<ColourThemeOption>())
        {
            GeneralSettings.SetPosterCorners(theme, ColourThemes.GetDefaultCorners(theme));
        }

        ColourTheme = (int)ColourThemeOption.Ember;
        AccentMode = (int)AccentOption.Theme;
        ShowPosterCorners();
        ButtonShape = (int)ButtonShapeOption.Standard;
        PlayBarStyle = (int)Enums.PlayBarStyle.Standard;
        PlayBarSize = (int)PlayBarSizeOption.Default;
        FollowWindowsMotion = true;
        ReduceMotion = false;
        CustomAccent = string.Empty;
        PosterShape = (int)PosterShapeOption.Portrait;
        TileSize = (int)TileSizeOption.Medium;
        BackgroundGlow = true;
    }

    /// <summary>Follows a change made with the player's slider while this page is open.</summary>
    public void Receive(SettingChangedMessage<PlayerSettingsContext, int> message)
    {
        if (message.PropertyName == nameof(PlayerSettingsContext.SubtitleScale))
        {
            SubtitleScale = message.NewValue;
        }
    }

    partial void OnSubtitleScaleChanged(double value)
    {
        // The setting already holds this value when it is being loaded or followed from elsewhere.
        int scale = SubtitleScaleRange.FromSlider(value);
        if (PlayerSettings.SubtitleScale == scale) return;
        PlayerSettings.SubtitleScale = scale;
    }

    // Each of these returns early while the constructor reads the setting in, which is not a change.
    partial void OnDiscordEnabledChanged(bool value)
    {
        if (value == GeneralSettings.DiscordEnabled) return;
        GeneralSettings.DiscordEnabled = value;
        _discordPresenceService.SetEnabled(value);
    }

    partial void OnDiscordShowArtworkChanged(bool value)
    {
        if (value == GeneralSettings.DiscordShowArtwork) return;
        GeneralSettings.DiscordShowArtwork = value;
        _discordPresenceService.Refresh();
    }

    partial void OnDiscordShowEpisodeTitleChanged(bool value)
    {
        if (value == GeneralSettings.DiscordShowEpisodeTitle) return;
        GeneralSettings.DiscordShowEpisodeTitle = value;
        _discordPresenceService.Refresh();
    }

    partial void OnCheckForUpdatesChanged(bool value) => GeneralSettings.CheckForUpdates = value;

    /// <summary>Does what the update button says: asks, downloads, stops the download or opens the download page.</summary>
    public async Task ContinueUpdateAsync()
    {
        switch (Updates.State)
        {
            case UpdateState.Downloading:
                _updateCoordinator.CancelDownload();
                break;
            case UpdateState.Available or UpdateState.DownloadInterrupted or UpdateState.DownloadDamaged
                or UpdateState.DownloadTooLarge or UpdateState.InstallFailed:
                // What was found may be old by now: a newer version, a file that was replaced, or no release at all.
                await _updateCoordinator.CheckAsync();
                if (Updates.State is not UpdateState.Available) break;
                await (Updates.Megabytes > 0 ? _updateCoordinator.DownloadAsync() : OpenDownloadPageAsync());
                break;
            default:
                await _updateCoordinator.CheckAsync();
                break;
        }
    }

    /// <summary>Opens the newest version's page on GitHub.</summary>
    public Task OpenDownloadPageAsync() => Launcher.LaunchUriAsync(UpdateService.ReleasePage).AsTask();

    /// <summary>Installs the downloaded version, which closes the app.</summary>
    public Task InstallUpdateAsync() => _updateCoordinator.InstallAsync();

    /// <summary>Follows the Discord helper's status, which arrives on a background thread.</summary>
    public void Receive(DiscordStatusChangedMessage message)
    {
        _dispatcherQueue.TryEnqueue(() => DiscordConnectionStatus = message.Value);
    }

    partial void OnMetadataEnabledChanged(bool value)
    {
        LibrarySettings.MetadataEnabled = value;

        // Off means nothing more is looked up, and a running scan's Stop button is disabled along with its card.
        if (!value) MetadataScan.Stop();
    }

    partial void OnMetadataUseAniListChanged(bool value) => LibrarySettings.MetadataUseAniList = value;

    partial void OnMetadataUseJikanChanged(bool value) => LibrarySettings.MetadataUseJikan = value;

    partial void OnMetadataUseTmdbChanged(bool value)
    {
        LibrarySettings.MetadataUseTmdb = value;
        CheckTmdbKeyCommand.NotifyCanExecuteChanged();
    }

    // Stored in unencrypted LocalSettings by design (a read-only TMDB key), but never logged or put in an exception message.
    partial void OnTmdbApiKeyChanged(string value)
    {
        LibrarySettings.TmdbApiKey = value.Trim();
        TmdbKeyState = TmdbKeyState.Unknown;
        CheckTmdbKeyCommand.NotifyCanExecuteChanged();
    }

    private bool CanCheckTmdbKey => MetadataUseTmdb && !string.IsNullOrWhiteSpace(TmdbApiKey);

    [RelayCommand(CanExecute = nameof(CanCheckTmdbKey))]
    private async Task CheckTmdbKeyAsync()
    {
        string asked = LibrarySettings.TmdbApiKey;
        TmdbKeyState = TmdbKeyState.Unknown;
        TmdbKeyState state = await _metadataScrapeCoordinator.CheckTmdbKeyAsync(CancellationToken.None);

        // The answer is about the key that was sent, not one typed since.
        if (asked == LibrarySettings.TmdbApiKey) TmdbKeyState = state;
    }

    partial void OnSearchRemovableStorageChanged(bool value)
    {
        LibrarySettings.SearchRemovableStorage = value;
        if (SystemInformation.IsXbox && RemovableStorageFolders.Count > 0)
        {
            _dispatcherQueue.TryEnqueue(async () => await RefreshLibrariesAsync());
        }
    }

    partial void OnAdvancedModeChanged(bool value)
    {
        PlayerSettings.AdvancedMode = value;
        CheckForRelaunch();
    }

    partial void OnVideoUpscalingChanged(int value)
    {
        PlayerSettings.VideoUpscale = (VideoUpscaleOption)value;
        CheckForRelaunch();
    }

    partial void OnGlobalArgumentsChanged(string value)
    {
        string sanitized = VlcArgumentHelper.SanitizeArguments(value);
        if (sanitized != value)
        {
            GlobalArguments = sanitized;
            return;
        }

        PlayerSettings.GlobalArguments = sanitized;
        CheckForRelaunch();
    }

    [RelayCommand]
    private async Task RefreshLibrariesAsync()
    {
        await Task.WhenAll(RefreshMusicLibrary(), RefreshVideosLibrary());
    }

    [RelayCommand]
    private async Task AddVideosFolderAsync()
    {
        if (_videosLibrary == null) return;
        await _videosLibrary.RequestAddFolderAsync();
    }

    [RelayCommand]
    private async Task RemoveVideosFolderAsync(StorageFolder folder)
    {
        if (_videosLibrary == null) return;
        try
        {
            await _videosLibrary.RequestRemoveFolderAsync(folder);
        }
        catch (Exception)
        {
            // System.Exception: The remote procedure call was cancelled.
            // pass
        }
    }

    [RelayCommand]
    private async Task AddMusicFolderAsync()
    {
        if (_musicLibrary == null) return;
        await _musicLibrary.RequestAddFolderAsync();
    }

    [RelayCommand]
    private async Task RemoveMusicFolderAsync(StorageFolder folder)
    {
        if (_musicLibrary == null) return;
        try
        {
            await _musicLibrary.RequestRemoveFolderAsync(folder);
        }
        catch (Exception)
        {
            // System.Exception: The remote procedure call was cancelled.
            // pass
        }
    }

    [RelayCommand]
    private async Task ChangeFrameCaptureLocationAsync()
    {
        StorageFolder? folder = await _filesService.PickFolderAsync();
        if (folder is null) return;

        PlayerSettings.FrameCaptureFolderToken =
            _filesService.SetFrameCaptureFolder(folder, PlayerSettings.FrameCaptureFolderToken);
        FrameCaptureFolder = folder;
    }

    [RelayCommand]
    private async Task OpenFrameCaptureFolderAsync()
    {
        try
        {
            await LoadFrameCaptureFolderAsync();
            if (FrameCaptureFolder is not null)
            {
                await _filesService.OpenFolderAsync(FrameCaptureFolder);
            }
        }
        catch (Exception e)
        {
            _logger.LogError(e, "Failed to open the frame capture folder.");
        }
    }

    [RelayCommand]
    private async Task ClearRecentHistory()
    {
        await _recentMediaCoordinator.ClearAsync();
    }

    [RelayCommand]
    private async Task ClearPlaybackPositionHistoryAsync()
    {
        try
        {
            _playbackProgressTracker.ClearAll();
            await _playbackProgressTracker.SaveToDiskAsync();
        }
        catch (Exception)
        {
            // pass
        }
    }

    /// <summary>
    /// Turns online posters on as the first run's steps were left. A key alone says that TMDB is wanted. With neither
    /// chosen nothing changes, so turning them on later in Settings still finds every source as it was.
    /// </summary>
    public void ChooseMetadataSources(bool useAnimeSources, string tmdbKey)
    {
        tmdbKey = tmdbKey.Trim();
        if (!useAnimeSources && tmdbKey.Length == 0) return;
        MetadataUseAniList = useAnimeSources;
        MetadataUseJikan = useAnimeSources;
        MetadataUseTmdb = tmdbKey.Length > 0;
        if (tmdbKey.Length > 0) TmdbApiKey = tmdbKey;
        MetadataEnabled = true;
    }

    /// <summary>Counts the videos read so far in one of the library's folders.</summary>
    public int CountVideos(StorageFolder folder)
    {
        string prefix = folder.Path.TrimEnd('\\') + '\\';
        return _libraryContext.Videos.Videos.Count(video => video.Location.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Looks for posters after the first run's steps, once the folders just added have been read.</summary>
    public async Task ScanNewLibraryAsync()
    {
        while (_libraryContext.IsLoadingVideos) await Task.Delay(500);
        if (MetadataEnabled && !MetadataScan.IsScanning && _libraryContext.Videos.Videos.Count > 0) ToggleLibraryScan();
    }

    /// <summary>Starts the library scan, or stops the one that is running, whichever page started it.</summary>
    public async void ToggleLibraryScan()
    {
        if (MetadataScan.IsScanning)
        {
            MetadataScan.Stop();
            return;
        }

        // async void: nothing may escape from here, or the app ends with no crash log.
        try
        {
            // The scan outlives this page, so it reports to the context and not to this view model.
            MetadataScanContext scan = MetadataScan;
            await _metadataScrapeCoordinator.ScrapeLibraryAsync(
                new Progress<MetadataScanProgress>(value => scan.Progress = value), scan.Begin());
        }
        catch (OperationCanceledException)
        {
            // Stopped by the user.
        }
        catch (Exception e)
        {
            _logger.LogError(e, "Online metadata library scan failed.");
        }
        finally
        {
            MetadataScan.End();
        }
    }

    public void OnNavigatedFrom()
    {
        if (SystemInformation.IsXbox)
            _portableStorageDeviceWatcher?.Stop();
    }

    public async Task LoadLibraryLocations()
    {
        if (_videosLibrary == null)
        {
            _videosLibrary = _libraryContext.VideosStorageLibrary;
            if (_videosLibrary != null)
            {
                _videosLibrary.DefinitionChanged += LibraryOnDefinitionChanged;
            }
        }

        if (_musicLibrary == null)
        {
            _musicLibrary = _libraryContext.MusicStorageLibrary;
            if (_musicLibrary != null)
            {
                _musicLibrary.DefinitionChanged += LibraryOnDefinitionChanged;
            }
        }

        UpdateLibraryLocations();
        await UpdateRemovableStorageFoldersAsync();
    }

    public async Task LoadFrameCaptureFolderAsync()
    {
        try
        {
            FrameCaptureFolder = await _filesService.GetFrameCaptureFolderAsync(PlayerSettings.FrameCaptureFolderToken);
        }
        catch (Exception e)
        {
            _logger.LogError(e, "Failed to load the frame capture folder.");
        }
    }

    private void LibraryOnDefinitionChanged(StorageLibrary sender, object args)
    {
        _dispatcherQueue.TryEnqueue(UpdateLibraryLocations);
    }

    private void OnPortableStorageDeviceChanged(DeviceWatcher sender, DeviceInformationUpdate args)
    {
        async void RefreshAction() => await UpdateRemovableStorageFoldersAsync();
        _storageDeviceRefreshTimer.Debounce(RefreshAction, TimeSpan.FromMilliseconds(500));
    }

    private void UpdateLibraryLocations()
    {
        if (_videosLibrary != null)
        {
            VideoLocations = _videosLibrary.Folders.ToArray();
        }

        if (_musicLibrary != null)
        {
            MusicLocations = _musicLibrary.Folders.ToArray();
        }
    }

    private async Task UpdateRemovableStorageFoldersAsync()
    {
        if (SystemInformation.IsXbox)
        {
            if (SystemInformation.IsKnownFolderRequestAccessSupported)
            {
                var accessStatus = await KnownFolders.RequestAccessAsync(KnownFolderId.RemovableDevices);
                if (accessStatus != KnownFoldersAccessStatus.Allowed)
                {
                    RemovableStorageFolders = [];
                    return;
                }
            }

            RemovableStorageFolders = (await KnownFolders.RemovableDevices.GetFoldersAsync()).ToArray();
        }
    }

    private async Task RefreshMusicLibrary()
    {
        try
        {
            await _libraryCoordinator.FetchMusicAsync(false);
        }
        catch (UnauthorizedAccessException)
        {
            Messenger.Send(new NotificationMessage(NotificationLevel.Error, NotificationKind.MusicLibraryAccessDenied));
        }
        catch (Exception e)
        {
            Messenger.Send(new NotificationMessage(NotificationLevel.Error, NotificationKind.None, message: e.Message));
            _logger.LogError(e, "Failed to refresh the music library from settings.");
        }
    }

    private async Task RefreshVideosLibrary()
    {
        try
        {
            await _libraryCoordinator.FetchVideosAsync(false);
        }
        catch (UnauthorizedAccessException)
        {
            Messenger.Send(new NotificationMessage(NotificationLevel.Error, NotificationKind.VideosLibraryAccessDenied));
        }
        catch (Exception e)
        {
            Messenger.Send(new NotificationMessage(NotificationLevel.Error, NotificationKind.None, message: e.Message));
            _logger.LogError(e, "Failed to refresh the videos library from settings.");
        }
    }

    private void CheckForRelaunch()
    {
        if (_initialValues == null) return;

        // Check if upscaling mode has been changed
        bool upscalingChanged = _initialValues.VideoUpscaling != VideoUpscaling;

        // Check if app language has been changed
        bool languageChanged = _initialValues.Language != Language;

        // Check if global arguments have been changed
        bool argsChanged = _initialValues.GlobalArguments != GlobalArguments;

        // Check if advanced mode has been changed
        bool modeChanged = _initialValues.AdvancedMode != AdvancedMode;

        // Check if there are any global arguments set
        bool hasArgs = GlobalArguments.Length > 0;

        // Check if advanced mode is on, and if global arguments are set
        bool whenOn = modeChanged && AdvancedMode && hasArgs;

        // Check if advanced mode is off, and if global arguments are set or have been removed
        bool whenOff = modeChanged && !AdvancedMode && ((!hasArgs && argsChanged) || hasArgs);

        // Require relaunch when advanced mode is on and global arguments have been changed
        bool whenOnAndChanged = AdvancedMode && argsChanged;

        // WinUI's controls keep the accent they started with, so only a restart finishes an accent change
        bool accentChanged = GetAccentSource(_initialValues.AccentMode, _initialValues.ColourTheme) != GetAccentSource(AccentMode, ColourTheme) ||
                             (AccentMode == (int)AccentOption.Custom && _initialValues.CustomAccent != CustomAccent);

        // Ultra dark's colours are written at start-up, so only a restart moves into or out of it
        bool ultraDarkChanged = (_initialValues.Theme == ThemeOption.UltraDark) != (GeneralSettings.Theme == ThemeOption.UltraDark);

        // WinUI's controls keep the colours and corners they started with too
        bool lookChanged = _initialValues.ColourTheme != ColourTheme || _initialValues.ButtonShape != ButtonShape || _initialValues.PosterCorners != PosterCorners;

        // Combine everything
        IsRelaunchRequired = upscalingChanged || languageChanged || whenOn || whenOff || whenOnAndChanged || accentChanged || ultraDarkChanged || lookChanged;
    }

    /// <summary>On the Ember theme, On theme and Ember are the same accent.</summary>
    private static int GetAccentSource(int accentMode, int colourTheme) =>
        accentMode == (int)AccentOption.Ember && colourTheme == (int)ColourThemeOption.Ember ? (int)AccentOption.Theme : accentMode;
}
