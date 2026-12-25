namespace Screenbox.Core.Enums;

public enum NotificationKind
{
    None,

    MusicLibraryAccessDenied,
    PicturesLibraryAccessDenied,
    VideosLibraryAccessDenied,

    InitializationFailed,
    FileOpenFailed,
    FolderAddFailed,
    MediaLoadFailed,
    SubtitleLoadFailed,
    FrameSaveFailed,

    FrameSaved,
    ClipSaved,
    ClipSaveFailed,
    ClipCannotConvert,
    ClipOverSource,
    ClipTooLongForGif,
    SubtitleAdded,
    PlaylistCreated,
    PlaylistDeleted,
    PlaylistRenamed,
    PlaylistItemsAdded,
    ShowDefaultSet,
    ShowDefaultCleared,

    ResumePosition,
    UpdateAvailable,
    ItemHidden,
    FolderWatched,
    FolderUnwatched,
    FolderOrderReset,
    UpdateReady,
    UpdateFailed,
    UpdateWaitsForClip,
    UpdateInstalled,
}
