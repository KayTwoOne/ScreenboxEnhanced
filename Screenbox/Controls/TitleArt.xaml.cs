using System;
using System.Numerics;
using Screenbox.Core.Helpers;
using Screenbox.Helpers;
using Windows.Foundation;
using Windows.Storage.Streams;
using Windows.UI;
using Windows.UI.Composition;
using Windows.UI.Core;
using Windows.UI.ViewManagement;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Hosting;
using Windows.UI.Xaml.Media;
using WinRT;

namespace Screenbox.Controls;

/// <summary>
/// A picture of a show or a film in an even circle round the page's top corner, of which the page shows a quarter. It
/// fades out before it reaches the text. Where a list scrolls beside it, it fades away as the list is scrolled. It ignores
/// the mouse, so the window can be dragged by it, and High Contrast leaves it out.
/// </summary>
public sealed partial class TitleArt : UserControl
{
    private const double WideShare = 0.62;
    private const double NarrowShare = 0.7;
    private const double NarrowPage = 640;

    /// <summary>The most of a narrow page's height the circle takes, as the list below it needs the rest.</summary>
    private const double NarrowHeightShare = 0.45;

    /// <summary>How far out from the corner the picture is too strong for text to cross it.</summary>
    private const double ClearShare = 0.8;

    /// <summary>How far out from the corner the picture is at full strength.</summary>
    private const float FullShare = 0.38f;

    /// <summary>How much wider than tall TMDB's artwork is.</summary>
    private const double WideShape = 16.0 / 9;

    private const int FadeStops = 10;
    private const float ShadeHeight = 72;
    private const int ScrollToFade = 140;

    private readonly AccessibilitySettings _accessibility = new();
    private LoadedImageSurface? _loading;
    private LoadedImageSurface? _surface;
    private ContainerVisual? _visual;
    private ScrollViewer? _scrollViewer;
    private bool _hasPlace;

    /// <summary>Raised when a picture could not be shown.</summary>
    public event Action? Failed;

    /// <summary>Raised when <see cref="ClearRadius"/> or <see cref="PageColor"/> may have changed.</summary>
    public event Action? Changed;

    /// <summary>Gets or sets the circle's radius where there is room for it.</summary>
    public double MaxRadius { get; set; }

    /// <summary>Gets whether the page has no room for text beside the picture, so it goes below.</summary>
    public bool IsNarrow => ActualWidth < NarrowPage;

    /// <summary>Gets how far text should keep from the corner. Zero without a picture.</summary>
    public double ClearRadius => _hasPlace ? GetRadius() * ClearShare : 0;

    /// <summary>Gets whether a picture is showing.</summary>
    public bool IsShowing => _visual is not null;

    /// <summary>Gets the theme's page colour, for what lies on the picture and has to stay readable.</summary>
    public Color PageColor
    {
        [DynamicWindowsRuntimeCast(typeof(SolidColorBrush))]
        get => ((SolidColorBrush)PageColour.Background).Color;
    }

    public TitleArt()
    {
        this.InitializeComponent();
        SizeChanged += (_, _) => Draw();
        ActualThemeChanged += (_, _) => Draw();
        Loaded += (_, _) => _accessibility.HighContrastChanged += OnHighContrastChanged;
        Unloaded += (_, _) =>
        {
            _accessibility.HighContrastChanged -= OnHighContrastChanged;
            Clear();
        };
    }

    // Raised off the UI thread. The picture comes back when the page is next opened.
    private void OnHighContrastChanged(AccessibilitySettings sender, object args) => _ = Dispatcher.RunAsync(CoreDispatcherPriority.Normal, () =>
    {
        if (_accessibility.HighContrast) Hide();
    });

    /// <summary>Shows a picture once it has arrived. Any before it stays until then.</summary>
    public void Show(string url)
    {
        // No larger than the circle needs, or a full size picture takes 30 MB. The box is wide, so its height is what limits.
        double radius = MaxRadius * (XamlRoot?.RasterizationScale ?? 1);
        double side = radius * 1.5;
        string sharp = TmdbPictures.Fit(url, radius * WideShape);
        Show(() => LoadedImageSurface.StartLoadFromUri(new Uri(sharp), new Size(side * 3, side)));
    }

    /// <inheritdoc cref="Show(string)"/>
    public void Show(IRandomAccessStream picture) => Show(() => LoadedImageSurface.StartLoadFromStream(picture));

    /// <summary>Keeps text clear of where a picture is about to be, so that it does not move when the picture comes.</summary>
    public void Reserve()
    {
        _hasPlace = !_accessibility.HighContrast;
        Changed?.Invoke();
    }

    /// <summary>Takes the picture away.</summary>
    public void Hide()
    {
        Clear();
        OpacityTransition = null;
        Opacity = 0;
        _hasPlace = false;
        Changed?.Invoke();
    }

