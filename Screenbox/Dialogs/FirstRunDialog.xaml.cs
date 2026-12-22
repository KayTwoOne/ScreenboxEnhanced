using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.DependencyInjection;
using CommunityToolkit.WinUI.Controls;
using Microsoft.Extensions.Logging;
using Screenbox.Controls;
using Screenbox.Core.Contexts;
using Screenbox.Core.Enums;
using Screenbox.Core.Helpers;
using Screenbox.Core.ViewModels;
using Screenbox.Helpers;
using Windows.Foundation;
using Windows.Storage;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Automation;
using Windows.UI.Xaml.Automation.Peers;
using Windows.UI.Xaml.Controls;

namespace Screenbox.Dialogs;

/// <summary>
/// The three steps a new user is shown once, while the library is empty: folders, online posters and a colour theme.
/// Each one writes the same settings as the Settings page, so nothing here is out of reach later.
/// </summary>
public sealed partial class FirstRunDialog : ContentDialog
{
    private const int StepCount = 3;

    // Two columns need this much window. Below it the picture goes and the steps have the whole width.
    private const double TwoColumnWidth = 880;

    private static bool _isOpen;

    private readonly LibraryContext _library;
    private readonly List<(SettingsCard Card, Button Remove)> _rows = [];
    private List<string> _shownFolders = [];
    private int _step;
    private bool _isFinished;

    internal SettingsPageViewModel ViewModel { get; }

    private bool IsDark => ThemeOptionOrder.FromIndex(ViewModel.Theme) switch
    {
        ThemeOption.Light => false,
        ThemeOption.Auto => Application.Current.RequestedTheme == ApplicationTheme.Dark,
        _ => true
    };

    private bool IsUltraDark => ThemeOptionOrder.FromIndex(ViewModel.Theme) == ThemeOption.UltraDark;

    public FirstRunDialog()
    {
        ViewModel = Ioc.Default.GetRequiredService<SettingsPageViewModel>();
        _library = Ioc.Default.GetRequiredService<LibraryContext>();
        InitializeComponent();
        FlowDirection = GlobalizationHelper.GetFlowDirection();
        AddThemes();
        ShowStep();
        ApplySize();
    }

    /// <summary>Shows the steps, and makes sure that they never come back however they are closed.</summary>
    public static async Task ShowOnceAsync()
    {
        // The library can settle more than once while the steps are open.
        if (_isOpen) return;
        _isOpen = true;
        try
        {
            var dialog = new FirstRunDialog();
            await dialog.ViewModel.LoadLibraryLocations();
            dialog.ShowFolders();
            await dialog.ShowAsync();
            Ioc.Default.GetRequiredService<GeneralSettingsContext>().IsSetupDone = true;
            if (!dialog._isFinished) return;

            dialog.ViewModel.ChooseMetadataSources(dialog.AnimeSwitch.IsOn, dialog.KeyBox.Password);
            await dialog.ViewModel.ScanNewLibraryAsync();
        }
        catch (Exception e)
        {
            // Another dialog was open, for one. They are offered again the next time Home opens.
            DefaultLogging.CreateLogger<FirstRunDialog>().LogError(e, "Failed to show the first run's steps.");
        }
        finally
        {
            _isOpen = false;
        }
    }

    private void FirstRunDialog_OnOpened(ContentDialog sender, ContentDialogOpenedEventArgs args)
    {
        ViewModel.PropertyChanged += ViewModel_OnPropertyChanged;
        _library.PropertyChanged += Library_OnPropertyChanged;
        Window.Current.SizeChanged += Window_OnSizeChanged;
        NextButton.Focus(FocusState.Programmatic);
    }

    private void FirstRunDialog_OnClosed(ContentDialog sender, ContentDialogClosedEventArgs args)
    {
        ViewModel.PropertyChanged -= ViewModel_OnPropertyChanged;
        _library.PropertyChanged -= Library_OnPropertyChanged;
        Window.Current.SizeChanged -= Window_OnSizeChanged;
        ViewModel.OnNavigatedFrom();
    }

