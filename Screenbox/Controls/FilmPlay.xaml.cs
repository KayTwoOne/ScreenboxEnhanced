using System;
using Screenbox.Core.ViewModels;
using Screenbox.Helpers;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Screenbox.Controls;

/// <summary>A film page's one button to play, with how far it has been watched. Its content alignment is the button's.</summary>
public sealed partial class FilmPlay : UserControl
{
    public static readonly DependencyProperty FilmProperty = DependencyProperty.Register(
        nameof(Film), typeof(MediaViewModel), typeof(FilmPlay), new PropertyMetadata(null));

    /// <summary>Gets or sets the film.</summary>
    public MediaViewModel? Film
    {
        get => (MediaViewModel?)GetValue(FilmProperty);
        set => SetValue(FilmProperty, value);
    }

    /// <summary>Gets or sets how wide the progress bar is. Set once.</summary>
    public double ProgressWidth { get; set; } = double.NaN;

    /// <summary>Gets the button itself, which takes the focus.</summary>
    internal Button Button => ActionButton;

    /// <summary>Raised when the button is pressed.</summary>
    public event RoutedEventHandler? Click;

    public FilmPlay()
    {
        this.InitializeComponent();
    }

    private void Button_OnClick(object sender, RoutedEventArgs e) => Click?.Invoke(this, e);

    private string GetLabel(bool isPlaying, bool isStarted, bool isWatched) =>
        isPlaying ? Strings.Resources.Pause
        : isStarted ? Strings.Resources.Resume
        : isWatched ? Strings.Resources.PlayAgain : Strings.Resources.Play;

    private string GetTimeLeft(TimeSpan time) =>
        time > TimeSpan.Zero ? Strings.Resources.TimeLeft(ItemLabelHelper.GetLengthLabel(time)) : string.Empty;
}
