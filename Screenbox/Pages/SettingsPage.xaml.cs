using System;
using System.ComponentModel;
using System.Linq;
using CommunityToolkit.Mvvm.DependencyInjection;
using Screenbox.Controls;
using Screenbox.Core.Enums;
using Screenbox.Core.Helpers;
using Screenbox.Core.Models;
using Screenbox.Core.ViewModels;
using Screenbox.Helpers;
using Windows.ApplicationModel;
using Windows.Globalization;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Automation.Peers;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Documents;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Navigation;

using ColorChangedEventArgs = Microsoft.UI.Xaml.Controls.ColorChangedEventArgs;
using ColorPicker = Microsoft.UI.Xaml.Controls.ColorPicker;

// The Blank Page item template is documented at https://go.microsoft.com/fwlink/?LinkId=234238

namespace Screenbox.Pages;

/// <summary>
/// An empty page that can be used on its own or navigated to within a Frame.
/// </summary>
public sealed partial class SettingsPage : Page
{
    private const string SystemDefaultLanguage = "LanguageSystemDefault";

    internal SettingsPageViewModel ViewModel => (SettingsPageViewModel)DataContext;

    internal CommonViewModel Common { get; }

    // The view model uses an empty string for "system default". Using that value directly in the
    // ComboBox would result in a blank selected item on first launch.
    private string SelectedLanguage
    {
        get => string.IsNullOrEmpty(ViewModel.Language) ? SystemDefaultLanguage : ViewModel.Language;
        set => ViewModel.Language = value.Equals(SystemDefaultLanguage) ? string.Empty : value;
    }

    private string[] VlcCommandLineHelpTextParts { get; }

    private string[] LanguageOptions => _languageOptions;

    private static readonly string[] _languageOptions = [SystemDefaultLanguage, .. ApplicationLanguages.ManifestLanguages];

    private static readonly DependencyProperty WindowsAllowsMotionProperty = DependencyProperty.Register(
        nameof(WindowsAllowsMotion), typeof(bool), typeof(SettingsPage), new PropertyMetadata(true));

    /// <summary>Whether Windows' Animation effects setting is on, for the Follow Windows description.</summary>
    private bool WindowsAllowsMotion
    {
        get => (bool)GetValue(WindowsAllowsMotionProperty);
        set => SetValue(WindowsAllowsMotionProperty, value);
    }

    /// <summary>The drawn windows, in the order of <see cref="ColourThemeOption"/>.</summary>
    private readonly ColourThemeSwatch[] _themeSwatches;

    public SettingsPage()
    {
        this.InitializeComponent();
        DataContext = Ioc.Default.GetRequiredService<SettingsPageViewModel>();
        Common = Ioc.Default.GetRequiredService<CommonViewModel>();

        var helpText = Strings.Resources.VlcCommandLineHelpText;
        VlcCommandLineHelpTextParts = helpText.Contains("{0}")
            ? helpText.Split("{0}").Select(s => s.Trim()).Take(2).ToArray()
            : new[] { helpText, string.Empty };

        _themeSwatches = [EmberThemeSwatch, MatineeThemeSwatch, SilverScreenThemeSwatch, TidepoolThemeSwatch, MosslightThemeSwatch, AfterglowThemeSwatch];
        ActualThemeChanged += (_, _) => UpdateAccentPreview();

        if (!MotionHelper.IsMotionAllowed) ContentRoot.ChildrenTransitions.Clear();
        MotionHelper.FollowMotion(this, () => WindowsAllowsMotion = AppearanceResources.WindowsAllowsMotion);
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        AppearanceResources.AccentChanged += UpdateAccentPreview;
        ViewModel.PropertyChanged += ViewModel_OnPropertyChanged;
        UpdateAccentPreview();
        await ViewModel.LoadLibraryLocations();
        await ViewModel.LoadFrameCaptureFolderAsync();
        await AudioVisualSelector.ViewModel.InitializeVisualizers();
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        base.OnNavigatedFrom(e);
        AppearanceResources.AccentChanged -= UpdateAccentPreview;
        ViewModel.PropertyChanged -= ViewModel_OnPropertyChanged;
        ViewModel.OnNavigatedFrom();
    }

