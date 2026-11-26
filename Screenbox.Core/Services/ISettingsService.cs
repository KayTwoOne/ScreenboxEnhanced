using Screenbox.Core.Enums;
using Screenbox.Core.Helpers;
using Windows.Media;

namespace Screenbox.Core.Services;

public interface ISettingsService
{
    PlayerAutoResizeOption PlayerAutoResize { get; set; }
    bool UseIndexer { get; set; }
    bool PlayerShowControls { get; set; }

    /// <summary>
    /// Gets or sets a value that indicates whether the remaining playback time
    /// should be displayed in the player.
    /// </summary>
    /// <value>
    /// <see langword="true"/> if the remaining playback time should be displayed;
    /// otherwise, <see langword="false"/>.
    /// </value>
    bool PersistentShowRemainingTime { get; set; }

    bool PlayerShowChapters { get; set; }
    int PlayerControlsHideDelay { get; set; }
    int PersistentVolume { get; set; }
    string PersistentSubtitleLanguage { get; set; }

    /// <summary>The audio language last picked in the player, as "tag,name", tried for every video.</summary>
    string PersistentAudioLanguage { get; set; }

    /// <summary>
    /// Gets or sets the size of text subtitles, as a percentage of their original size.
    /// Applies to every video and can be changed while one is playing.
    /// </summary>
    /// <value>
    /// A value from <see cref="SubtitleScaleRange.Minimum"/> to <see cref="SubtitleScaleRange.Maximum"/>;
    /// values outside that range are clamped. The default is <see cref="SubtitleScaleRange.Default"/>.
    /// </value>
    int SubtitleScale { get; set; }

    bool ShowRecent { get; set; }
    ThemeOption Theme { get; set; }
    bool EnqueueAllFilesInFolder { get; set; }
    bool RestorePlaybackPosition { get; set; }
    bool SearchRemovableStorage { get; set; }
    int MaxVolume { get; set; }
    string GlobalArguments { get; set; }
    bool AdvancedMode { get; set; }
    VideoUpscaleOption VideoUpscale { get; set; }
    bool UseMultipleInstances { get; set; }
    string LivelyActivePath { get; set; }
    MediaPlaybackAutoRepeatMode PersistentRepeatMode { get; set; }

    /// <summary>
    /// Gets or sets the access token used to retrieve the user-selected folder where
    /// video frame captures are saved via <see cref="Windows.Storage.AccessCache.StorageApplicationPermissions"/>.
    /// </summary>
    /// <value>
    /// The token of the <see cref="Windows.Storage.StorageFolder"/>, or an
    /// empty string if the default location should be used.
    /// </value>
    string FrameCaptureFolderToken { get; set; }

    /// <summary>
    /// Gets or sets a value that indicates whether the playback position should be saved
    /// and restored between sessions.
    /// </summary>
    bool PersistPlaybackPosition { get; set; }

    /// <summary>
    /// Gets or sets the rewind step duration in seconds for the media player.
    /// </summary>
    /// <value>The duration in seconds to rewind the playback. The default is <c>5</c> seconds.</value>
    int PlayerRewindStep { get; set; }

    /// <summary>
    /// Gets or sets the fast forward step duration in seconds for the media player.
    /// </summary>
    /// <value>The duration in seconds to fast forward the playback. The default is <c>5</c> seconds.</value>
    int PlayerFastForwardStep { get; set; }

    /// <summary>
    /// Gets or sets the media command invoked by a tap gesture.
    /// </summary>
    /// <value>
    /// A value of the enumeration that specifies the media command invoked by
    /// a tap gesture.
    /// </value>
    PlaybackActionKind PlayerGestureTap { get; set; }

    /// <summary>
    /// Gets or sets the media command invoked by an upward swipe gesture.
    /// </summary>
    /// <value>
    /// A value of the enumeration that specifies the media command invoked
    /// by an upward swipe gesture.
    /// </value>
    PlaybackActionKind PlayerGestureSwipeUp { get; set; }

    /// <summary>
    /// Gets or sets the media command invoked by a downward swipe gesture.
    /// </summary>
    /// <value>
    /// A value of the enumeration that specifies the media command invoked by
    /// a downward swipe gesture.
    /// </value>
    PlaybackActionKind PlayerGestureSwipeDown { get; set; }

    /// <summary>
    /// Gets or sets the media command invoked by a left swipe gesture.
    /// </summary>
    /// <value>
    /// A value of the enumeration that specifies the media command invoked by
    /// a left swipe gesture.
    /// </value>
    PlaybackActionKind PlayerGestureSwipeLeft { get; set; }

