using Screenbox.Core.Enums;
using Screenbox.Core.ViewModels;
using Screenbox.Helpers;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Screenbox.Controls;

/// <summary>Chooses which of the Videos library's folders to show, in what order, and as posters or a list.</summary>
public sealed partial class FolderToolsBar : UserControl
{
    // A dependency property, as a visual state's setter leaves any other kind alone without an error.
    public static readonly DependencyProperty IsCompactProperty = DependencyProperty.Register(
        nameof(IsCompact), typeof(bool), typeof(FolderToolsBar), new PropertyMetadata(false, OnIsCompactChanged));

    private FolderViewPageViewModel? _viewModel;

    /// <summary>Gets or sets the folder page this bar controls. The bar hides itself while there is none.</summary>
    internal FolderViewPageViewModel? ViewModel
    {
        get => _viewModel;
        set
        {
            _viewModel = value;
            Visibility = value is null ? Visibility.Collapsed : Visibility.Visible;
            Bindings.Update();
            UpdateViewButtons();
        }
    }

    /// <summary>Gets or sets whether there is only room for the icons. Their names stay for screen readers.</summary>
    public bool IsCompact
    {
        get => (bool)GetValue(IsCompactProperty);
        set => SetValue(IsCompactProperty, value);
    }

    public FolderToolsBar()
    {
        InitializeComponent();
        Visibility = Visibility.Collapsed;
    }

    private static void OnIsCompactChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var bar = (FolderToolsBar)d;
        bar.ShowText.Visibility = bar.SortText.Visibility = bar.IsCompact ? Visibility.Collapsed : Visibility.Visible;
        bar.GenreText.MaxWidth = bar.IsCompact ? 72 : double.PositiveInfinity;
    }

    private Visibility GetGenreVisibility(MediaGenre? genre) => genre is null ? Visibility.Collapsed : Visibility.Visible;

    private string GetGenreText(MediaGenre? genre) => genre is { } value ? GenreNames.Get(value) : string.Empty;

    private string GetGenreClearName(MediaGenre? genre) => Strings.Resources.ClearGenre(GetGenreText(genre));

    private void GenreButton_OnClick(object sender, RoutedEventArgs e)
    {
        // The button is about to go, and would take the keyboard's place on the page with it.
        ShowButton.Focus(GenreButton.FocusState);
        ViewModel?.ClearGenreCommand.Execute(null);
    }

    private bool IsFilter(FolderFilter value, FolderFilter option) => value == option;

    private bool IsSortBy(FolderSortOrder value, FolderSortOrder option) => value == option;

    private string GetFilterText(FolderFilter value) => value switch
    {
        FolderFilter.Unwatched => Strings.Resources.Unwatched,
        FolderFilter.InProgress => Strings.Resources.FolderShowInProgress,
        _ => Strings.Resources.FolderShowAll
    };

    private string GetFilterName(FolderFilter value) => Strings.Resources.FolderShowOption(GetFilterText(value));

    private string GetSortName(FolderSortOrder value) => Strings.Resources.SortByAutomationName(GetSortText(value));

    private string GetSortText(FolderSortOrder value) => value switch
    {
        FolderSortOrder.DateAdded => Strings.Resources.FolderSortRecentlyAdded,
        FolderSortOrder.Unwatched => Strings.Resources.FolderSortMostUnwatched,
        _ => Strings.Resources.FolderSortName
    };

    private void PostersButton_OnClick(object sender, RoutedEventArgs e) => ChooseView(false);

    private void ListButton_OnClick(object sender, RoutedEventArgs e) => ChooseView(true);

    private void ChooseView(bool isList)
    {
        if (ViewModel is null) return;
        ViewModel.IsList = isList;
        UpdateViewButtons();
    }

    // Set here rather than bound: pressing the one that is already on would turn it off.
    private void UpdateViewButtons()
    {
        bool isList = ViewModel?.IsList == true;
        PostersButton.IsChecked = !isList;
        ListButton.IsChecked = isList;
        PostersEdge.Visibility = isList ? Visibility.Collapsed : Visibility.Visible;
        ListEdge.Visibility = isList ? Visibility.Visible : Visibility.Collapsed;
    }
}
