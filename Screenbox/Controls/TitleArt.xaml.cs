using System;
using System.Numerics;
using Screenbox.Helpers;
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
/// A show's wide picture in the top corner of its page. It fades out in a quarter circle before it reaches the text, and
/// fades away as the page is scrolled, so the list never runs over it. It ignores the mouse, so the window can be
/// dragged by it, and High Contrast leaves it out.
/// </summary>
public sealed partial class TitleArt : UserControl
{
    private const double LargestWidth = 720;
    private const double WideShare = 0.68;
    private const double NarrowShare = 0.72;
    private const double NarrowPage = 640;

    /// <summary>How far in from the corner the picture is still strong enough to disturb large text.</summary>
    private const double StrongShare = 0.6;

    private const float ShadeHeight = 72;
    private const int ScrollToFade = 140;

    private readonly AccessibilitySettings _accessibility = new();
    private LoadedImageSurface? _surface;
    private ContainerVisual? _visual;
    private ScrollViewer? _scrollViewer;

    /// <summary>Raised when <see cref="StrongWidth"/> changes.</summary>
    public event Action? StrongWidthChanged;

    /// <summary>Gets how much of the page's width, from the corner, text should keep clear of. Zero without a picture.</summary>
    public double StrongWidth { get; private set; }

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
        if (!_accessibility.HighContrast) return;
        Clear();
        Opacity = 0;
        StrongWidth = 0;
        StrongWidthChanged?.Invoke();
    });

    /// <summary>Shows a picture once it has arrived. A picture that cannot be loaded leaves the page as it is.</summary>
    public void Show(string url)
    {
        if (_surface is not null || _accessibility.HighContrast) return;
        LoadedImageSurface surface = _surface = LoadedImageSurface.StartLoadFromUri(new Uri(url));
        surface.LoadCompleted += (_, args) =>
        {
            if (_surface != surface || args.Status != LoadedImageSourceLoadStatus.Success) return;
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
        if (_visual is null || _scrollViewer is null) return;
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
    }

    [DynamicWindowsRuntimeCast(typeof(SolidColorBrush))]
    private void Draw()
    {
        if (_surface is not { DecodedPhysicalSize: { Width: > 0, Height: > 0 } pixels } || ActualWidth <= 0) return;

        // Never wider than the picture's own pixels can fill, so it is never enlarged.
        double sharpest = Math.Min(pixels.Width, pixels.Height * 16 / 9) / XamlRoot.RasterizationScale;
        double width = Math.Min(Math.Min(LargestWidth, ActualWidth * (ActualWidth < NarrowPage ? NarrowShare : WideShare)), sharpest);
        var size = new Vector2((float)width, (float)(width * 9 / 16));

        Compositor compositor = ElementCompositionPreview.GetElementVisual(PictureHost).Compositor;
        _visual?.Dispose();
        _visual = compositor.CreateContainerVisual();
        _visual.Size = size;
        _visual.Offset = new Vector3((float)(ActualWidth - width), 0, 0);

        CompositionRadialGradientBrush corner = compositor.CreateRadialGradientBrush();
        corner.EllipseCenter = Vector2.UnitX;
        corner.EllipseRadius = Vector2.One;
        AddStop(0.18f, 255);
        AddStop(0.4f, 187);
        AddStop(0.6f, 68);
        AddStop(0.77f, 0);

        CompositionSurfaceBrush picture = compositor.CreateSurfaceBrush(_surface);
        picture.Stretch = CompositionStretch.UniformToFill;
        if (FlowDirection == FlowDirection.RightToLeft)
        {
            // The page is mirrored, corner and all. The picture itself must not be.
            picture.CenterPoint = size / 2;
            picture.Scale = new Vector2(-1, 1);
        }

        // Page colour behind the window's buttons, so they stay clear on a bright picture.
        Color page = ((SolidColorBrush)PageColour.Background).Color;
        Color clear = page with { A = 0 };
        CompositionLinearGradientBrush shade = compositor.CreateLinearGradientBrush();
        shade.MappingMode = CompositionMappingMode.Absolute;
        shade.EndPoint = new Vector2(0, ShadeHeight);
        shade.ColorStops.Add(compositor.CreateColorGradientStop(0.4f, page with { A = 189 }));
        shade.ColorStops.Add(compositor.CreateColorGradientStop(1, clear));

        AddLayer(picture);
        AddLayer(shade);
        ElementCompositionPreview.SetElementChildVisual(PictureHost, _visual);
        StartFading();

        StrongWidth = width * StrongShare;
        StrongWidthChanged?.Invoke();

        void AddStop(float offset, byte alpha) =>
            corner.ColorStops.Add(compositor.CreateColorGradientStop(offset, Color.FromArgb(alpha, 255, 255, 255)));

        void AddLayer(CompositionBrush source)
        {
            CompositionMaskBrush masked = compositor.CreateMaskBrush();
            masked.Source = source;
            masked.Mask = corner;
            SpriteVisual layer = compositor.CreateSpriteVisual();
            layer.Size = size;
            layer.Brush = masked;
            _visual.Children.InsertAtTop(layer);
        }
    }
}