    /// <summary>
    /// Gets or sets the media command invoked by a right swipe gesture.
    /// </summary>
    /// <value>
    /// A value of the enumeration that specifies the media command invoked by
    /// a right swipe gesture.
    /// </value>
    PlaybackActionKind PlayerGestureSwipeRight { get; set; }

    /// <summary>
    /// Gets or sets a value that indicates whether vertical slide gestures
    /// (up/down) are enabled in the player.
    /// </summary>
    /// <value>
    /// <see langword="true"/> if vertical slide gestures adjust playback volume;
    /// otherwise, <see langword="false"/>.
    /// </value>
    bool PlayerGestureSlideVertical { get; set; }

    /// <summary>
    /// Gets or sets a value that indicates whether horizontal slide gestures
    /// (left/right) are enabled in the player.
    /// </summary>
    /// <value>
    /// <see langword="true"/> if horizontal slide gestures seek the playback position;
    /// otherwise, <see langword="false"/>.
    /// </value>
    bool PlayerGestureSlideHorizontal { get; set; }

    /// <summary>
    /// Gets or sets a value that indicates whether the press and hold gesture
    /// is enabled in the player.
    /// </summary>
    /// <value>
    /// <see langword="true"/> if the press and hold gesture is enabled;
    /// otherwise, <see langword="false"/>.
    /// </value>
    bool PlayerGesturePressAndHold { get; set; }

    /// <summary>
    /// Gets or sets the preferred sort order for the songs page.
    /// </summary>
    SongSortOrder PersistentSongsSortOrder { get; set; }

    /// <summary>
    /// Gets or sets the preferred sort order for the albums page.
    /// </summary>
    AlbumSortOrder PersistentAlbumsSortOrder { get; set; }

    /// <summary>
    /// Gets or sets the fraction of a media item's duration that must be played back
    /// for the item to be marked as watched.
    /// </summary>
    /// <value>A value between 0 and 1. The default is <see cref="WatchThreshold.DefaultPercent"/>.</value>
    double WatchedThresholdPercent { get; set; }

    /// <summary>
    /// Gets or sets whether online metadata scraping (AniList, Jikan, TMDB) is enabled. This is the
    /// master opt-in toggle for the whole feature: off by default, and while it is off no provider
    /// is even constructed, let alone called, for any folder.
    /// </summary>
    bool MetadataEnabled { get; set; }

    /// <summary>Gets or sets whether the AniList provider is used for online metadata scraping.</summary>
    bool MetadataUseAniList { get; set; }

    /// <summary>Gets or sets whether the Jikan (MyAnimeList) provider is used for online metadata scraping.</summary>
    bool MetadataUseJikan { get; set; }

    /// <summary>Gets or sets whether the TMDB provider is used for online metadata scraping.</summary>
    bool MetadataUseTmdb { get; set; }

    /// <summary>
    /// Gets or sets the user's own TMDB API key, required for the TMDB provider. Stored in UWP
    /// <c>LocalSettings</c>, which is not encrypted - never logged and never included in an
    /// exception message.
    /// </summary>
    string TmdbApiKey { get; set; }

    /// <summary>Gets or sets where the accent colour comes from. The default is Ember.</summary>
    AccentOption AccentMode { get; set; }

    /// <summary>
    /// Gets or sets the colour picked for <see cref="AccentOption.Custom"/>, as <c>#RRGGBB</c>. Empty until one is
    /// picked. <see cref="AccentPalette.Resolve"/> falls back to Ember when it does not parse.
    /// </summary>
    string CustomAccent { get; set; }

    /// <summary>Gets or sets the size of library tiles. The default, Medium, is the original size.</summary>
    TileSizeOption TileSize { get; set; }

    /// <summary>Gets or sets whether the accent glow is drawn behind each page. On by default.</summary>
    bool BackgroundGlow { get; set; }

    /// <summary>
    /// Gets or sets whether Discord shows what is playing. Off by default, and while it is off the Discord helper is
    /// never started and nothing listens to playback for it.
    /// </summary>
    bool DiscordEnabled { get; set; }

    /// <summary>Gets or sets whether the Other folders section of the Videos library is collapsed. Off by default.</summary>
    bool VideosOtherFoldersCollapsed { get; set; }

    /// <summary>Gets or sets whether the Other folders section of the Music library is collapsed. Off by default.</summary>
    bool MusicOtherFoldersCollapsed { get; set; }

    /// <summary>Gets or sets whether Discord shows a poster that came from the web. On by default.</summary>
    bool DiscordShowArtwork { get; set; }

    /// <summary>Gets or sets whether Discord shows the episode's own title. On by default.</summary>
    bool DiscordShowEpisodeTitle { get; set; }
}
