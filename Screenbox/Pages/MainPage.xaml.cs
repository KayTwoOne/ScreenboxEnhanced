using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using CommunityToolkit.Mvvm.DependencyInjection;
using CommunityToolkit.WinUI;
using Microsoft.Extensions.Logging;
using Screenbox.Core;
using Screenbox.Core.Contexts;
using Screenbox.Core.Helpers;
using Screenbox.Core.Models;
using Screenbox.Core.ViewModels;
using Screenbox.Dialogs;
using Screenbox.Helpers;
using Screenbox.UI.Input;
using Windows.ApplicationModel.DataTransfer;
using Windows.System;
using Windows.UI.Core;
using Windows.UI.Text;
using Windows.UI.ViewManagement;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media.Animation;
using Windows.UI.Xaml.Navigation;
using Windows.UI.Xaml.Shapes;

using NavigationView = Microsoft.UI.Xaml.Controls.NavigationView;
using NavigationViewBackRequestedEventArgs = Microsoft.UI.Xaml.Controls.NavigationViewBackRequestedEventArgs;
using NavigationViewDisplayMode = Microsoft.UI.Xaml.Controls.NavigationViewDisplayMode;
using NavigationViewDisplayModeChangedEventArgs = Microsoft.UI.Xaml.Controls.NavigationViewDisplayModeChangedEventArgs;
using NavigationViewItem = Microsoft.UI.Xaml.Controls.NavigationViewItem;
using NavigationViewItemInvokedEventArgs = Microsoft.UI.Xaml.Controls.NavigationViewItemInvokedEventArgs;
using NavigationViewSelectionChangedEventArgs = Microsoft.UI.Xaml.Controls.NavigationViewSelectionChangedEventArgs;

namespace Screenbox.Pages;

public sealed partial class MainPage : Page, IContentFrame
{
    /// <summary>The page's top edge below the title bar, as MainPage.xaml sets it.</summary>
    internal const double ContentFrameTop = 32;

    /// <summary>The page's top edge while the app's name sits over the page: 24 px further down, clear of the name.</summary>
    private const double ContentFrameNarrowTop = ContentFrameTop + 24;

    public Type ContentSourcePageType => ContentFrame.SourcePageType;

    public object? FrameContent => ContentFrame.Content;

    public bool CanGoBack => ContentFrame.CanGoBack;

    private MainPageViewModel ViewModel => (MainPageViewModel)DataContext;

    /// <summary>Gets whether the player covers the pages.</summary>
    internal bool IsPlayerVisible => ViewModel.PlayerVisible;

    private MetadataScanContext Scan { get; } = Ioc.Default.GetRequiredService<MetadataScanContext>();

    private static readonly FontWeight NavItemWeight = new() { Weight = 400 };
    private static readonly FontWeight SelectedNavItemWeight = new() { Weight = 800 };

    private readonly Dictionary<string, Type> _pages;
    private readonly Dictionary<string, TextBlock> _navItemTexts;
    private readonly ILogger<MainPage> _logger;
    private readonly DispatcherQueue _dispatcherQueue;

    // The scan's progress while the pane is only wide enough for icons.
    private readonly PathIcon _scanIcon = new();
    private bool _areNavigationItemsShaped;

    // Held in fields because their change events stop firing once these are collected.
    private readonly AccessibilitySettings _accessibilitySettings = new();

    public MainPage()
    {
        InitializeComponent();
        // WinUI gives the search box a fixed 40 px, which cuts off Windows' larger text.
        NavView.Resources["NavigationViewAutoSuggestAreaHeight"] = 40 + 16 * (new UISettings().TextScaleFactor - 1);

        _pages = new Dictionary<string, Type>
        {
            { "home", typeof(HomePage) },
            { "videos", typeof(VideosPage) },
            { "music", typeof(MusicPage) },
            { "queue", typeof(PlayQueuePage) },
            { "network", typeof(NetworkPage) },
            { "playlists", typeof(PlaylistsPage) },
            { "settings", typeof(SettingsPage) }
        };

        _navItemTexts = new Dictionary<string, TextBlock>
        {
            { "home", HomeNavItemText },
            { "music", MusicNavItemText },
            { "videos", VideosNavItemText },
            { "network", NetworkNavItemText },
            { "queue", PlayQueueNavItemText },
            { "playlists", PlaylistsNavItemText },
            { "settings", SettingsNavItemText }
        };

        _logger = DefaultLogging.CreateLogger<MainPage>();
        _dispatcherQueue = DispatcherQueue.GetForCurrentThread();
        DataContext = Ioc.Default.GetRequiredService<MainPageViewModel>();
        ViewModel.PropertyChanged += ViewModel_PropertyChanged;
        ContentFrame.Navigating += ContentFrame_Navigating;
        Scan.PropertyChanged += Scan_PropertyChanged;
        UpdateScanIcon();
        UpdateScanItem();

        _accessibilitySettings.HighContrastChanged += AccessibilitySettings_HighContrastChanged;
        UpdateWindowBackground();

        MotionHelper.GateImplicitAnimations(AppTitleBar);
        NavView.AreAnimationsEnabled = MotionHelper.IsMotionAllowed;
        MotionHelper.FollowMotion(this, () => NavView.AreAnimationsEnabled = MotionHelper.IsMotionAllowed);
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        PlayerFrame.Navigate(typeof(PlayerPage), e.Parameter);
        if (e.Parameter is true)
        {
            ViewModel.PlayerVisible = true;
        }

        // NavView remembers if the pane was open last time
        ViewModel.IsPaneOpen = NavView.IsPaneOpen;
    }

