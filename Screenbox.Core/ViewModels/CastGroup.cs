using System.Collections.Generic;
using CommunityToolkit.Mvvm.ComponentModel;
using Screenbox.Core.Enums;
using Screenbox.Core.Models;

namespace Screenbox.Core.ViewModels;

/// <summary>The parts of one size in a cast, which open and close together.</summary>
public sealed partial class CastGroup : ObservableObject
{
    /// <summary>Gets how big these parts are.</summary>
    public CastRole Role { get; }

    /// <summary>Gets who plays them, in the language shown.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<CastEntry> Entries { get; set; } = [];

    /// <summary>Gets or sets whether only the heading shows.</summary>
    [ObservableProperty]
    public partial bool IsCollapsed { get; set; }

    public CastGroup(CastRole role, bool isCollapsed)
    {
        Role = role;
        IsCollapsed = isCollapsed;
    }
}