    [DynamicWindowsRuntimeCast(typeof(Button))]
    private void ShowAgain_OnClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: HiddenItem item }) return;

        // The button goes with its row, so the keyboard goes back to the list's heading first.
        if (FocusManager.FindFirstFocusableElement(HiddenItemsExpander) is { } heading)
        {
            _ = FocusManager.TryFocusAsync(heading, FocusState.Programmatic);
        }

        // Open with nothing in it, the list would be an empty strip.
        if (ViewModel.HiddenItems.Count == 1) HiddenItemsExpander.IsExpanded = false;
        ViewModel.ShowAgainCommand.Execute(item);
    }

    private string GetScanLabel(MetadataScanProgress progress) => progress.FolderCount == 0
        ? Strings.Resources.SettingsMetadataScanStarting
        : Strings.Resources.SettingsMetadataScanProgress(progress.Folder, progress.FolderCount);

    private string GetTmdbKeyText(TmdbKeyState state) => state switch
    {
        TmdbKeyState.Works => Strings.Resources.SettingsMetadataTmdbKeyWorks,
        TmdbKeyState.Refused => Strings.Resources.SettingsMetadataTmdbKeyRefused,
        TmdbKeyState.NoAnswer => Strings.Resources.SettingsMetadataTmdbKeyNoAnswer,
        _ => string.Empty
    };

    private Visibility GetTmdbKeyTextVisibility(TmdbKeyState state) =>
        state == TmdbKeyState.Unknown ? Visibility.Collapsed : Visibility.Visible;

    private bool IsPortrait(int shape) => shape == (int)PosterShapeOption.Portrait;

    private double GetPreviewTileWidth(int shape, int size) =>
        AppearanceResources.GetTileSize(IsPortrait(shape) ? "PosterGridViewItemWidth" : "WideGridViewItemWidth", size);

    private double GetPreviewTileArtHeight(int shape, int size) =>
        AppearanceResources.GetTileSize(IsPortrait(shape) ? "PosterGridViewItemThumbnailHeight" : "WideGridViewItemThumbnailHeight", size);

    private string GetPreviewCaption(int shape) =>
        IsPortrait(shape) ? Strings.Resources.UnwatchedOfCount(9, 46) : Strings.Resources.AppearancePreviewCaption;

    private double GetPreviewIconSize(int shape) => FolderViewPage.GetPlaceholderIconSize(IsPortrait(shape));

    private string GetScanButtonText(bool isScanning) =>
        isScanning ? Strings.Resources.SettingsMetadataScanStop : Strings.Resources.SettingsMetadataScanNowHeader;

    private async void ManageSystemIndexingCard_Click(object sender, Windows.UI.Xaml.RoutedEventArgs e)
    {
        await Windows.System.Launcher.LaunchUriAsync(new Uri("ms-settings:search"));
    }

    private async void DefaultAppButton_OnClick(object sender, RoutedEventArgs e)
    {
        // Windows 10 does not know the parameter and opens the whole list instead.
        await Windows.System.Launcher.LaunchUriAsync(new Uri(
            $"ms-settings:defaultapps?registeredAUMID={Uri.EscapeDataString(AppInfo.Current.AppUserModelId)}"));
    }

    private string GetUpdateText(UpdateState state) => state switch
    {
        UpdateState.UpToDate => Strings.Resources.SettingsUpdatesNewest(ViewModel.CurrentVersion),
        UpdateState.Available => Strings.Resources.SettingsUpdatesAvailable(ViewModel.NewerVersion, ViewModel.CurrentVersion),
        UpdateState.NoAnswer => Strings.Resources.SettingsUpdatesNoAnswer,
        _ => Strings.Resources.SettingsUpdatesCurrent(ViewModel.CurrentVersion)
    };

    private string GetUpdateButtonText(UpdateState state) =>
        state == UpdateState.Available ? Strings.Resources.SettingsUpdatesOpen : Strings.Resources.SettingsUpdatesCheckNow;

    private void ViewModel_OnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SettingsPageViewModel.UpdateState) && ViewModel.UpdateState != UpdateState.Unknown)
        {
            FrameworkElementAutomationPeer.CreatePeerForElement(UpdateText)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        }

        // Moving between Dark and Ultra dark changes neither the page's theme nor the accent, but it does change the cards.
        if (e.PropertyName == nameof(SettingsPageViewModel.Theme)) UpdateThemeSwatches();
    }

    private string GetFollowMotionDescription(bool windowsAllowsMotion) =>
        windowsAllowsMotion ? Strings.Resources.SettingsFollowWindowsMotionOn : Strings.Resources.SettingsFollowWindowsMotionOff;

    private string GetReduceMotionDescription(bool followsWindows) =>
        followsWindows ? Strings.Resources.SettingsReduceMotionUnavailable : Strings.Resources.SettingsReduceMotionDescription;

    /// <summary>
    /// A card's choices in four columns, or two when four do not fit: three would leave Bar size's 125% alone. Every
    /// card switches at the same width, so the choices stay one width down the page.
    /// </summary>
    [DynamicWindowsRuntimeCast(typeof(Microsoft.UI.Xaml.Controls.RadioButtons))]
    private void ChoiceRadioButtons_OnSizeChanged(object sender, SizeChangedEventArgs e)
    {
        double choiceWidth = (double)Resources["SettingsChoiceWidth"];
        double spacing = (double)Resources["SettingsChoiceSpacing"];
        ((Microsoft.UI.Xaml.Controls.RadioButtons)sender).MaxColumns = e.NewSize.Width >= 4 * choiceWidth + 3 * spacing ? 4 : 2;
    }

    private CornerRadius GetButtonCorners(int shape) => new(ButtonShapes.GetTallControlRadius((ButtonShapeOption)shape));

    /// <summary>Draws each theme's card as the chosen app theme would show it, before the restart Ultra dark needs.</summary>
    private void UpdateThemeSwatches()
    {
        bool isDarkTheme = ActualTheme != ElementTheme.Light;
        bool isUltraDark = ThemeOptionOrder.FromIndex(ViewModel.Theme) == ThemeOption.UltraDark;
        for (int i = 0; i < _themeSwatches.Length; i++)
        {
            _themeSwatches[i].Show((ColourThemeOption)i, isDarkTheme, isUltraDark);
        }
    }

    private bool IsOption(int value, int option) => value == option;

    private double GetBarScale(int size) => PlayBarLayouts.GetScale((PlayBarSizeOption)size);

    private Visibility DiscordStatusVisibility(bool isEnabled, DiscordStatus status) =>
        isEnabled && status != DiscordStatus.None ? Visibility.Visible : Visibility.Collapsed;

    private Visibility DiscordConnectedVisibility(DiscordStatus status) =>
        status == DiscordStatus.Connected ? Visibility.Visible : Visibility.Collapsed;

    private string DiscordStatusText(DiscordStatus status) => status switch
    {
        DiscordStatus.Connected => Strings.Resources.SettingsDiscordStatusConnected,
        DiscordStatus.DiscordNotRunning => Strings.Resources.SettingsDiscordStatusNotRunning,
        DiscordStatus.HelperFailed => Strings.Resources.SettingsDiscordStatusHelperFailed,
        _ => string.Empty
    };

    /// <summary>
    /// Shows the colours and figures for the theme and accent in use: the cards, the swatches, the tile's corners, the note when
    /// <see cref="AccentPalette"/> had to change the colour, and the two measured contrast ratios.
    /// </summary>
    private void UpdateAccentPreview()
    {
        bool isDarkTheme = ActualTheme != ElementTheme.Light;
        AccentPalette palette = AppearanceResources.CreatePalette(isDarkTheme);
        var theme = (ColourThemeOption)ViewModel.ColourTheme;

        UpdateThemeSwatches();
        PreviewTile.SetPreviewCorners(ColourThemes.Get(theme).TileRadius);
        ThemeAccentSwatchBrush.Color = ColourThemes.GetColours(theme, isDarkTheme, isUltraDark: false).Accent;
        EmberSwatchBrush.Color = ColourThemes.GetColours(ColourThemeOption.Ember, isDarkTheme, isUltraDark: false).Accent;
        WindowsSwatchBrush.Color = AppearanceResources.WindowsAccent;
        CustomSwatchBrush.Color = AccentPalette.Resolve(AccentOption.Custom, ViewModel.CustomAccent, default);

        bool wasAdjusted = AccentAdjustedNote.Visibility == Visibility.Visible;
        AccentAdjustedText.Text = isDarkTheme ? Strings.Resources.AccentColourLightened : Strings.Resources.AccentColourDarkened;
        AccentAdjustedNote.Visibility = palette.IsAdjusted ? Visibility.Visible : Visibility.Collapsed;
        if (palette.IsAdjusted && !wasAdjusted)
        {
            // The note is a live region, which screen readers only announce when told it changed.
            FrameworkElementAutomationPeer.CreatePeerForElement(AccentAdjustedText)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        }

        LabelContrastRun.Text = Strings.Resources.ContrastRatio(palette.LabelContrast);
        PageContrastRun.Text = Strings.Resources.ContrastRatio(palette.PageContrast);
    }

    // Each theme button carries its swatch in Tag, and _themeSwatches lists them in ColourThemeOption order.
    private void ThemeButton_Checked(object sender, RoutedEventArgs e) => ViewModel.ColourTheme = Array.IndexOf(_themeSwatches, ((RadioButton)sender).Tag);

    private void ThemeAccentButton_Checked(object sender, RoutedEventArgs e) => ViewModel.AccentMode = (int)AccentOption.Theme;

    private void EmberAccentButton_Checked(object sender, RoutedEventArgs e) => ViewModel.AccentMode = (int)AccentOption.Ember;

    private void WindowsAccentButton_Checked(object sender, RoutedEventArgs e) => ViewModel.AccentMode = (int)AccentOption.Windows;

    private void CustomAccentButton_Checked(object sender, RoutedEventArgs e) => ViewModel.AccentMode = (int)AccentOption.Custom;

    private void CustomAccentButton_Click(object sender, RoutedEventArgs e)
    {
        CustomAccentPicker.Color = AccentPalette.Resolve(AccentOption.Custom, ViewModel.CustomAccent, default);
        FlyoutBase.ShowAttachedFlyout(CustomAccentButton);
    }

    private void CustomAccentPicker_ColorChanged(ColorPicker sender, ColorChangedEventArgs args)
    {
        ViewModel.CustomAccent = AccentPalette.ToHex(args.NewColor);
    }

    private void PreviewTile_Loaded(object sender, RoutedEventArgs e)
    {
        PreviewTile.ShowAsPreview();
    }

    private void LanguageComboBox_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        ApplicationLanguages.PrimaryLanguageOverride = ViewModel.Language;
    }

    private void ChangeFrameCaptureLocationHyperlink_OnClick(Hyperlink sender, HyperlinkClickEventArgs args)
    {
        ViewModel.ChangeFrameCaptureLocationCommand.Execute(null);
    }
}
