namespace Screenbox.Core.Enums;

/// <summary>Which of the Videos library's folders to show.</summary>
public enum FolderFilter
{
    All,

    /// <summary>Folders with anything left to watch.</summary>
    Unwatched,

    /// <summary>Folders that have been started and have something left to watch.</summary>
    InProgress
}
