using System;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.Extensions.Logging;
using Screenbox.Core.Helpers;
using Screenbox.Core.Models;
using Screenbox.Core.Services;
using Screenbox.Helpers;
using Windows.Foundation;
using Windows.Globalization.DateTimeFormatting;
using Windows.System;
using Windows.UI.Text;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Automation;
using Windows.UI.Xaml.Automation.Peers;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Documents;

namespace Screenbox.Dialogs;

/// <summary>Shows the release notes of the version that is installed, or of a newer one, over the page.</summary>
public sealed partial class WhatsNewDialog : ContentDialog
{
    private static readonly Uri AllVersionsPage = new("https://github.com/KayTwoOne/ScreenboxEnhanced/releases");

    // The sizes in the mock-up, and what the title, the buttons and the edges need around them.
    private const double BodyWidth = 472;
    private const double NotesHeight = 420;
    private const double WidthAround = 74;
    private const double HeightAround = 260;

    private readonly IUpdateService _updateService = Ioc.Default.GetRequiredService<IUpdateService>();
    private readonly Version? _version;

    [DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    private WhatsNewDialog(Version? version)
    {
        InitializeComponent();
        FlowDirection = GlobalizationHelper.GetFlowDirection();
        RequestedTheme = ((FrameworkElement)Window.Current.Content).RequestedTheme;
        _version = version;
        SetHeading(version ?? _updateService.CurrentVersion);
        ApplySize();
    }

    /// <summary>Shows the dialog, or nothing when another one is already open.</summary>
    /// <param name="version">The version to show the notes of, or null for the one that is installed.</param>
    public static async Task ShowNotesAsync(Version? version = null)
    {
        try
        {
            var dialog = new WhatsNewDialog(version);
            WindowSizeChangedEventHandler onSizeChanged = (_, _) => dialog.ApplySize();
            Window.Current.SizeChanged += onSizeChanged;
            try
            {
                await dialog.ShowAsync();
            }
            finally
            {
                Window.Current.SizeChanged -= onSizeChanged;
            }
        }
        catch (Exception e)
        {
            DefaultLogging.CreateLogger<WhatsNewDialog>().LogError(e, "Failed to show the release notes.");
        }
    }

    private void SetHeading(Version version)
    {
        string heading = Strings.Resources.WhatsNewTitle(version.ToString());
        Title = heading;
        AutomationProperties.SetName(NotesViewer, heading);
    }

    /// <summary>Keeps one width while loading and after, and only the notes scroll, however small the window is.</summary>
    private void ApplySize()
    {
        Rect window = Window.Current.Bounds;
        Body.Width = Math.Clamp(window.Width - WidthAround, 0, BodyWidth);
        NotesViewer.MaxHeight = Math.Clamp(window.Height - HeightAround, 80, NotesHeight);
    }

    private async void WhatsNewDialog_OnPrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        try
        {
            await Launcher.LaunchUriAsync(AllVersionsPage);
        }
        catch (Exception e)
        {
            DefaultLogging.CreateLogger<WhatsNewDialog>().LogError(e, "Failed to open the releases page.");
        }
    }

    // An exception escaping an async void handler ends the app with no crash record.
    private async void WhatsNewDialog_OnOpened(ContentDialog sender, ContentDialogOpenedEventArgs args)
    {
        try
        {
            if (await _updateService.GetReleaseNotesAsync(CancellationToken.None, _version) is { } notes)
            {
                ShowNotes(notes);
                return;
            }
        }
        catch (Exception e)
        {
            DefaultLogging.CreateLogger<WhatsNewDialog>().LogError(e, "Failed to load the release notes.");
        }

        LoadingRing.IsActive = false;
        LoadingRing.Visibility = Visibility.Collapsed;
        StatusText.Text = Strings.Resources.WhatsNewNoAnswer;
        AnnouncementHelper.Announce(StatusText, StatusText.Text);
    }

    private void ShowNotes(ReleaseNotes notes)
    {
        foreach (ReleaseNotesBlock block in ReleaseNotesParser.Parse(notes.Markdown)) Blocks.Children.Add(CreateBlock(block));

        SetHeading(notes.Version);
        if (notes.Published is { } published)
        {
            ReleasedText.Text = Strings.Resources.WhatsNewReleased(new DateTimeFormatter("day month year").Format(published));
        }
        else
        {
            ReleasedText.Visibility = Visibility.Collapsed;
        }

        LoadingRing.IsActive = false;
        StatusPanel.Visibility = Visibility.Collapsed;
        NotesPanel.Visibility = Visibility.Visible;
        // Kept notes are here before the dialog chooses what to focus, and it would choose them, not Close.
        DispatcherQueue.GetForCurrentThread().TryEnqueue(DispatcherQueuePriority.Low, FocusClose);
        AnnouncementHelper.Announce(ReleasedText, $"{Title}. {ReleasedText.Text}");
    }

    [DynamicWindowsRuntimeCast(typeof(Button))]
    private void FocusClose() => (GetTemplateChild("CloseButton") as Button)?.Focus(FocusState.Programmatic);

    [DynamicWindowsRuntimeCast(typeof(Style))]
    private static FrameworkElement CreateBlock(ReleaseNotesBlock block)
    {
        var bodyStyle = (Style)Application.Current.Resources["BodyTextBlockStyle"];
        var text = new TextBlock { Style = bodyStyle, LineHeight = 21 };
        if (block.IsHeading)
        {
            // The page's section heading, smaller, as it sits under the dialog's own.
            text = new TextBlock
            {
                Style = (Style)Application.Current.Resources["SectionHeaderTextBlockStyle"],
                FontSize = 25,
                LineHeight = 28,
                Margin = new Thickness(0, 20, 0, 10)
            };
            AutomationProperties.SetHeadingLevel(text, AutomationHeadingLevel.Level3);
        }

        foreach (ReleaseNotesRun part in block.Runs)
        {
            var run = new Run { Text = part.Text };
            if (part.IsBold) run.FontWeight = FontWeights.ExtraBold;
            if (part.Link is null)
            {
                text.Inlines.Add(run);
                continue;
            }

            var link = new Hyperlink { NavigateUri = part.Link };
            link.Inlines.Add(run);
            text.Inlines.Add(link);
        }

        if (block.IsHeading) return text;
        if (block.Marker is null)
        {
            text.Margin = new Thickness(0, 0, 0, 11);
            return text;
        }

        var marker = new TextBlock { Style = bodyStyle, LineHeight = 21, Text = block.Marker, Margin = new Thickness(0, 0, 8, 0) };
        // A bullet says nothing aloud that a number would.
        if (!char.IsDigit(block.Marker[0])) AutomationProperties.SetAccessibilityView(marker, AccessibilityView.Raw);

        var row = new Grid { Margin = new Thickness(0, 0, 0, 11) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto, MinWidth = 18 });
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.Children.Add(marker);
        Grid.SetColumn(text, 1);
        row.Children.Add(text);
        return row;
    }
}
