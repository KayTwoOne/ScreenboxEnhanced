using System;
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.DependencyInjection;
using Screenbox.Core;
using Screenbox.Core.ViewModels;
using Screenbox.Helpers;
using Windows.Foundation;
using Windows.UI.Text;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media.Animation;
using Windows.UI.Xaml.Navigation;
using NavigationView = Microsoft.UI.Xaml.Controls.NavigationView;
using NavigationViewSelectionChangedEventArgs = Microsoft.UI.Xaml.Controls.NavigationViewSelectionChangedEventArgs;

// The Blank Page item template is documented at https://go.microsoft.com/fwlink/?LinkId=234238

namespace Screenbox.Pages;

/// <summary>
/// An empty page that can be used on its own or navigated to within a Frame.
/// </summary>
public sealed partial class VideosPage : Page, IContentFrame
{
    public Type ContentSourcePageType => ContentFrame.SourcePageType;

    public object? FrameContent => ContentFrame.Content;

    public bool CanGoBack => ContentFrame.CanGoBack;

    internal VideosPageViewModel ViewModel => (VideosPageViewModel)DataContext;

    internal CommonViewModel Common { get; }

    private static readonly FontWeight TabWeight = new() { Weight = 400 };
    private static readonly FontWeight SelectedTabWeight = new() { Weight = 800 };

    private readonly Dictionary<string, Type> _pages;
    private readonly LibraryFolderHeader _header;

    public VideosPage()
    {
        this.InitializeComponent();
        DataContext = Ioc.Default.GetRequiredService<VideosPageViewModel>();
        Common = Ioc.Default.GetRequiredService<CommonViewModel>();
        _ = new HeaderButtonLabels(PageHeader, LayoutRoot, HeaderButtons, (HeaderNewCategoryButton, HeaderNewCategoryButtonText),
            (HeaderAddFolderButton, HeaderAddFolderButtonText));
        _header = new LibraryFolderHeader(ContentFrame, FolderCountText, FolderCountShortText, FolderCountHost,
            HeaderNewCategoryButton, () => ViewModel.HasVideos);
        LayoutRoot.SizeChanged += (_, _) => FitFolderTools();
        TabsLeadingSpacer.SizeChanged += (_, _) => FitFolderTools();
        FoldersMenuItem.SizeChanged += (_, _) => FitFolderTools();
        AllVideosMenuItem.SizeChanged += (_, _) => FitFolderTools();
        FolderTools.SizeChanged += (_, _) => FitFolderTools();

        _pages = new Dictionary<string, Type>
        {
            { "folders", typeof(FolderViewPage) },
            { "all", typeof(AllVideosPage) }
        };
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (Common.NavigationStates.TryGetValue(typeof(VideosPage), out string? navigationState))
        {
            ContentFrame.SetNavigationState(navigationState);
            UpdateSelectedNavItem(ContentSourcePageType);
            ObserveFolders();
        }
        else
        {
            LibraryNavView.SelectedItem = LibraryNavView.MenuItems[0];
        }

        ViewModel.UpdateVideos();
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        base.OnNavigatedFrom(e);
        Common.NavigationStates[typeof(VideosPage)] = ContentFrame.GetNavigationState();
        if (ContentFrame.Content is FolderViewPage page)
        {
            page.ViewModel.OnNavigatedFrom();
        }

        _header.Stop();
    }

    public void GoBack()
    {
        ContentFrame.GoBack(new SuppressNavigationTransitionInfo());
    }

    /// <summary>Scrolls the open tab back to its top.</summary>
    public void ReturnToTop() => ScrollHelper.ScrollToTop(ContentFrame);

    public void NavigateContent(Type pageType, object? parameter)
    {
        ContentFrame.Navigate(pageType, parameter, new SuppressNavigationTransitionInfo());
    }

    private void LibraryNavView_OnSelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItemContainer is { Tag: { } tag } && tag.ToString() is { } navItemTag)
        {
            UpdateTabs(navItemTag);
            NavView_Navigate(navItemTag);
        }
    }

    private void UpdateTabs(string selectedTag)
    {
        bool foldersSelected = selectedTag == (string)FoldersMenuItem.Tag;
        FoldersTabText.FontWeight = foldersSelected ? SelectedTabWeight : TabWeight;
        FoldersTabUnderline.Visibility = foldersSelected ? Visibility.Visible : Visibility.Collapsed;
        AllVideosTabText.FontWeight = foldersSelected ? TabWeight : SelectedTabWeight;
        AllVideosTabUnderline.Visibility = foldersSelected ? Visibility.Collapsed : Visibility.Visible;
    }

    private void NavView_Navigate(string navItemTag)
    {
        Type? pageType = _pages.GetValueOrDefault(navItemTag);
        // Get the page type before navigation so you can prevent duplicate
        // entries in the backstack.
        Type? preNavPageType = ContentFrame.CurrentSourcePageType;

        // Only navigate if the selected page isn't currently loaded.
        if (pageType is not null && preNavPageType != pageType)
        {
            ContentFrame.Navigate(pageType, "VideosLibrary", new SuppressNavigationTransitionInfo());
        }
    }

    private void ContentFrame_OnNavigated(object sender, NavigationEventArgs e)
    {
        if (e.SourcePageType != null)
        {
            UpdateSelectedNavItem(e.SourcePageType);
        }

        ObserveFolders();
    }

    private void ObserveFolders()
    {
        _header.Observe();
        FolderTools.ViewModel = (ContentFrame.Content as FolderViewPage)?.ViewModel;
    }

    /// <summary>
    /// Shows the folder tools' names only while they fit beside the tabs. When large text leaves no room for the icons
    /// either, the tools take a line of their own.
    /// </summary>
    private void FitFolderTools()
    {
        // Added up, as the tabs' positions are out of date while the window is being resized.
        double tabsEnd = TabsLeadingSpacer.ActualWidth + FoldersMenuItem.ActualWidth + AllVideosMenuItem.ActualWidth;

        // The narrowest window's visual state wins over the value set here, so the tools stay compact there.
        FolderTools.IsCompact = false;
        double room = LayoutRoot.ActualWidth - tabsEnd;
        if (MeasureTools() > room) FolderTools.IsCompact = true;

        double drop = MeasureTools() > room ? AllVideosMenuItem.ActualHeight : 0;
        FolderToolsPlace.Y = drop;
        ContentFrame.Margin = new Thickness(0, drop > 0 ? FolderTools.DesiredSize.Height : 0, 0, 0);

        double MeasureTools()
        {
            FolderTools.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            return FolderTools.DesiredSize.Width - FolderTools.Margin.Left;
        }
    }

    private async void HeaderNewCategoryButton_OnClick(object sender, RoutedEventArgs e)
    {
        await _header.ShowNewCategoryDialogAsync();
    }

    private void UpdateSelectedNavItem(Type sourcePageType)
    {
        KeyValuePair<string, Type> item = _pages.FirstOrDefault(p => p.Value == sourcePageType);

        Microsoft.UI.Xaml.Controls.NavigationViewItem? selectedItem = LibraryNavView.MenuItems
            .OfType<Microsoft.UI.Xaml.Controls.NavigationViewItem>()
            .FirstOrDefault(n => n.Tag.Equals(item.Key));

        LibraryNavView.SelectedItem = selectedItem;
        if (item.Key is not null)
        {
            UpdateTabs(item.Key);
        }
    }
}
