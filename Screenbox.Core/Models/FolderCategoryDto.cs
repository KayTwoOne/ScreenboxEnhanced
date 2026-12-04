using System.Collections.Generic;

namespace Screenbox.Core.Models;

/// <summary>
/// One of the owner's video categories: its name, place in the order, whether its section is
/// collapsed, and the paths of the library folders in it.
/// </summary>
public sealed record FolderCategoryDto(string Id, string Name, int Position, bool IsCollapsed, IReadOnlyList<string> FolderPaths);
