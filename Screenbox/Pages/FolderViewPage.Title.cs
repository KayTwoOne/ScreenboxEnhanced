using System;
using System.ComponentModel;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Screenbox.Controls;
using Screenbox.Core.Enums;
using Screenbox.Core.Helpers;
using Screenbox.Core.Models;
using Screenbox.Core.ViewModels;
using Windows.UI;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;

namespace Screenbox.Pages;

/// <summary>What the page adds for a show, a season or a film that was matched online.</summary>
public sealed partial class FolderViewPage
{
    /// <summary>How tall a show's years, summary and More usually are, held while they load so the seasons stay put.</summary>
    private const double IntroHeight = 178;

    /// <summary>The least room a title keeps beside the artwork, so a narrow window does not break words.</summary>
    private const double LeastTitleWidth = 240;

    /// <summary>88%: enough for a caption to be read on any picture.</summary>
    private const byte CaptionPlateAlpha = 224;

    // Long enough for a logo seen before, short enough that a slow connection still shows a title at once.
    private static readonly TimeSpan LogoPatience = TimeSpan.FromMilliseconds(600);

    private readonly DispatcherTimer _logoTimer = new() { Interval = LogoPatience };
    private long _frameMarginToken;
    private Frame? _raisedFrame;
    private CastView? _cast;
    private FilmCast? _filmCast;

    internal TitlePageViewModel Title { get; }

    private bool HasPosterColumn => ViewModel.HasPoster && Title.IsKindKnown && Title.Kind != TitlePageKind.Show;

    private void SetUpTitle()
    {
        Title.PropertyChanged += Title_OnPropertyChanged;
        Logo.IsReadableChanged += UpdateTitle;
        Art.Changed += MakeRoomForArt;
        SizeChanged += (_, _) => UpdateCastPadding();
        // Not in the markup: a radio button made there joins a group that reaches the page being left, and fails to load.
        EpisodesTab.IsChecked = true;
        _logoTimer.Tick += (_, _) => ShowTitleText();
        Loaded += (_, _) =>
        {
            // Kept, so the callback comes off the frame it went on even if the page has left it by Unloaded.
            _raisedFrame = Frame;
            if (_raisedFrame is not null) _frameMarginToken = _raisedFrame.RegisterPropertyChangedCallback(MarginProperty, (_, _) => RaiseArt());
            RaiseArt();
        };
        Unloaded += (_, _) =>
        {
            _logoTimer.Stop();
            _raisedFrame?.UnregisterPropertyChangedCallback(MarginProperty, _frameMarginToken);
            _raisedFrame = null;
        };
    }

    /// <summary>Lifts the artwork past the frame's top margin, to the window's top edge.</summary>
    private void RaiseArt()
    {
        Art.Margin = new Thickness(0, -(Frame?.Margin.Top ?? 0), 0, 0);
        MakeRoomForArt();
    }

    /// <summary>Works out whether the folder is a show or a season, then loads what that needs.</summary>
    private async Task OpenTitleAsync()
    {
        // async: an exception here would otherwise be lost, and must never stop the folder from opening.
        try
        {
            bool isVideoFolder = HeaderVisibility == Visibility.Visible && ViewModel.Library == MediaPlaybackType.Video;
            await Title.FindAsync(isVideoFolder ? ViewModel.CurrentFolder?.Path : null);
            await Title.LoadAsync();
        }
        catch (Exception e)
        {
            _logger.LogError(e, "Failed to open a show's page.");
        }
    }

    private async void Title_OnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(TitlePageViewModel.IsKindKnown):
                if (Title.Kind != TitlePageKind.None && Title.IsLoadingDetails)
                {
                    // The title waits a moment for its logo, or the text would show first and then change.
                    TitleText.Opacity = 0;
                    _logoTimer.Start();
                    Art.Reserve();
                }

                // Not now: this runs before the page's own bindings have made room for the poster it lands on.
                if (ViewModel.IsPosterKnown) _ = Dispatcher.RunAsync(CoreDispatcherPriority.Normal, SettleHeader);
                break;
            case nameof(TitlePageViewModel.Kind):
                UpdateTabNavigation();
                if (Title.IsKindKnown) HeaderArt.Visibility = Visibility.Collapsed;
                UpdateIntro();

