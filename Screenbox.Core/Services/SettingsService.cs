using System;
using System.Linq;
using Screenbox.Core.Enums;
using Screenbox.Core.Helpers;
using Windows.Foundation.Collections;
using Windows.Media;
using Windows.Storage;

namespace Screenbox.Core.Services;

public sealed class SettingsService : ISettingsService
{
    private readonly IPropertySet _storage;

    private const string GeneralThemeKey = "General/Theme";
    private const string PlayerAutoResizeKey = "Player/AutoResize";
    private const string PlayerShowControlsKey = "Player/ShowControls";
    private const string PlayerControlsHideDelayKey = "Player/ControlsHideDelay";
    private const string PlayerLivelyPathKey = "Player/Lively/Path";
    private const string LibrariesUseIndexerKey = "Libraries/UseIndexer";
    private const string LibrariesSearchRemovableStorageKey = "Libraries/SearchRemovableStorage";
    private const string GeneralShowRecent = "General/ShowRecent";
    private const string GeneralEnqueueAllInFolder = "General/EnqueueAllInFolder";
    private const string GeneralFrameCaptureFolderTokenKey = "General/FrameCaptureFolderToken";
    private const string GeneralRestorePlaybackPosition = "General/RestorePlaybackPosition";
    private const string AdvancedModeKey = "Advanced/IsEnabled";
    private const string AdvancedVideoUpscaleKey = "Advanced/VideoUpscale";
    private const string AdvancedMultipleInstancesKey = "Advanced/MultipleInstances";
    private const string GlobalArgumentsKey = "Values/GlobalArguments";
    private const string PersistentVolumeKey = "Values/Volume";
    private const string MaxVolumeKey = "Values/MaxVolume";
    private const string PersistentRepeatModeKey = "Values/RepeatMode";
    private const string PersistentSubtitleLanguageKey = "Values/SubtitleLanguage";
    private const string PersistentAudioLanguageKey = "Values/AudioLanguage";
    private const string PersistentShowRemainingTimeKey = "Values/ShowRemainingTime";
    private const string PersistentSongsSortOrderKey = "Values/Songs/SortOrder";
    private const string PersistentAlbumsSortOrderKey = "Values/Albums/SortOrder";
    private const string PlayerShowChaptersKey = "Player/ShowChapters";
    private const string PrivacyPersistPlaybackPosition = "Privacy/PersistPlaybackPosition";

    private const string PlayerRewindStepKey = "Player/RewindStep";
    private const string PlayerFastForwardStepKey = "Player/FastForwardStep";
    private const string PlayerGestureTapKey = "Player/Gesture/Tap";
    private const string PlayerGestureSwipeUpKey = "Player/Gesture/SwipeUp";
    private const string PlayerGestureSwipeDownKey = "Player/Gesture/SwipeDown";
    private const string PlayerGestureSwipeLeftKey = "Player/Gesture/SwipeLeft";
    private const string PlayerGestureSwipeRightKey = "Player/Gesture/SwipeRight";
    private const string PlayerGestureSlideVerticalKey = "Player/Gesture/SlideVertical";
    private const string PlayerGestureSlideHorizontalKey = "Player/Gesture/SlideHorizontal";
    private const string PlayerGesturePressAndHoldKey = "Player/Gesture/PressAndHold";
    private const string PlayerWatchedThresholdPercentKey = "Player/WatchedThresholdPercent";
    private const string PlayerSubtitleScaleKey = "Player/SubtitleScale";
    private const string MetadataEnabledKey = "Metadata/Enabled";
    private const string MetadataUseAniListKey = "Metadata/UseAniList";
    private const string MetadataUseJikanKey = "Metadata/UseJikan";
    private const string MetadataUseTmdbKey = "Metadata/UseTmdb";
    private const string MetadataTmdbApiKeyKey = "Metadata/TmdbApiKey";
    private const string AppearanceAccentModeKey = "Appearance/AccentMode";
    private const string AppearanceCustomAccentKey = "Appearance/CustomAccent";
    private const string AppearanceTileSizeKey = "Appearance/TileSize";
    private const string AppearanceBackgroundGlowKey = "Appearance/BackgroundGlow";
    private const string DiscordEnabledKey = "Discord/Enabled";
    private const string VideosOtherFoldersCollapsedKey = "Videos/OtherFoldersCollapsed";
    private const string MusicOtherFoldersCollapsedKey = "Music/OtherFoldersCollapsed";
    private const string DiscordShowArtworkKey = "Discord/ShowArtwork";
    private const string DiscordShowEpisodeTitleKey = "Discord/ShowEpisodeTitle";