    protected override void OnKeyDown(KeyRoutedEventArgs e)
    {
        if (XboxHelper.IsGamepadNavigationInput(e.Key))
        {
            ViewModel.HandleGamepadKey(e.Key);
        }

        base.OnKeyDown(e);
    }

    public void GoBack()
    {
        TryGoBack();
    }

    public void NavigateContent(Type pageType, object? parameter)
    {
        ViewModel.PlayerVisible = false;
        ContentFrame.Navigate(pageType, parameter, new SuppressNavigationTransitionInfo());
    }

    /// <summary>
    /// The single switch for the window's page gradient and glow. Without them the content area is the plain
    /// page colour. High Contrast removes every layer, and so does turning off the Background glow setting. The
    /// Windows transparency setting plays no part: these layers are opaque colour, not a
    /// see-through material, and on a PC with transparency off the theme would otherwise look nothing like its design.
    /// </summary>
    private void UpdateWindowBackground()
    {
        bool showLayers = !_accessibilitySettings.HighContrast;
        WindowBackgroundLayers.Visibility = showLayers ? Visibility.Visible : Visibility.Collapsed;

        // Ultra dark has no glow, whatever the setting says.
        Visibility glow = ViewModel.IsBackgroundGlowEnabled && !EmberThemeResources.IsUltraDark ? Visibility.Visible : Visibility.Collapsed;
        PageGradientLayer.Visibility = glow;
        GlowLayer.Visibility = glow;
    }

    private void AccessibilitySettings_HighContrastChanged(AccessibilitySettings sender, object args)
    {
        // Raised off the UI thread.
        _ = Dispatcher.RunAsync(CoreDispatcherPriority.Normal, UpdateWindowBackground);
    }

    private void MainPage_Loaded(object sender, RoutedEventArgs e)
    {
        Window.Current.Dispatcher.AcceleratorKeyActivated += CoreDispatcher_AcceleratorKeyActivated;
        SystemNavigationManager.GetForCurrentView().BackRequested += System_BackRequested;
        Window.Current.CoreWindow.PointerPressed += CoreWindow_PointerPressed;
        ViewModel.NavigationViewDisplayMode = (Windows.UI.Xaml.Controls.NavigationViewDisplayMode)NavView.DisplayMode;
        ShapeNavigationItems();

        if (!ViewModel.PlayerVisible)
        {
            AppTitleBar.RefreshDragRegion();
            NavView_Navigate("home");
            _ = ViewModel.FetchLibraries();
        }
    }

