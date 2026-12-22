using System;
using System.Linq;
using Screenbox.Core.Models;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Imaging;

namespace Screenbox.Controls;

/// <summary>One person in a cast: a portrait, a name and a part.</summary>
public sealed partial class CastPerson : UserControl
{
    public static readonly DependencyProperty EntryProperty = DependencyProperty.Register(
        nameof(Entry), typeof(CastEntry), typeof(CastPerson), new PropertyMetadata(null));

    public static readonly DependencyProperty PlateProperty = DependencyProperty.Register(
        nameof(Plate), typeof(Brush), typeof(CastPerson), new PropertyMetadata(null));

    /// <summary>Gets or sets who this is.</summary>
    public CastEntry? Entry
    {
        get => (CastEntry?)GetValue(EntryProperty);
        set => SetValue(EntryProperty, value);
    }

    /// <summary>Gets or sets what lies behind the person, for a page with artwork under them.</summary>
    public Brush? Plate
    {
        get => (Brush?)GetValue(PlateProperty);
        set => SetValue(PlateProperty, value);
    }

    public CastPerson()
    {
        this.InitializeComponent();
    }

    // The whole person: a binding to an address skips one that is null, and the last person's photo would stay.
    private ImageSource? GetPhoto(CastCredit credit) =>
        credit.PhotoUrl is null ? null : new BitmapImage(new Uri(credit.PhotoUrl)) { DecodePixelType = DecodePixelType.Logical, DecodePixelWidth = 56 };

    /// <summary>The character, with what sets this person apart from another in the same part, or a guest's episodes.</summary>
    private string GetPart(CastCredit credit) =>
        string.Join(", ", new[] { credit.Character, credit.Note, credit.Episodes > 0 ? Strings.Resources.EpisodesCount(credit.Episodes) : null }
            .Where(text => !string.IsNullOrEmpty(text)));
}
