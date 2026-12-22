using System;
using System.Collections.Generic;
using System.Linq;
using Screenbox.Core.Models;
using Screenbox.Helpers;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Screenbox.Controls;

/// <summary>A show's years, seasons and genres, and the start of its summary, which More opens. Home shows the summary alone.</summary>
public sealed partial class TitleIntro : UserControl
{
    private const int MostGenres = 3;

    /// <summary>Gets or sets how many lines of the summary show before More is pressed.</summary>
    public int ClosedLines { get; set; } = 4;

    public TitleIntro()
    {
        this.InitializeComponent();
        ShowSummary(null);
    }

    public void Show(TitleDetails details, int seasons)
    {
        List<string> parts = [];
        if (details.FirstYear is { } first)
        {
            // A season that has only been announced is not one to count.
            int last = Math.Min(details.LastYear ?? first, DateTime.Now.Year);
            parts.Add(last > first ? Strings.Resources.TitleYears(first.ToString(), last.ToString()) : first.ToString());
        }

        if (seasons > 0) parts.Add(Strings.Resources.SeasonsCount(seasons));
        if (details.Genres.Count > 0) parts.Add(string.Join(", ", details.Genres.Take(MostGenres).Select(GenreNames.Get)));
        MetaText.Text = string.Join(" \u00B7 ", parts);
        MetaText.Visibility = parts.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        ShowSummary(details.Synopsis);
    }

    /// <summary>Shows a summary, closed, or takes it away.</summary>
    public void ShowSummary(string? summary)
    {
        SetOpen(false);
        // Without its blank lines, which would take up most of the few there are.
        SummaryText.Text = string.Join('\n', (summary ?? string.Empty).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        SummaryText.Visibility = SummaryText.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        // The event only tells of a change, and this summary can be cut off just as the last one was.
        MoreButton.Visibility = SummaryText.Text.Length > 0 && SummaryText.IsTextTrimmed ? Visibility.Visible : Visibility.Collapsed;
    }

    private void SetOpen(bool isOpen)
    {
        SummaryText.MaxLines = isOpen ? 0 : ClosedLines;
        MoreButton.Content = isOpen ? Strings.Resources.ShowLess : Strings.Resources.More;
    }

    private void SummaryText_OnIsTextTrimmedChanged(TextBlock sender, IsTextTrimmedChangedEventArgs args)
    {
        // Open, nothing is trimmed, and the button has to stay to close it again.
        if (SummaryText.MaxLines == ClosedLines) MoreButton.Visibility = sender.IsTextTrimmed ? Visibility.Visible : Visibility.Collapsed;
    }

    private void MoreButton_OnClick(object sender, RoutedEventArgs e) => SetOpen(SummaryText.MaxLines == ClosedLines);
}
