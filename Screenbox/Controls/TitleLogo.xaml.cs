using System;
using System.Threading.Tasks;
using Screenbox.Core.Helpers;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;
using Windows.UI;
using Windows.UI.Core;
using Windows.UI.ViewManagement;
using Windows.UI.Xaml.Automation;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Imaging;
using WinRT;

namespace Screenbox.Controls;

/// <summary>A show's own lettering, in place of its name. It keeps its shape and is never enlarged.</summary>
public sealed partial class TitleLogo : UserControl
{
    // Enough to tell pale letters from dark ones, whatever size the logo comes in.
    private const uint SampleWidth = 190;

    /// <summary>The widest a page shows a logo. A full size one can be thousands of pixels across.</summary>
    private const double LargestWidth = 380;

    private readonly AccessibilitySettings _accessibility = new();
    private byte[]? _pixels;

    /// <summary>Raised when <see cref="IsReadable"/> may have changed: the logo has arrived, or the theme is another one.</summary>
    public event Action? IsReadableChanged;

    /// <summary>Gets whether there is a logo that stands out on the page.</summary>
    public bool IsReadable { get; private set; }

    public TitleLogo()
    {
        this.InitializeComponent();
        ActualThemeChanged += (_, _) => Measure();
        Loaded += (_, _) => _accessibility.HighContrastChanged += OnHighContrastChanged;
        Unloaded += (_, _) => _accessibility.HighContrastChanged -= OnHighContrastChanged;
    }

    // Raised off the UI thread, and before the page's colour has changed.
    private void OnHighContrastChanged(AccessibilitySettings sender, object args) => _ = Dispatcher.RunAsync(CoreDispatcherPriority.Low, Measure);

    /// <summary>Loads a logo. Throws when it cannot be read.</summary>
    /// <param name="url">Where it is.</param>
    /// <param name="name">The show's name, which screen readers say.</param>
    public async Task LoadAsync(string url, string name)
    {
        double sharpWidth = LargestWidth * (XamlRoot?.RasterizationScale ?? 1);

        // shortcut: read from the web's own cache or again each time, save the file if logos should show offline.
        using IRandomAccessStreamWithContentType stream = await RandomAccessStreamReference.CreateFromUri(new Uri(TmdbPictures.Fit(url, sharpWidth))).OpenReadAsync();
        BitmapDecoder decoder = await BitmapDecoder.CreateAsync(stream);
        uint width = Math.Min(SampleWidth, decoder.PixelWidth);
        var sample = new BitmapTransform
        {
            ScaledWidth = width,
            ScaledHeight = Math.Max(1, decoder.PixelHeight * width / decoder.PixelWidth),
            InterpolationMode = BitmapInterpolationMode.Fant
        };
        PixelDataProvider data = await decoder.GetPixelDataAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Straight, sample,
            ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.DoNotColorManage);

        stream.Seek(0);
        var picture = new BitmapImage { DecodePixelWidth = (int)Math.Min(sharpWidth, decoder.PixelWidth) };
        await picture.SetSourceAsync(stream);
        Picture.Source = picture;
        AutomationProperties.SetName(Picture, name);
        _pixels = data.DetachPixelData();
        Measure();
    }

    [DynamicWindowsRuntimeCast(typeof(SolidColorBrush))]
    private void Measure()
    {
        if (_pixels is null) return;
        Color page = ((SolidColorBrush)PageColour.Background).Color;
        IsReadable = LogoContrast.IsReadable(_pixels, page.R, page.G, page.B);
        IsReadableChanged?.Invoke();
    }
}