    public bool UseIndexer
    {
        get => GetValue<bool>(LibrariesUseIndexerKey);
        set => SetValue(LibrariesUseIndexerKey, value);
    }

    public ThemeOption Theme
    {
        get => (ThemeOption)GetValue<int>(GeneralThemeKey);
        set => SetValue(GeneralThemeKey, (int)value);
    }

    public PlayerAutoResizeOption PlayerAutoResize
    {
        get => (PlayerAutoResizeOption)GetValue<int>(PlayerAutoResizeKey);
        set => SetValue(PlayerAutoResizeKey, (int)value);
    }

    public int PersistentVolume
    {
        get => GetValue<int>(PersistentVolumeKey);
        set => SetValue(PersistentVolumeKey, value);
    }

    public string PersistentSubtitleLanguage
    {
        get => GetValue<string>(PersistentSubtitleLanguageKey) ?? string.Empty;
        set => SetValue(PersistentSubtitleLanguageKey, value);
    }

    public string PersistentAudioLanguage
    {
        get => GetValue<string>(PersistentAudioLanguageKey) ?? string.Empty;
        set => SetValue(PersistentAudioLanguageKey, value);
    }

    public int MaxVolume
    {
        get => GetValue<int>(MaxVolumeKey);
        set => SetValue(MaxVolumeKey, value);
    }

    public bool ShowRecent
    {
        get => GetValue<bool>(GeneralShowRecent);
        set => SetValue(GeneralShowRecent, value);
    }

    public bool EnqueueAllFilesInFolder
    {
        get => GetValue<bool>(GeneralEnqueueAllInFolder);
        set => SetValue(GeneralEnqueueAllInFolder, value);
    }

    public string FrameCaptureFolderToken
    {
        get => GetValue<string>(GeneralFrameCaptureFolderTokenKey) ?? string.Empty;
        set => SetValue(GeneralFrameCaptureFolderTokenKey, value);
    }

    public bool RestorePlaybackPosition
    {
        get => GetValue<bool>(GeneralRestorePlaybackPosition);
        set => SetValue(GeneralRestorePlaybackPosition, value);
    }

    public bool PlayerShowControls
    {
        get => GetValue<bool>(PlayerShowControlsKey);
        set => SetValue(PlayerShowControlsKey, value);
    }

    public int PlayerControlsHideDelay
    {
        get => GetValue<int>(PlayerControlsHideDelayKey);
        set => SetValue(PlayerControlsHideDelayKey, value);
    }

    public bool SearchRemovableStorage
    {
        get => GetValue<bool>(LibrariesSearchRemovableStorageKey);
        set => SetValue(LibrariesSearchRemovableStorageKey, value);
    }

    public MediaPlaybackAutoRepeatMode PersistentRepeatMode
    {
        get => (MediaPlaybackAutoRepeatMode)GetValue<int>(PersistentRepeatModeKey);
        set => SetValue(PersistentRepeatModeKey, (int)value);
    }

    public string GlobalArguments
    {
        get => GetValue<string>(GlobalArgumentsKey) ?? string.Empty;
        set => SetValue(GlobalArgumentsKey, SanitizeArguments(value));
    }

    public bool AdvancedMode
    {
        get => GetValue<bool>(AdvancedModeKey);
        set => SetValue(AdvancedModeKey, value);
    }

    public VideoUpscaleOption VideoUpscale
    {
        get => (VideoUpscaleOption)GetValue<int>(AdvancedVideoUpscaleKey);
        set => SetValue(AdvancedVideoUpscaleKey, (int)value);
    }