    private void Show(Func<LoadedImageSurface> load)
    {
        if (_accessibility.HighContrast) return;

        LoadedImageSurface surface = _loading = load();
        Reserve();
        surface.LoadCompleted += (_, args) =>
        {
            // Another picture was asked for since, or the page has been left.
            if (_loading != surface) return;
            if (args.Status != LoadedImageSourceLoadStatus.Success)
            {
                _loading = null;
                if (_surface is null) Hide();
                Failed?.Invoke();
                return;
            }

            Clear();
            _surface = surface;
            OpacityTransition = null;
            Opacity = 0;
            Draw();

            // A short fade, because the picture often arrives after the page and would otherwise flash in.
            if (MotionHelper.IsMotionAllowed) OpacityTransition = new ScalarTransition { Duration = TimeSpan.FromMilliseconds(250) };
            Opacity = 1;
        };
    }

    /// <summary>Fades the picture away as this is scrolled, in place of what it followed before.</summary>
    public void Follow(ScrollViewer scrollViewer)
    {
        _scrollViewer = scrollViewer;
        StartFading();
    }

    private void StartFading()
    {
        // On a narrow page the list is below the picture, and fading it would only leave a gap.
        if (_visual is null || _scrollViewer is null || IsNarrow) return;
        ExpressionAnimation fade = _visual.Compositor.CreateExpressionAnimation($"1 - Clamp(-scroll.Translation.Y / {ScrollToFade}, 0, 1)");
        fade.SetReferenceParameter("scroll", ElementCompositionPreview.GetScrollViewerManipulationPropertySet(_scrollViewer));
        _visual.StartAnimation("Opacity", fade);
    }

    private void Clear()
    {
        ElementCompositionPreview.SetElementChildVisual(PictureHost, null);
        _visual?.Dispose();
        _visual = null;
        _surface?.Dispose();
        _surface = null;
        _loading = null;
    }

    private double GetRadius()
    {
        double radius = Math.Min(MaxRadius, ActualWidth * (IsNarrow ? NarrowShare : WideShare));

        // Only where the page itself does not scroll, and so gives this its own height.
        if (IsNarrow && VerticalAlignment == VerticalAlignment.Stretch) radius = Math.Min(radius, ActualHeight * NarrowHeightShare);

        // Nor larger than the picture's own pixels can fill, so it is never blurred.
        return _surface is { DecodedPhysicalSize: { Width: > 0, Height: > 0 } pixels } && XamlRoot is { } root
            ? Math.Min(radius, Math.Min(pixels.Width, pixels.Height) / root.RasterizationScale)
            : radius;
    }

    private void Draw()
    {
        if (_surface is not null && XamlRoot is not null && ActualWidth > 0) DrawPicture(_surface, (float)GetRadius());
        Changed?.Invoke();
    }

    private void DrawPicture(LoadedImageSurface surface, float radius)
    {
        var size = new Vector2(radius);
        Compositor compositor = ElementCompositionPreview.GetElementVisual(PictureHost).Compositor;
        ContainerVisual visual = compositor.CreateContainerVisual();
        visual.Size = size;
        visual.Offset = new Vector3((float)ActualWidth - radius, 0, 0);

        CompositionRadialGradientBrush corner = compositor.CreateRadialGradientBrush();
        corner.EllipseCenter = Vector2.UnitX;
        corner.EllipseRadius = Vector2.One;
        for (int i = 0; i <= FadeStops; i++)
        {
            // Eases in and out, so neither end of the fade shows as a line.
            float t = (float)i / FadeStops;
            byte alpha = (byte)MathF.Round(255 * (1 - t * t * (3 - 2 * t)));
            corner.ColorStops.Add(compositor.CreateColorGradientStop(FullShare + (1 - FullShare) * t, Color.FromArgb(alpha, 255, 255, 255)));
        }

        CompositionSurfaceBrush picture = compositor.CreateSurfaceBrush(surface);
        picture.Stretch = CompositionStretch.UniformToFill;
        if (FlowDirection == FlowDirection.RightToLeft)
        {
            // The page is mirrored, corner and all. The picture itself must not be.
            picture.CenterPoint = size / 2;
            picture.Scale = new Vector2(-1, 1);
        }

        // Page colour behind the window's buttons, so they stay clear on a bright picture.
        Color page = PageColor;
        CompositionLinearGradientBrush shade = compositor.CreateLinearGradientBrush();
        shade.MappingMode = CompositionMappingMode.Absolute;
        shade.EndPoint = new Vector2(0, ShadeHeight);
        shade.ColorStops.Add(compositor.CreateColorGradientStop(0.4f, page with { A = 189 }));
        shade.ColorStops.Add(compositor.CreateColorGradientStop(1, page with { A = 0 }));

        AddLayer(picture);
        AddLayer(shade);
        ElementCompositionPreview.SetElementChildVisual(PictureHost, visual);
        _visual?.Dispose();
        _visual = visual;
        StartFading();

        void AddLayer(CompositionBrush source)
        {
            CompositionMaskBrush masked = compositor.CreateMaskBrush();
            masked.Source = source;
            masked.Mask = corner;
            SpriteVisual layer = compositor.CreateSpriteVisual();
            layer.Size = size;
            layer.Brush = masked;
            visual.Children.InsertAtTop(layer);
        }
    }
}
