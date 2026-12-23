using System.Numerics;
using Windows.UI;
using Windows.UI.Composition;
using Windows.UI.ViewManagement;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Hosting;

namespace Screenbox.Extensions;

/// <summary>
/// Draws a soft drop shadow in place of an empty element laid behind a poster. A ThemeShadow draws nothing on a page
/// without receivers, so this one is drawn by Composition.
/// </summary>
public static class ShadowExtensions
{
    /// <summary>
    /// Identifies the attached property that makes an element draw a poster's shadow in its place.
    /// </summary>
    public static readonly DependencyProperty IsPosterShadowProperty = DependencyProperty.RegisterAttached(
        "IsPosterShadow",
        typeof(bool),
        typeof(ShadowExtensions),
        new PropertyMetadata(false, OnIsPosterShadowChanged));

    /// <summary>Gets whether the element draws a poster's shadow.</summary>
    public static bool GetIsPosterShadow(FrameworkElement element) => (bool)element.GetValue(IsPosterShadowProperty);

    /// <summary>Sets whether the element draws a poster's shadow. Only turning it on has an effect.</summary>
    public static void SetIsPosterShadow(FrameworkElement element, bool value) => element.SetValue(IsPosterShadowProperty, value);

    private static void OnIsPosterShadowChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is FrameworkElement element && e.NewValue is true) AddShadow(element, blurRadius: 40, offsetY: 16, opacity: 0.6f);
    }

    /// <summary>Draws a shadow the size of an empty element in its place.</summary>
    internal static void AddShadow(FrameworkElement element, float blurRadius, float offsetY, float opacity)
    {
        // High Contrast draws with system colours only, so the shadow is left out there.
        if (new AccessibilitySettings().HighContrast) return;

        Compositor compositor = ElementCompositionPreview.GetElementVisual(element).Compositor;
        DropShadow shadow = compositor.CreateDropShadow();
        shadow.BlurRadius = blurRadius;
        shadow.Offset = new Vector3(0, offsetY, 0);
        shadow.Color = Colors.Black;
        shadow.Opacity = opacity;

        // With no brush, the shadow takes the visual's own rectangle.
        SpriteVisual visual = compositor.CreateSpriteVisual();
        visual.Shadow = shadow;
        visual.Size = element.ActualSize;
        element.SizeChanged += (_, args) => visual.Size = args.NewSize.ToVector2();
        ElementCompositionPreview.SetElementChildVisual(element, visual);
    }
}