    public bool UseMultipleInstances
    {
        get => GetValue<bool>(AdvancedMultipleInstancesKey);
        set => SetValue(AdvancedMultipleInstancesKey, value);
    }

    public string LivelyActivePath
    {
        get => GetValue<string>(PlayerLivelyPathKey) ?? string.Empty;
        set => SetValue(PlayerLivelyPathKey, value);
    }

    public bool PersistentShowRemainingTime
    {
        get => GetValue<bool>(PersistentShowRemainingTimeKey);
        set => SetValue(PersistentShowRemainingTimeKey, value);
    }

    public bool PlayerShowChapters
    {
        get => GetValue<bool>(PlayerShowChaptersKey);
        set => SetValue(PlayerShowChaptersKey, value);
    }

    public bool PersistPlaybackPosition
    {
        get => GetValue<bool>(PrivacyPersistPlaybackPosition);
        set => SetValue(PrivacyPersistPlaybackPosition, value);
    }

    public int PlayerRewindStep
    {
        get => GetValue<int>(PlayerRewindStepKey);
        set => SetValue(PlayerRewindStepKey, value);
    }

    public int PlayerFastForwardStep
    {
        get => GetValue<int>(PlayerFastForwardStepKey);
        set => SetValue(PlayerFastForwardStepKey, value);
    }

    public PlaybackActionKind PlayerGestureTap
    {
        get => (PlaybackActionKind)GetValue<int>(PlayerGestureTapKey);
        set => SetValue(PlayerGestureTapKey, (int)value);
    }

    public PlaybackActionKind PlayerGestureSwipeUp
    {
        get => (PlaybackActionKind)GetValue<int>(PlayerGestureSwipeUpKey);
        set => SetValue(PlayerGestureSwipeUpKey, (int)value);
    }

    public PlaybackActionKind PlayerGestureSwipeDown
    {
        get => (PlaybackActionKind)GetValue<int>(PlayerGestureSwipeDownKey);
        set => SetValue(PlayerGestureSwipeDownKey, (int)value);
    }

    public PlaybackActionKind PlayerGestureSwipeLeft
    {
        get => (PlaybackActionKind)GetValue<int>(PlayerGestureSwipeLeftKey);
        set => SetValue(PlayerGestureSwipeLeftKey, (int)value);
    }

    public PlaybackActionKind PlayerGestureSwipeRight
    {
        get => (PlaybackActionKind)GetValue<int>(PlayerGestureSwipeRightKey);
        set => SetValue(PlayerGestureSwipeRightKey, (int)value);
    }

    public bool PlayerGestureSlideVertical
    {
        get => GetValue<bool>(PlayerGestureSlideVerticalKey);
        set => SetValue(PlayerGestureSlideVerticalKey, value);
    }

    public bool PlayerGestureSlideHorizontal
    {
        get => GetValue<bool>(PlayerGestureSlideHorizontalKey);
        set => SetValue(PlayerGestureSlideHorizontalKey, value);
    }

    public bool PlayerGesturePressAndHold
    {
        get => GetValue<bool>(PlayerGesturePressAndHoldKey);
        set => SetValue(PlayerGesturePressAndHoldKey, value);
    }

    public SongSortOrder PersistentSongsSortOrder
    {
        get => (SongSortOrder)GetValue<int>(PersistentSongsSortOrderKey);
        set => SetValue(PersistentSongsSortOrderKey, (int)value);
    }

    public AlbumSortOrder PersistentAlbumsSortOrder
    {
        get => (AlbumSortOrder)GetValue<int>(PersistentAlbumsSortOrderKey);
        set => SetValue(PersistentAlbumsSortOrderKey, (int)value);
    }

    public double WatchedThresholdPercent
    {
        get => GetValue<double>(PlayerWatchedThresholdPercentKey);
        set => SetValue(PlayerWatchedThresholdPercentKey, value);
    }

