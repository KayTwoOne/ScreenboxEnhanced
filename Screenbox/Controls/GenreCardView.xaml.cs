using System;
using Screenbox.Core.Helpers;
using Screenbox.Core.Services;
using Screenbox.Helpers;
using Windows.UI.ViewManagement;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Automation;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Data;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Imaging;

namespace Screenbox.Controls;

/// <summary>A genre on the home page: its name, how many titles have it, and up to three of their posters.</summary>
public sealed partial class GenreCardView : UserControl
{
    private const double PosterWidth = 80;
    private const double PosterHeight = 120;
    private const double Ring = 2;

    // Windows' larger text makes the name and count taller. The posters start lower by as much, and the card grows with them.
    private static readonly double TextRoom = 24 * (new UISettings().TextScaleFactor - 1);

    private GenreCard? _genre;

    /// <summary>Gets or sets the genre this shows.</summary>
    public GenreCard? Genre
    {
        get => _genre;
        set
        {
            if (ReferenceEquals(_genre, value)) return;
            _genre = value;
            if (value is not null) Show(value);
        }
    }

    public GenreCardView()
    {
        InitializeComponent();
        Card.Height += TextRoom;
    }

    private void Show(GenreCard genre)
    {
        NameText.Text = GenreNames.Get(genre.Genre);
        CountText.Text = Strings.Resources.TitlesCount(genre.Titles);
        AutomationProperties.SetName(this, $"{NameText.Text}, {CountText.Text}");

        Posters.Children.Clear();
        for (int i = 0; i < genre.Posters.Count; i++)
        {
            // The last one always sits at the right, so that one poster alone leaves no gap beside it.
            int place = genre.Posters.Count - 1 - i;

            // Ringed in the card's own colour, so that each looks cut out of the one beneath it.
            var poster = new Border
            {
                Width = PosterWidth + Ring * 2,
                Height = PosterHeight + Ring * 2,
                Padding = new Thickness(Ring),
                CornerRadius = new CornerRadius(4 + Ring),
                Child = new Border
                {
                    // A picture is not mirrored with the page.
                    FlowDirection = FlowDirection.LeftToRight,
                    CornerRadius = new CornerRadius(4),
                    Background = new ImageBrush
                    {
                        Stretch = Stretch.UniformToFill,
                        ImageSource = new BitmapImage
                        {
                            DecodePixelType = DecodePixelType.Logical,
                            DecodePixelHeight = (int)PosterHeight,
                            UriSource = new Uri($"ms-appdata:///local/{ArtworkService.ArtworkFolderName}/{genre.Posters[i]}")
                        }
                    }
                }
            };
            poster.SetBinding(Border.BackgroundProperty, new Binding { Source = Card, Path = new PropertyPath("Background") });
            Canvas.SetLeft(poster, -(12 + 40 * place + PosterWidth + Ring));
            Canvas.SetTop(poster, 56 + TextRoom + 12 * place - Ring);
            Posters.Children.Add(poster);
        }
    }

    private void OnPointerEntered(object sender, PointerRoutedEventArgs e) => VisualStateManager.GoToState(this, "PointerOver", false);

    private void OnPointerLeft(object sender, PointerRoutedEventArgs e) => VisualStateManager.GoToState(this, "Normal", false);
}
