using System;
using CommunityToolkit.WinUI;
using Screenbox.Core.ViewModels;
using Windows.UI.ViewManagement;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;

namespace Screenbox.Controls;

/// <summary>A folder or film of the Videos library as a row of a list.</summary>
public sealed partial class FolderListRow : UserControl
{
    public static readonly DependencyProperty ItemProperty = DependencyProperty.Register(
        nameof(Item), typeof(StorageItemViewModel), typeof(FolderListRow), new PropertyMetadata(null));

    public static readonly DependencyProperty IsWatchedProperty = DependencyProperty.Register(
        nameof(IsWatched), typeof(bool), typeof(FolderListRow), new PropertyMetadata(false));

    public static readonly DependencyProperty DurationProperty = DependencyProperty.Register(
        nameof(Duration), typeof(TimeSpan), typeof(FolderListRow), new PropertyMetadata(TimeSpan.Zero));

    public StorageItemViewModel? Item
    {
        get => (StorageItemViewModel?)GetValue(ItemProperty);
        set => SetValue(ItemProperty, value);
    }

    /// <summary>Gets or sets whether a row that is a file has been watched. A folder's row counts its own.</summary>
    public bool IsWatched
    {
        get => (bool)GetValue(IsWatchedProperty);
        set => SetValue(IsWatchedProperty, value);
    }

    /// <summary>Gets or sets the length of a row that is a file.</summary>
    public TimeSpan Duration
    {
        get => (TimeSpan)GetValue(DurationProperty);
        set => SetValue(DurationProperty, value);
    }

    // Wider with Windows' larger text, so that a length is never cut short.
    private static readonly GridLength ScaledRuntimeWidth = new(80 * new UISettings().TextScaleFactor);

    private GridLength RuntimeWidth => ScaledRuntimeWidth;

    public FolderListRow()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    // A grid puts its tick box over the top right corner, which in a row is where the length is.
    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (this.FindAscendant<ListViewItemPresenter>() is { } presenter) presenter.CheckMode = ListViewItemPresenterCheckMode.Inline;
    }
}
