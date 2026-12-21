using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using Screenbox.Core.Models;

namespace Screenbox.Core.ViewModels;

/// <summary>
/// One section of the Videos library root. The collection holds what the grid shows, which is nothing while the
/// section is collapsed; <see cref="Folders"/> always holds everything in it.
/// </summary>
public sealed partial class FolderCategoryGroup : ObservableCollection<StorageItemViewModel>
{
    /// <summary>Gets the category's id, or null for Other folders.</summary>
    public string? Id { get; }

    /// <summary>Gets the category's name, or an empty string for Other folders, whose name the view supplies.</summary>
    public string Name { get; }

    public bool IsOther => Id is null;

    public IReadOnlyList<StorageItemViewModel> Folders { get; private set; }

    /// <summary>Gets how many folders the section holds, not counting loose files such as songs at a library's root.</summary>
    public int FolderCount { get; private set; }

    /// <summary>Gets how many loose files the section holds alongside its folders.</summary>
    public int FileCount => Folders.Count - FolderCount;

    public bool IsCollapsed { get; private set; }

    /// <summary>Gets whether this is the page's first section, which sits closer to the breadcrumb.</summary>
    public bool IsFirst { get; }

    public bool CanMoveUp { get; }

    public bool CanMoveDown { get; }

    public FolderCategoryGroup(FolderCategoryDto? category, IReadOnlyList<StorageItemViewModel> folders, bool isCollapsed,
        bool isFirst, bool canMoveUp, bool canMoveDown)
    {
        Id = category?.Id;
        Name = category?.Name ?? string.Empty;
        Folders = folders;
        FolderCount = folders.Count(folder => !folder.IsFile);
        IsFirst = isFirst;
        CanMoveUp = canMoveUp;
        CanMoveDown = canMoveDown;
        SetCollapsed(isCollapsed, force: true);
    }

    /// <summary>Takes folders out where they stand, so the grid keeps its place and moves the focus to a neighbour.</summary>
    internal void TakeOut(IReadOnlyCollection<StorageItemViewModel> folders)
    {
        if (!Folders.Any(folders.Contains)) return;
        Folders = Folders.Where(folder => !folders.Contains(folder)).ToList();
        FolderCount = Folders.Count(folder => !folder.IsFile);
        foreach (StorageItemViewModel folder in folders) Remove(folder);
        OnPropertyChanged(new PropertyChangedEventArgs(nameof(FolderCount)));
        OnPropertyChanged(new PropertyChangedEventArgs(nameof(FileCount)));
    }

    internal void SetCollapsed(bool isCollapsed, bool force = false)
    {
        if (!force && isCollapsed == IsCollapsed) return;
        IsCollapsed = isCollapsed;
        Clear();
        if (!isCollapsed)
        {
            foreach (StorageItemViewModel folder in Folders) Add(folder);
        }

        OnPropertyChanged(new PropertyChangedEventArgs(nameof(IsCollapsed)));
    }
}
