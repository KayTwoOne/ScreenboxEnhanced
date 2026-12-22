using System;
using System.ComponentModel;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.DependencyInjection;
using CommunityToolkit.WinUI;
using Screenbox.Commands;
using Screenbox.Core.Helpers;
using Screenbox.Core.ViewModels;
using Screenbox.Dialogs;
using Screenbox.Helpers;
using Windows.Foundation;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;

// The Blank Page item template is documented at https://go.microsoft.com/fwlink/?LinkId=234238

namespace Screenbox.Pages;

/// <summary>
/// An empty page that can be used on its own or navigated to within a Frame.
/// </summary>
public sealed partial class HomePage : Page
{
    /// <summary>The widest the hero's text runs, even in a very wide window.</summary>
    private const double HeroCopyMaxWidth = 660;

    /// <summary>How far across the hero the side scrim stays at least 92% opaque. Text must stop short of this.</summary>
    private const double HeroScrimOpaqueShare = 0.62;

    private const double HeroProgressRowMaxWidth = 420;

    /// <summary>Lines the hero title may take at full size before it drops to the smaller size.</summary>
    private const int HeroTitleLargeMaxLines = 2;
    private const int HeroTitleWrappedMaxLines = 3;

    /// <summary>The smaller title size. The full size comes from HeroTitleTextBlockStyle.</summary>
    private const double HeroTitleWrappedFontSize = 72;
    private const double HeroTitleWrappedLineHeight = 66;

    internal HomePageViewModel ViewModel => (HomePageViewModel)DataContext;

    internal CommonViewModel Common { get; }

    private readonly SelectDeselectAllCommand _selectionCommand;
    private ScrollBar? _pageScrollBar;
    private Frame? _raisedFrame;
    private long _frameMarginToken;
    private long _headerVisibilityToken;
    private double _heroWidth;

    public HomePage()
    {
        this.InitializeComponent();
        MotionHelper.GateImplicitAnimations(SelectionBar);
        DataContext = Ioc.Default.GetRequiredService<HomePageViewModel>();
        Common = Ioc.Default.GetRequiredService<CommonViewModel>();
        _selectionCommand = new SelectDeselectAllCommand();
        HeroTitleText.RegisterPropertyChangedCallback(TextBlock.TextProperty, HeroTitleText_OnTextChanged);
        Loaded += HomePage_OnLoaded;
        ActualThemeChanged += (_, _) => RaiseToWindowTop();
        Unloaded += (_, _) => ViewModel.PropertyChanged -= ViewModel_OnPropertyChanged;
    }

    private async void HomePage_OnLoaded(object sender, RoutedEventArgs e)
    {
        ViewModel.PropertyChanged += ViewModel_OnPropertyChanged;
        await OfferSetupAsync();
    }