    private void ViewModel_OnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SettingsPageViewModel.VideoLocations)) ShowFolders();
    }

    private async void Library_OnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        // Each part of a library that is still being read arrives as a new list, and the rows say the same for all of them.
        if (e.PropertyName is nameof(LibraryContext.IsLoadingVideos)
            || (e.PropertyName is nameof(LibraryContext.Videos) && !_library.IsLoadingVideos))
            await Dispatcher.RunAsync(CoreDispatcherPriority.Low, ShowFolders);
    }

    private void Window_OnSizeChanged(object sender, WindowSizeChangedEventArgs e) => ApplySize();

    private void ApplySize()
    {
        Rect window = Window.Current.Bounds;
        bool hasPicture = window.Width >= TwoColumnWidth;
        Picture.Visibility = hasPicture ? Visibility.Visible : Visibility.Collapsed;
        PictureColumn.Width = new GridLength(hasPicture ? 5 : 0, GridUnitType.Star);
        StepGrid.Padding = hasPicture ? new Thickness(36, 32, 36, 32) : new Thickness(20, 24, 20, 24);
        LayoutRoot.Width = Math.Max(280, Math.Min(hasPicture ? 832 : 512, window.Width - 40));
        LayoutRoot.Height = Math.Max(240, Math.Min(540, window.Height - 72));
    }

    private void ShowStep()
    {
        (string title, string text) = _step switch
        {
            0 => (Strings.Resources.FirstRunFoldersTitle, Strings.Resources.FirstRunFoldersText),
            1 => (Strings.Resources.FirstRunPostersTitle, Strings.Resources.FirstRunPostersText),
            _ => (Strings.Resources.FirstRunLookTitle, Strings.Resources.FirstRunLookText)
        };
        StepText.Text = Strings.Resources.FirstRunStep(_step + 1, StepCount);
        AutomationProperties.SetName(StepText, $"{StepText.Text}. {title}. {text}");
        TitleText.Text = title;
        DescriptionText.Text = text;
        FoldersPanel.Visibility = _step == 0 ? Visibility.Visible : Visibility.Collapsed;
        PostersPanel.Visibility = _step == 1 ? Visibility.Visible : Visibility.Collapsed;
        LookPanel.Visibility = _step == 2 ? Visibility.Visible : Visibility.Collapsed;
        BackButton.Visibility = _step == 0 ? Visibility.Collapsed : Visibility.Visible;
        NextButton.Content = _step == StepCount - 1 ? Strings.Resources.FirstRunFinish : Strings.Resources.Next;
        StepViewer.ChangeView(null, 0, null, true);
    }

    private void MoveTo(int step)
    {
        // Back goes on the first step, and would take the keyboard's place with it.
        if (step == 0) NextButton.Focus(BackButton.FocusState);
        _step = step;
        ShowStep();
        FrameworkElementAutomationPeer.CreatePeerForElement(StepText)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }

    private void BackButton_OnClick(object sender, RoutedEventArgs e) => MoveTo(_step - 1);

    private void SkipButton_OnClick(object sender, RoutedEventArgs e) => Hide();

    private void NextButton_OnClick(object sender, RoutedEventArgs e)
    {
        if (_step < StepCount - 1)
        {
            MoveTo(_step + 1);
            return;
        }

        _isFinished = true;
        Hide();
    }

    private string DescribeFolder(StorageFolder folder) =>
        _library.IsLoadingVideos ? Strings.Resources.FirstRunReading : Strings.Resources.VideosFound(ViewModel.CountVideos(folder));

    private void ShowFolders()
    {
        // The same folders keep their rows, so a count that changes does not take the keyboard's place on a Remove button.
        if (_shownFolders.SequenceEqual(ViewModel.VideoLocations.Select(folder => folder.Path)))
        {
            for (int i = 0; i < _shownFolders.Count; i++) _rows[i].Card.Description = DescribeFolder(ViewModel.VideoLocations[i]);
            return;
        }

        FocusState focus = _rows.Select(row => row.Remove.FocusState).FirstOrDefault(state => state != FocusState.Unfocused);
        if (focus != FocusState.Unfocused) NextButton.Focus(focus);
        _shownFolders = ViewModel.VideoLocations.Select(folder => folder.Path).ToList();
        _rows.Clear();
        FolderRows.Children.Clear();
        foreach (StorageFolder folder in ViewModel.VideoLocations)
        {
            var remove = new Button
            {
                Content = Strings.Resources.Remove,
                Command = ViewModel.RemoveVideosFolderCommand,
                CommandParameter = folder
            };
            AutomationProperties.SetName(remove, Strings.Resources.RemoveNamedFolder(folder.DisplayName));
            var row = new SettingsCard
            {
                Header = folder.DisplayName,
                Description = DescribeFolder(folder),
                HeaderIcon = new FontIcon { Glyph = "\uE8B7" },
                Content = remove
            };
            _rows.Add((row, remove));
            FolderRows.Children.Add(row);
        }
    }

    [DynamicWindowsRuntimeCast(typeof(Style))]
    private void AddThemes()
    {
        string[] names =
        [
            Strings.Resources.ColourThemeEmber, Strings.Resources.ColourThemeMatinee, Strings.Resources.ColourThemeSilverScreen,
            Strings.Resources.ColourThemeTidepool, Strings.Resources.ColourThemeMosslight, Strings.Resources.ColourThemeAfterglow
        ];
        for (int i = 0; i < names.Length; i++)
        {
            int index = i;
            var swatch = new ColourThemeSwatch();
            swatch.Show((ColourThemeOption)i, IsDark, IsUltraDark);
            var button = new RadioButton
            {
                Content = names[i],
                GroupName = "FirstRunTheme",
                IsChecked = ViewModel.ColourTheme == i,
                Style = (Style)Application.Current.Resources["ColourThemeRadioButtonStyle"],
                Tag = swatch
            };
            AutomationProperties.SetName(button, names[i]);
            button.Checked += (_, _) =>
            {
                ViewModel.ColourTheme = index;
                ShowPicture();
            };
            Themes.Children.Add(button);
        }

        ShowPicture();
    }

    private void ShowPicture()
    {
        var theme = (ColourThemeOption)ViewModel.ColourTheme;
        ThemeColours colours = ColourThemes.GetColours(theme, IsDark, IsUltraDark);
        PictureBrush.Color = colours.Page;
        PictureTextBrush.Color = colours.Text;
        PictureSwatch.Show(theme, IsDark, IsUltraDark);
    }
}