    public int SubtitleScale
    {
        // Clamped on the way out as well, in case the stored value came from elsewhere.
        get => SubtitleScaleRange.Clamp(GetValue<int>(PlayerSubtitleScaleKey));
        set => SetValue(PlayerSubtitleScaleKey, SubtitleScaleRange.Clamp(value));
    }

    public bool MetadataEnabled
    {
        get => GetValue<bool>(MetadataEnabledKey);
        set => SetValue(MetadataEnabledKey, value);
    }

    public bool MetadataUseAniList
    {
        get => GetValue<bool>(MetadataUseAniListKey);
        set => SetValue(MetadataUseAniListKey, value);
    }

    public bool MetadataUseJikan
    {
        get => GetValue<bool>(MetadataUseJikanKey);
        set => SetValue(MetadataUseJikanKey, value);
    }

    public bool MetadataUseTmdb
    {
        get => GetValue<bool>(MetadataUseTmdbKey);
        set => SetValue(MetadataUseTmdbKey, value);
    }

    public string TmdbApiKey
    {
        get => GetValue<string>(MetadataTmdbApiKeyKey) ?? string.Empty;
        set => SetValue(MetadataTmdbApiKeyKey, value);
    }

    public AccentOption AccentMode
    {
        get => (AccentOption)GetValue<int>(AppearanceAccentModeKey);
        set => SetValue(AppearanceAccentModeKey, (int)value);
    }

    public string CustomAccent
    {
        get => GetValue<string>(AppearanceCustomAccentKey) ?? string.Empty;
        set => SetValue(AppearanceCustomAccentKey, value);
    }

    public TileSizeOption TileSize
    {
        get => (TileSizeOption)GetValue<int>(AppearanceTileSizeKey);
        set => SetValue(AppearanceTileSizeKey, (int)value);
    }

    public bool BackgroundGlow
    {
        get => GetValue<bool>(AppearanceBackgroundGlowKey);
        set => SetValue(AppearanceBackgroundGlowKey, value);
    }

    public bool DiscordEnabled
    {
        get => GetValue<bool>(DiscordEnabledKey);
        set => SetValue(DiscordEnabledKey, value);
    }

    public bool VideosOtherFoldersCollapsed
    {
        get => GetValue<bool>(VideosOtherFoldersCollapsedKey);
        set => SetValue(VideosOtherFoldersCollapsedKey, value);
    }

    public bool MusicOtherFoldersCollapsed
    {
        get => GetValue<bool>(MusicOtherFoldersCollapsedKey);
        set => SetValue(MusicOtherFoldersCollapsedKey, value);
    }

    public bool DiscordShowArtwork
    {
        get => GetValue<bool>(DiscordShowArtworkKey);
        set => SetValue(DiscordShowArtworkKey, value);
    }

    public bool DiscordShowEpisodeTitle
    {
        get => GetValue<bool>(DiscordShowEpisodeTitleKey);
        set => SetValue(DiscordShowEpisodeTitleKey, value);
    }

    public SettingsService() : this(ApplicationData.Current.LocalSettings.Values)
    {
    }

