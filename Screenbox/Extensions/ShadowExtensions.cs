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
        // High Contrast draws with system colours only, so the shadow is left out there.
        if (d is not FrameworkElement element || e.NewValue is not true || new AccessibilitySettings().HighContrast) return;

        Compositor compositor = ElementCompositionPreview.GetElementVisual(element).Compositor;
        DropShadow shadow = compositor.CreateDropShadow();
        shadow.BlurRadius = 40;
        shadow.Offset = new Vector3(0, 16, 0);
        shadow.Color = Colors.Black;
        shadow.Opacity = 0.6f;

        // With no brush, the shadow takes the visual's own rectangle.
        SpriteVisual visual = compositor.CreateSpriteVisual();
        visual.Shadow = shadow;
        visual.Size = element.ActualSize;
        element.SizeChanged += (_, args) => visual.Size = args.NewSize.ToVector2();
        ElementCompositionPreview.SetElementChildVisual(element, visual);
    }
}
