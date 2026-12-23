using System;
using CommunityToolkit.Mvvm.ComponentModel;
using Screenbox.Core.Enums;

namespace Screenbox.Core.Contexts;

/// <summary>
/// Holds what is known about a newer version, and how far getting it has come. It outlives the Settings page, so a
/// download goes on when the page is left and shows when it is opened again.
/// </summary>
public sealed partial class UpdateContext : ObservableObject
{
    /// <summary>Gets what is happening.</summary>
    [ObservableProperty] public partial UpdateState State { get; internal set; }

    /// <summary>Gets how much of the package has arrived, in whole megabytes.</summary>
    [ObservableProperty] public partial int DownloadedMegabytes { get; internal set; }

    /// <summary>Gets the package's size in megabytes, or 0 when this app cannot install the newer version by itself.</summary>
    [ObservableProperty] public partial int Megabytes { get; internal set; }

    /// <summary>Gets the newer version, or null.</summary>
    [ObservableProperty] public partial Version? NewerVersion { get; internal set; }

    /// <summary>Gets or sets what tells whether the user is looking at the update in Settings, and needs no notification about it.</summary>
    public Func<bool> IsOnScreen { get; set; } = () => false;
}