                // Not in the markup, for the same reason as the tabs: it has radio buttons.
                if (Title.Kind == TitlePageKind.Film)
                {
                    FilmCastHost.Child = _filmCast ??= new FilmCast(Title) { PlateColor = CaptionPlate.Color };
                    FilesHeading.Visibility = Visibility.Visible;
                    ViewModel.ShowWideTiles();
                }

                break;
            case nameof(TitlePageViewModel.SeasonCount):
                UpdateIntro();
                break;
            case nameof(TitlePageViewModel.Details) when Title.Details is { } details:
                UpdateIntro();
                if (details.GetArtUrl(Title.Season) is { } art) Art.Show(art);
                if (details.LogoUrl is not { } logo) break;
                try
                {
                    await Logo.LoadAsync(logo, Title.Name);
                }
                catch (Exception ex)
                {
                    // No connection, or not a picture. The name stays as text.
                    _logger.LogWarning("Could not show a show's logo ({ExceptionType}).", ex.GetType().Name);
                    ShowTitleText();
                }

                break;
            case nameof(TitlePageViewModel.HasCast) when !Title.HasCast:
                // Nobody is listed, so the tabs go.
                EpisodesTab.IsChecked = true;
                break;
            case nameof(TitlePageViewModel.IsLoadingDetails) when !Title.IsLoadingDetails:
                if (Title.Details?.LogoUrl is null) ShowTitleText();
                if (Title.Details?.GetArtUrl(Title.Season) is null) Art.Hide();
                break;
        }
    }

    /// <summary>Runs once the page knows what it is about and whether it has a poster.</summary>
    private void SettleHeader()
    {
        LandOpenedArt();

        // Coming back, the page is where it was left, and the button would scroll it to the top.
        if (Title.Kind != TitlePageKind.Film || _isReturning) return;

        // The list would take the focus down to the file, past the button most people came for.
        UpdateLayout();
        AutoFocus.Target = (HeaderFilmPlay.Visibility == Visibility.Visible ? HeaderFilmPlay : ColumnFilmPlay).Button;
        if (FocusManager.GetFocusedElement() is not TextBox) AutoFocus.Target.Focus(FocusState.Programmatic);
    }

    private void ShowTitleText()
    {
        _logoTimer.Stop();
        TitleText.Opacity = 1;
    }

    private void UpdateIntro()
    {
        if (Title.Kind is TitlePageKind.Show or TitlePageKind.Film && Title.Details is { } details) Intro.Show(details, Title.SeasonCount);
    }

    /// <summary>Shows the logo, or the folder's name when there is none, the theme would hide it, or only the name tells the season.</summary>
    private void UpdateTitle()
    {
        bool showsLogo = Logo.IsReadable && !Title.HasOwnName;
        LogoTitle.Visibility = showsLogo ? Visibility.Visible : Visibility.Collapsed;
        TitleText.Visibility = showsLogo ? Visibility.Collapsed : HeaderVisibility;
        ShowTitleText();
    }

    /// <summary>
    /// Ends the title, the path and the summary before they reach the artwork, or in a narrow window starts them below it,
    /// and puts a plate behind the tabs and the tiles' captions, which can run into it.
    /// </summary>
    private void MakeRoomForArt()
    {
        double clear = Art.ClearRadius;
        double paddings = TitleText.Padding.Left + TitleText.Padding.Right;
        double textWidth = clear > 0 && !Art.IsNarrow
            ? Math.Max(LeastTitleWidth, ActualWidth - clear - TitleText.Padding.Left)
            : double.PositiveInfinity;
        TitleHost.Margin = new Thickness(0, Art.IsNarrow ? Math.Max(0, clear + Art.Margin.Top) : 0, 0, 0);
        TitleText.MaxLines = clear > 0 ? 3 : 2;
        TitleText.MaxWidth = LogoTitle.MaxWidth = textWidth + paddings;
        Intro.MaxWidth = BreadcrumbBar.MaxWidth = textWidth;
        CaptionPlate.Color = Art.IsShowing ? Art.PageColor with { A = CaptionPlateAlpha } : Colors.Transparent;
        _cast?.PlateColor = CaptionPlate.Color;
        _filmCast?.PlateColor = CaptionPlate.Color;
    }

    private void TitleTab_OnChecked(object sender, RoutedEventArgs e)
    {
        bool showsCast = CastTab.IsChecked == true;
        if (showsCast && _cast is null)
        {
            CastHost.Child = _cast = new CastView(Title) { PlateColor = CaptionPlate.Color };
            UpdateCastPadding();
        }

        CastHost.Visibility = showsCast ? Visibility.Visible : Visibility.Collapsed;
        FolderView.Visibility = showsCast ? Visibility.Collapsed : Visibility.Visible;
        Skeleton.Opacity = showsCast ? 0 : 1;
        if ((showsCast ? _cast?.ScrollViewer : _scrollViewer) is { } scrollViewer) Art.Follow(scrollViewer);
    }

    private void UpdateCastPadding()
    {
        if (_cast is not null) _cast.Padding = IsNarrow(Common.NavigationViewDisplayMode) ? new Thickness(16, 0, 16, 0) : new Thickness(56, 0, 56, 0);
    }

    private Visibility GetTabsVisibility(TitlePageKind kind, bool hasCast) =>
        kind == TitlePageKind.Season && hasCast ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Whether a message about the episodes shows, which would otherwise lie under the cast.</summary>
    private bool IsMessageOpen(bool isWanted, bool? isCastChosen) => isWanted && isCastChosen != true;

    private string GetTabCount(int count) => count > 0 ? count.ToString() : string.Empty;

    private string GetTabName(string name, int count) => count > 0 ? $"{name}, {count}" : name;

    private string GetSeasonTitle(int? season) =>
        season switch
        {
            null => string.Empty,
            0 => Strings.Resources.Specials,
            { } number => Strings.Resources.SeasonNumber(number)
        };

    private Visibility GetSeasonVisibility(TitlePageKind kind, int? season) =>
        kind == TitlePageKind.Season && season is not null ? Visibility.Visible : Visibility.Collapsed;

    private static bool IsNarrow(NavigationViewDisplayMode mode) => mode == NavigationViewDisplayMode.Minimal;

    private double GetLogoWidth(TitlePageKind kind, NavigationViewDisplayMode mode) =>
        kind == TitlePageKind.Season ? IsNarrow(mode) ? 204 : 285 : IsNarrow(mode) ? 290 : 380;

    private double GetLogoHeight(TitlePageKind kind, NavigationViewDisplayMode mode) =>
        kind == TitlePageKind.Season ? IsNarrow(mode) ? 60 : 84 : IsNarrow(mode) ? 86 : 112;

    private Visibility GetPosterColumnVisibility(bool hasPoster, bool isKindKnown, TitlePageKind kind) =>
        HasPosterColumn ? Visibility.Visible : Visibility.Collapsed;

    private Visibility GetIntroVisibility(TitlePageKind kind, bool isLoading, TitleDetails? details) =>
        kind is TitlePageKind.Show or TitlePageKind.Film && (isLoading || details is not null) ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>The cast and the files after a film's have their own room above them.</summary>
    private Thickness GetIntroMargin(TitlePageKind kind) => new(0, 0, 0, kind == TitlePageKind.Film ? 0 : 24);

    private Visibility GetFilmVisibility(TitlePageKind kind) => kind == TitlePageKind.Film ? Visibility.Visible : Visibility.Collapsed;

    private Visibility GetHeaderPlayVisibility(TitlePageKind kind, bool isPosterKnown, bool hasPoster, Visibility posterColumn) =>
        kind == TitlePageKind.Film && isPosterKnown && !(hasPoster && posterColumn == Visibility.Visible) ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>The disc or copy left part way through, or else the first.</summary>
    private MediaViewModel? GetFilmToPlay(StorageItemViewModel? resumeItem, MediaViewModel? film) =>
        film is not null && resumeItem?.Media is { Described.Kind: MediaNameKind.Film } started ? started : film;

    private void FilmPlay_OnClick(object sender, RoutedEventArgs e)
    {
        if (((FilmPlay)sender).Film is { } film) ViewModel.PlayFilm(film);
    }

    /// <summary>The message about a folder that could not be read takes this room.</summary>
    private Visibility GetListHeaderVisibility(bool hasLoadError) => hasLoadError ? Visibility.Collapsed : Visibility.Visible;

    /// <summary>A film's page is already full above its one file, with a placeholder of its own for the cast.</summary>
    private bool IsSkeletonActive(bool isWaiting, TitlePageKind kind) => isWaiting && kind != TitlePageKind.Film;

    private double GetIntroMinHeight(bool isLoading) => isLoading ? IntroHeight : 0;

    private Thickness GetSkeletonMargin(TitlePageKind kind) => new(0, kind == TitlePageKind.Show ? 16 + IntroHeight : 16, 0, 0);
}
