namespace Screenbox.Core.Models;

/// <summary>How far a library scan has got.</summary>
/// <param name="Folder">The folder being checked, counting from one.</param>
/// <param name="FolderCount">How many folders the scan checks.</param>
/// <param name="Title">The name of what is being checked.</param>
/// <param name="IsFindingPoster">Whether it has been recognised and its poster is being fetched.</param>
public readonly record struct MetadataScanProgress(int Folder, int FolderCount, string Title = "", bool IsFindingPoster = false);