    private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ViewModel.PlayerVisible))
        {
            UpdateNavigationViewState(NavView.DisplayMode, NavView.IsPaneOpen);

            if (!ViewModel.PlayerVisible)
            {
                AppTitleBar.RefreshDragRegion();
                if (ContentFrame.Content is null)
                {
                    _ = ViewModel.FetchLibraries();
                    // Defer initial Home navigation until after the current PlayerVisible
                    // transition settles so AnimateSelectionChanged doesn't run while
                    // NavigationView is still leaving the Hidden visual state.
                    _dispatcherQueue.TryEnqueue(() =>
                    {
                        if (!ViewModel.PlayerVisible && ContentFrame.Content is null)
                        {
                            NavView_Navigate("home");
                        }
                    });
                }
            }

            AppTitleBar.RefreshCaptionButtonColors(); // We invoke it as late as possible to ensure the title bar is visible.
        }
        else if (e.PropertyName == nameof(ViewModel.IsBackgroundGlowEnabled))
        {
            UpdateWindowBackground();
        }
    }

    [DynamicWindowsRuntimeCast(typeof(Frame))]
    private void ContentFrame_Navigating(object sender, NavigatingCancelEventArgs e)
    {
        _logger.LogInformation("Navigation requested from {FromPage} to {ToPage} with mode {NavigationMode}.",
            ((Frame)sender).CurrentSourcePageType?.Name ?? string.Empty,
            e.SourcePageType?.Name ?? string.Empty,
            e.NavigationMode);
    }

    private void ContentFrame_NavigationFailed(object sender, NavigationFailedEventArgs e)
    {
        throw new Exception("Failed to load Page " + e.SourcePageType.FullName, e.Exception);
    }

    // Only shows which item is selected. Clicks navigate in NavView_OnItemInvoked, so selecting an item from code never does.
    private void NavView_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        string? selectedTag = args.SelectedItemContainer?.Tag as string;
        foreach ((string tag, TextBlock text) in _navItemTexts)
        {
            text.FontWeight = tag == selectedTag ? SelectedNavItemWeight : NavItemWeight;
        }
    }

    private void NavView_OnItemInvoked(NavigationView sender, NavigationViewItemInvokedEventArgs args)
    {
        switch (ContentFrame.Content, args.InvokedItemContainer?.Tag)
        {
            case (_, "scan"):
                NavView_Navigate("settings");
                break;
            case (_, "whatsnew"):
                _ = WhatsNewDialog.ShowNotesAsync();
                break;
            case (VideosPage page, "videos"):
                page.ReturnToTop();
                break;
            case (MusicPage page, "music"):
                page.ReturnToTop();
                break;
            case ({ } content, string tag and ("videos" or "music")) when !_pages.ContainsValue(content.GetType()):
                // A folder, album or artist page is open, usually one opened from this section: start the section
                // afresh at the top of its first tab rather than restoring where it was left.
                Ioc.Default.GetRequiredService<CommonViewModel>().NavigationStates.Remove(_pages[tag]);
                NavView_Navigate(tag);
                break;
            case (_, string tag):
                // Also leaves a page opened from the selected item, such as a folder opened from Home.
                NavView_Navigate(tag);
                break;
        }
    }

    private void NavView_Navigate(string navItemTag)
    {
        Type? pageType = _pages.GetValueOrDefault(navItemTag);
        // Get the page type before navigation so you can prevent duplicate
        // entries in the backstack.
        Type? preNavPageType = ContentFrame.CurrentSourcePageType;

        // Only navigate if the selected page isn't currently loaded.
        if (pageType is not null && !Type.Equals(preNavPageType, pageType))
        {
            ContentFrame.Navigate(pageType, null, new SuppressNavigationTransitionInfo());
        }
    }

    private void CoreDispatcher_AcceleratorKeyActivated(CoreDispatcher sender, AcceleratorKeyEventArgs args)
    {
        if (args is
            {
                EventType: CoreAcceleratorKeyEventType.SystemKeyDown,
                VirtualKey: VirtualKey.Left,
                KeyStatus.IsMenuKeyDown: true,
                Handled: false
            })
        {
            args.Handled = TryGoBack();
        }
    }

    private void System_BackRequested(object? sender, BackRequestedEventArgs e)
    {
        if (!e.Handled)
        {
            e.Handled = TryGoBack();
        }
    }

    private void NavView_BackRequested(NavigationView sender, NavigationViewBackRequestedEventArgs args)
    {
        TryGoBack();
    }

    private void CoreWindow_PointerPressed(CoreWindow sender, PointerEventArgs e)
    {
        // Handle mouse back button.
        if (e.CurrentPoint.Properties.IsXButton1Pressed)
        {
            e.Handled = TryGoBack();
        }
    }

    private bool TryGoBack()
    {
        // Don't go back if the nav pane is overlayed.
        if (NavView.IsPaneOpen &&
            NavView.DisplayMode is NavigationViewDisplayMode.Compact or NavigationViewDisplayMode.Minimal)
            NavView.IsPaneOpen = false;

        if (ViewModel.PlayerVisible && PlayerFrame.Content is PlayerPage { ViewModel: { } vm })
        {
            vm.GoBack();
            return true;
        }

        if (ContentFrame.Content is IContentFrame { CanGoBack: true } page)
        {
            page.GoBack();
            return true;
        }

        if (!ContentFrame.CanGoBack)
            return false;

        ContentFrame.GoBack();
        return true;
    }

    private void ContentFrame_Navigated(object sender, NavigationEventArgs e)
    {
        NavView.IsBackEnabled = ContentFrame.CanGoBack;

        if (ContentFrame.SourcePageType != null)
        {
            NavigationViewItem? selectedItem = GetNavigationItemForPageType(e.SourcePageType);

            if (selectedItem == null && ViewModel.TryGetPageTypeFromParameter(e.Parameter, out Type pageType))
            {
                selectedItem = GetNavigationItemForPageType(pageType);
            }

            NavView.SelectedItem = selectedItem;
        }

        UpdateScanItem();
    }

    private NavigationViewItem? GetNavigationItemForPageType(Type pageType)
    {
        KeyValuePair<string, Type> item = _pages.FirstOrDefault(p => p.Value == pageType);
        if (item.Key is null) return null;

        // Settings lives in FooterMenuItems, so search both lists to find its selectable item.
        NavigationViewItem? selectedItem = NavView.MenuItems
            .Concat(NavView.FooterMenuItems)
            .OfType<NavigationViewItem>()
            .FirstOrDefault(n => n.Tag is string tag && tag == item.Key);

        return selectedItem;
    }

    private void NavView_OnDisplayModeChanged(NavigationView sender, NavigationViewDisplayModeChangedEventArgs args)
    {
        UpdateNavigationViewState(args.DisplayMode, NavView.IsPaneOpen);
        ViewModel.NavigationViewDisplayMode = (Windows.UI.Xaml.Controls.NavigationViewDisplayMode)args.DisplayMode;
    }

    private void Scan_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MetadataScanContext.Percentage))
        {
            UpdateScanIcon();
        }
        else if (e.PropertyName == nameof(MetadataScanContext.IsScanning))
        {
            UpdateScanItem();

            // Only the start and the end: a scan passes a folder every few seconds. One that was stopped has not finished.
            if (Scan.IsScanning) AnnouncementHelper.Announce(NavView, Strings.Resources.PosterScanChecking);
            else if (Scan.Progress.Folder == Scan.Progress.FolderCount) AnnouncementHelper.Announce(NavView, Strings.Resources.PosterScanFinished);
        }
    }

    private void UpdateScanItem()
    {
        bool isListed = NavView.FooterMenuItems.Contains(ScanNavItem);
        bool shouldList = Scan.IsScanning && ContentFrame.SourcePageType != typeof(SettingsPage);
        if (shouldList == isListed) return;
        if (shouldList)
        {
            NavView.FooterMenuItems.Insert(0, ScanNavItem);
            return;
        }

        // Pressing it goes to Settings, which takes it away: the keyboard's place moves to Settings.
        if (ScanNavItem.FocusState != FocusState.Unfocused) SettingsNavItem.Focus(ScanNavItem.FocusState);
        NavView.FooterMenuItems.Remove(ScanNavItem);
    }

    private void UpdateScanIcon() => _scanIcon.Data = ProgressRingGeometry.Create(Scan.Percentage);

    private string GetScanTitle(MetadataScanProgress progress) =>
        progress.IsFindingPoster ? Strings.Resources.PosterScanTitle : Strings.Resources.PosterScanChecking;

    private string GetScanDetail(MetadataScanProgress progress) => progress.FolderCount == 0
        ? Strings.Resources.SettingsMetadataScanStarting
        : Strings.Resources.PosterScanProgress(progress.Folder, progress.FolderCount, progress.Title);

    private string GetScanName(MetadataScanProgress progress) =>
        ItemLabelHelper.FormatAccessibleName(GetScanTitle(progress), GetScanDetail(progress));

    /// <summary>
    /// Gives the sidebar's 36 px items the corners of their height. Rounder's half circle at an item's left end would
    /// slice the selection marker, so the marker moves in clear of the curve.
    /// </summary>
    [DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    private void ShapeNavigationItems()
    {
        // The shape only changes at start-up, and MainPage can load again.
        if (_areNavigationItemsShaped) return;
        _areNavigationItemsShaped = true;
        double inset = AppearanceResources.MediumControlRadius > 8 ? 6 : 0;
        IEnumerable<NavigationViewItem> items = NavView.MenuItems.Concat(NavView.FooterMenuItems)
            .OfType<NavigationViewItem>().Append(ScanNavItem).Distinct();
        foreach (NavigationViewItem item in items)
        {
            item.CornerRadius = new CornerRadius(AppearanceResources.MediumControlRadius);
            if (inset == 0) continue;

            // WinUI wraps the marker in a grid of its own so that the marker's offset, which its slide between items
            // animates, stays at zero. Moving the wrapper keeps that.
            void Indent() =>
                (item.FindDescendant<Rectangle>(r => r.Name == "SelectionIndicator")?.Parent as FrameworkElement)?
                    .SetValue(MarginProperty, new Thickness(inset, 0, 0, 0));
            item.Loaded += (_, _) => Indent();
            Indent();
        }
    }

    private void UpdateNavigationViewState(NavigationViewDisplayMode displayMode, bool paneOpen)
    {
        ScanNavItem.Icon = paneOpen ? null : _scanIcon;

        // The app's name sits over the page's top left corner unless the full sidebar is open beside it, so the page
        // moves down clear of it. Home raises its banner past this margin, so the banner still reaches the top edge.
        bool isNameOverPage = !(displayMode == NavigationViewDisplayMode.Expanded && paneOpen);
        ContentFrame.Margin = new Thickness(0, isNameOverPage ? ContentFrameNarrowTop : ContentFrameTop, 0, 0);

        if (ViewModel.PlayerVisible)
        {
            VisualStateManager.GoToState(this, "Hidden", MotionHelper.IsMotionAllowed);
            return;
        }

        switch (displayMode)
        {
            case NavigationViewDisplayMode.Minimal:
                VisualStateManager.GoToState(this, "Minimal", MotionHelper.IsMotionAllowed);
                break;
            case NavigationViewDisplayMode.Compact when paneOpen:
                VisualStateManager.GoToState(this, "CompactPaneOverlay", MotionHelper.IsMotionAllowed);
                break;
            case NavigationViewDisplayMode.Expanded when paneOpen:
                VisualStateManager.GoToState(this, "Expanded", MotionHelper.IsMotionAllowed);
                break;
            case NavigationViewDisplayMode.Expanded:
            case NavigationViewDisplayMode.Compact:
                VisualStateManager.GoToState(this, "Compact", MotionHelper.IsMotionAllowed);
                break;
        }
    }

    private void NavView_OnPaneOpening(NavigationView sender, object args)
    {
        UpdateNavigationViewState(sender.DisplayMode, sender.IsPaneOpen);
    }

    private void NavView_OnPaneClosing(NavigationView sender, object args)
    {
        // Deferred to ensure IsPaneOpen reports the correct state
        // when closing the pane via gamepad.
        _ = Dispatcher.RunAsync(CoreDispatcherPriority.Normal,
            () => UpdateNavigationViewState(sender.DisplayMode, sender.IsPaneOpen));
    }

    private void NavViewSearchBox_OnTextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason == AutoSuggestionBoxTextChangeReason.UserInput)
        {
            ViewModel.UpdateSearchSuggestions(sender.Text);
        }
    }

    private void NavViewSearchBox_OnSuggestionChosen(AutoSuggestBox sender, AutoSuggestBoxSuggestionChosenEventArgs args)
    {
        // Update the text box when navigating through the suggestion list using the keyboard.
        if (args.SelectedItem is SearchSuggestion suggestion)
        {
            // We set sender.Text directly instead of ViewModel.SearchQuery
            // to avoid triggering TextChanged event.
            sender.Text = suggestion.Text;
        }
    }

    private void NavViewSearchBox_OnQuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
    {
        if (args.ChosenSuggestion is SearchSuggestion suggestion)
        {
            ViewModel.SelectSuggestion(suggestion);
        }
        else
        {
            ViewModel.SubmitSearch(args.QueryText);
        }

        ViewModel.SearchQuery = string.Empty;
        ViewModel.ClearSearchSuggestions();
        if (NavView.IsPaneOpen && NavView.DisplayMode != NavigationViewDisplayMode.Expanded)
        {
            ViewModel.IsPaneOpen = false;
        }
    }

    /// <summary>
    /// Give the <see cref="NavViewSearchBox"/> text entry box focus ("Focused" visual state) through the keyboard shortcut combination.
    /// </summary>
    private void NavViewSearchBoxKeyboardAcceleratorFocus_OnInvoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        NavViewSearchBox.Focus(FocusState.Keyboard);
        args.Handled = true;
    }

    /// <summary>
    /// Give the <see cref="NavViewSearchBox"/> text entry box focus ("Focused" visual state) through the access key combination.
    /// </summary
    private void NavViewSearchBox_OnAccessKeyInvoked(UIElement sender, AccessKeyInvokedEventArgs args)
    {
        NavViewSearchBox.Focus(FocusState.Keyboard);
        args.Handled = true;
    }

    private void NavView_DragOver(object sender, DragEventArgs e)
    {
        e.Handled = true;
        e.AcceptedOperation = DataPackageOperation.Link;
        if (e.DragUIOverride != null) e.DragUIOverride.Caption = Strings.Resources.Play;
    }

    private void NavView_Drop(object sender, DragEventArgs e)
    {
        e.Handled = true;
        ViewModel.OnDrop(e.DataView);
    }
}
