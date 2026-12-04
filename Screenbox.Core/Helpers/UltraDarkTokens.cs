using System.Collections.Generic;
using Windows.UI;

namespace Screenbox.Core.Helpers;

/// <summary>
/// The colours of the Ultra dark theme: pure black and neutral greys, written over the Dark tokens at start-up. The
/// accent is unchanged, so it stays the one sharp colour.
/// </summary>
/// <remarks>
/// They live here rather than in <c>Styles/Ember.xaml</c> so the app and the contrast guard test read the same values.
/// </remarks>
public static class UltraDarkTokens
{
    /// <summary>The Dark tokens Ultra dark replaces, keyed as in <c>Styles/Ember.xaml</c>.</summary>
    public static IReadOnlyDictionary<string, Color> Colours { get; } = new Dictionary<string, Color>
    {
        ["EmberPageBrush"] = Rgb(0x00, 0x00, 0x00),
        ["EmberPageTopBrush"] = Rgb(0x00, 0x00, 0x00),
        ["EmberSurfaceBrush"] = Rgb(0x0D, 0x0D, 0x0D),
        ["EmberSurfaceHoverBrush"] = Rgb(0x1A, 0x1A, 0x1A),
        ["EmberSurfacePressedBrush"] = Rgb(0x24, 0x24, 0x24),
        ["EmberOverlayBrush"] = Rgb(0x14, 0x14, 0x14),
        ["EmberStrokeSubtleBrush"] = Rgb(0x26, 0x26, 0x26),
        ["EmberStrokeControlBrush"] = Rgb(0x8A, 0x8A, 0x8A),
        ["EmberTextBrush"] = Rgb(0xF2, 0xF2, 0xF2),
        ["EmberTextMutedBrush"] = Rgb(0xA6, 0xA6, 0xA6),
    };

    /// <summary>
    /// Brushes that fade to black rather than ink, each stop keeping its own opacity: the page gradient, whose two
    /// colours are both black now, and the Home hero's scrims.
    /// </summary>
    public static IReadOnlyList<string> BlackBrushes { get; } = new[]
    {
        "EmberPageGradientBrush",
        "EmberHeroScrimSideBrush",
        "EmberHeroScrimBottomBrush",
        "EmberHeroScrimTopBrush",
        "EmberHeroScrimSolidBrush",
    };

    private static Color Rgb(byte r, byte g, byte b) => new() { A = 255, R = r, G = g, B = b };
}