    /// <summary>Reads and writes <paramref name="storage"/>, so the tests can run without a packaged app.</summary>
    internal SettingsService(IPropertySet storage)
    {
        _storage = storage;
        SetDefault(PlayerAutoResizeKey, (int)PlayerAutoResizeOption.Never);
        SetDefault(PlayerShowControlsKey, true);
        SetDefault(PlayerControlsHideDelayKey, 3);
        SetDefault(PersistentVolumeKey, 100);
        SetDefault(MaxVolumeKey, 100);
        SetDefault(LibrariesUseIndexerKey, true);
        SetDefault(LibrariesSearchRemovableStorageKey, true);
        SetDefault(GeneralFrameCaptureFolderTokenKey, string.Empty);
        SetDefault(GeneralShowRecent, true);
        SetDefault(PersistentRepeatModeKey, (int)MediaPlaybackAutoRepeatMode.None);
        SetDefault(AdvancedModeKey, false);
        SetDefault(AdvancedVideoUpscaleKey, (int)VideoUpscaleOption.Linear);
        SetDefault(AdvancedMultipleInstancesKey, false);
        SetDefault(GlobalArgumentsKey, string.Empty);
        SetDefault(PersistentShowRemainingTimeKey, false);
        SetDefault(PersistentSongsSortOrderKey, (int)SongSortOrder.Title);
        SetDefault(PersistentAlbumsSortOrderKey, (int)AlbumSortOrder.Title);
        SetDefault(PlayerShowChaptersKey, true);
        SetDefault(PrivacyPersistPlaybackPosition, true);
        SetDefault(PlayerRewindStepKey, 5);
        SetDefault(PlayerFastForwardStepKey, 5);
        SetDefault(PlayerGestureTapKey, (int)PlaybackActionKind.PlayPause);
        SetDefault(PlayerGestureSwipeUpKey, (int)PlaybackActionKind.IncreaseVolume);
        SetDefault(PlayerGestureSwipeDownKey, (int)PlaybackActionKind.DecreaseVolume);
        SetDefault(PlayerGestureSwipeLeftKey, (int)PlaybackActionKind.Rewind);
        SetDefault(PlayerGestureSwipeRightKey, (int)PlaybackActionKind.FastForward);
        SetDefault(PlayerGestureSlideVerticalKey, true);
        SetDefault(PlayerGestureSlideHorizontalKey, true);
        SetDefault(PlayerGesturePressAndHoldKey, true);
        SetDefault(PlayerWatchedThresholdPercentKey, WatchThreshold.DefaultPercent);
        SetDefault(PlayerSubtitleScaleKey, SubtitleScaleRange.Default);
        SetDefault(MetadataEnabledKey, false);        // the opt-in guarantee, in one line
        SetDefault(MetadataUseAniListKey, false);
        SetDefault(MetadataUseJikanKey, false);
        SetDefault(MetadataUseTmdbKey, false);
        SetDefault(MetadataTmdbApiKeyKey, string.Empty);
        SetDefault(AppearanceAccentModeKey, (int)AccentOption.Ember);
        SetDefault(AppearanceCustomAccentKey, string.Empty);
        SetDefault(AppearanceTileSizeKey, (int)TileSizeOption.Medium);
        SetDefault(AppearanceBackgroundGlowKey, true);
        SetDefault(VideosOtherFoldersCollapsedKey, false);
        SetDefault(MusicOtherFoldersCollapsedKey, false);
        SetDefault(DiscordEnabledKey, false);         // opt-in, like online metadata
        SetDefault(DiscordShowArtworkKey, true);
        SetDefault(DiscordShowEpisodeTitleKey, true);

        // Device family specific overrides
        if (SystemInformation.IsXbox)
        {
            SetValue(PlayerShowControlsKey, true);
            SetValue(PlayerGestureTapKey, (int)PlaybackActionKind.None);
            SetValue(PlayerGestureSwipeUpKey, (int)PlaybackActionKind.None);
            SetValue(PlayerGestureSwipeDownKey, (int)PlaybackActionKind.None);
            SetValue(PlayerGestureSwipeLeftKey, (int)PlaybackActionKind.None);
            SetValue(PlayerGestureSwipeRightKey, (int)PlaybackActionKind.None);
            SetValue(PlayerGestureSlideVerticalKey, false);
            SetValue(PlayerGestureSlideHorizontalKey, false);
            SetValue(PlayerGesturePressAndHoldKey, false);
        }
    }

    private T? GetValue<T>(string key)
    {
        if (_storage.TryGetValue(key, out object? value))
        {
            return (T)value;
        }

        return default;
    }

    private void SetValue<T>(string key, T value)
    {
        _storage[key] = value;
    }

    private void SetDefault<T>(string key, T value)
    {
        if (_storage.ContainsKey(key) && _storage[key] is T) return;
        _storage[key] = value;
    }

    private static string SanitizeArguments(string raw)
    {
        string[] args = raw.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(s => s.StartsWith('-') && s != "--").ToArray();
        return string.Join(' ', args);
    }
}