    private async void ViewModel_OnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(HomePageViewModel.IsLibraryEmpty)) await OfferSetupAsync();
    }

    /// <summary>Shows the first run's steps, unless a video is open over this page or there is no folder picker to offer.</summary>
    private async Task OfferSetupAsync()
    {
        if (!ViewModel.ShouldOfferSetup || !DeviceInfoHelper.IsDesktop
            || this.FindAscendant<MainPage>()?.IsPlayerVisible != false) return;
        await FirstRunDialog.ShowOnceAsync();
    }

    private void GenresGridView_OnItemClick(object sender, ItemClickEventArgs e)
    {
        // Opens on the folders, even if the page was last left on a folder or on All videos.
        Common.NavigationStates.Remove(typeof(VideosPage));
        ViewModel.OpenGenreCommand.Execute((GenreCard)e.ClickedItem);
    }

    private string GetHeroEyebrow(bool isInProgress)
    {
        return isInProgress ? Strings.Resources.HeroEyebrowInProgress : Strings.Resources.HeroEyebrowRecent;
    }

    private string GetHeroActionLabel(bool isInProgress, bool isPlaying)
    {
        if (isPlaying) return Strings.Resources.Pause;
        return isInProgress ? Strings.Resources.Resume : Strings.Resources.Play;
    }

    private Visibility GetHeroSpaceVisibility(bool hasHero, bool isPending) =>
        isPending && !hasHero ? Visibility.Visible : Visibility.Collapsed;

    private string GetEmptyMessage(bool hasLibraryItems) =>
        hasLibraryItems ? Strings.Resources.HomeEmptyMessage : Strings.Resources.HomeEmptyLibraryMessage;

    private void HeroPanel_OnSizeChanged(object sender, SizeChangedEventArgs e)
    {
        // Height changes come from the text this sets, so only a new width needs it worked out again.
        if (e.NewSize.Width == _heroWidth) return;
        _heroWidth = e.NewSize.Width;
        UpdateHeroLayout();
    }

    private void HeroTitleText_OnTextChanged(DependencyObject sender, DependencyProperty dp)
    {
        UpdateHeroLayout();
    }

    /// <summary>
    /// Keeps the hero's text on the opaque part of the scrim, then sizes its title: 104 px while the name fits two
    /// lines, 72 px once it does not. Whether a name wraps depends on both the width and the name, so this measures it
    /// rather than guessing from its length.
    /// </summary>
    private void UpdateHeroLayout()
    {
        if (_heroWidth <= 0) return;

        double gutter = HeroCopy.Margin.Left;
        bool isFullWidth = HeroPosterLayer.Visibility == Visibility.Collapsed;
        double copyWidth = isFullWidth
            ? _heroWidth - gutter - HeroCopy.Margin.Right
            : Math.Min(HeroCopyMaxWidth, _heroWidth * HeroScrimOpaqueShare - gutter);
        copyWidth = Math.Max(copyWidth, 0);
        HeroCopy.Width = copyWidth;
        HeroProgressRow.Width = Math.Min(HeroProgressRowMaxWidth, copyWidth);

        // Measuring needs the style's full size and no line limit in place, whatever the last name left behind.
        HeroTitleText.ClearValue(TextBlock.FontSizeProperty);
        HeroTitleText.ClearValue(TextBlock.LineHeightProperty);
        HeroTitleText.MaxLines = 0;
        HeroTitleText.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        double oneLine = HeroTitleText.DesiredSize.Height;
        HeroTitleText.Measure(new Size(copyWidth, double.PositiveInfinity));
        double wrapped = HeroTitleText.DesiredSize.Height;

        bool fits = oneLine <= 0 || wrapped <= oneLine * HeroTitleLargeMaxLines + 1;
        if (!fits)
        {
            HeroTitleText.FontSize = HeroTitleWrappedFontSize;
            HeroTitleText.LineHeight = HeroTitleWrappedLineHeight;
        }

        HeroTitleText.MaxLines = fits ? HeroTitleLargeMaxLines : HeroTitleWrappedMaxLines;

        // The measures above asked for sizes the layout never will, so it has to ask again.
        HeroTitleText.InvalidateMeasure();
    }

    private void ContentViewer_OnLoaded(object sender, RoutedEventArgs e)
    {
        Common.PropertyChanged += Common_OnPropertyChanged;
        // Kept, so the callback comes off the frame it went on even if the page has left it by Unloaded.
        _raisedFrame = Frame;
        if (_raisedFrame is not null) _frameMarginToken = _raisedFrame.RegisterPropertyChangedCallback(MarginProperty, (_, _) => RaiseToWindowTop());
        _headerVisibilityToken = HeaderGrid.RegisterPropertyChangedCallback(VisibilityProperty, (_, _) => RaiseToWindowTop());
        RaiseToWindowTop();
    }

    private void ContentViewer_OnUnloaded(object sender, RoutedEventArgs e)
    {
        Common.PropertyChanged -= Common_OnPropertyChanged;
        _raisedFrame?.UnregisterPropertyChangedCallback(MarginProperty, _frameMarginToken);
        _raisedFrame = null;
        HeaderGrid.UnregisterPropertyChangedCallback(VisibilityProperty, _headerVisibilityToken);
    }

    /// <summary>
    /// Raises the page past ContentFrame's top margin, so the hero runs to the window's top edge. MainPage deepens the
    /// margin while the app's name sits over the page, which moves the page's own title down without moving the hero.
    /// With no hero the page has a title instead, and what follows keeps its usual distance below it.
    /// In a light theme the hero stops below the title bar, whose dark buttons would be lost against it.
    /// </summary>
    private void RaiseToWindowTop()
    {
        double raise = HeaderGrid.Visibility == Visibility.Visible ? MainPage.ContentFrameTop
            : ActualTheme == ElementTheme.Light ? 0
            : Frame?.Margin.Top ?? 0;
        ContentViewer.Margin = new Thickness(0, -raise, 0, 0);
        ApplyPageScrollBarMargin();
    }

    private void ContentViewer_OnSizeChanged(object sender, SizeChangedEventArgs e)
    {
        ApplyPageScrollBarMargin();
    }

    private void Common_OnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(CommonViewModel.ScrollBarMargin))
        {
            ApplyPageScrollBarMargin();
        }
    }

    /// <summary>
    /// Keeps the page's scroll bar clear of the mini player, and below the caption buttons, which the page is raised
    /// under. The toolkit's attached property for this takes the first scroll bar it finds, and depth first that is a
    /// shelf's, inside the content, rather than the page's own beside it.
    /// </summary>
    private void ApplyPageScrollBarMargin()
    {
        _pageScrollBar ??= ContentViewer.FindDescendant<ScrollBar>(bar =>
            bar.Orientation == Orientation.Vertical && ReferenceEquals(bar.FindAscendant<ScrollViewer>(), ContentViewer));
        if (_pageScrollBar is not null)
        {
            Thickness margin = Common.ScrollBarMargin;
            margin.Top -= ContentViewer.Margin.Top;
            _pageScrollBar.Margin = margin;
        }
    }

    private void ClearRecentFlyout_OnOpened(object sender, object e)
    {
        ClearRecentCancelButton.Focus(FocusState.Programmatic);
    }

    private void ClearRecentFlyoutButton_OnClick(object sender, RoutedEventArgs e)
    {
        ClearRecentFlyout.Hide();
    }

    private void SelectDeselectAllKeyboardAccelerator_OnInvoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        if (ViewModel.Recent.Count > 0)
        {
            ViewModel.Selection.IsSelectionModeActive = true;
            _selectionCommand.ToggleSelection(RecentFilesGridView);
            args.Handled = true;
        }
    }
}
