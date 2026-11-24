using Screenbox.Core.Helpers;
using Windows.UI;

namespace Screenbox.Core.Tests.Helpers;

public sealed class AccentPaletteTests
{
    private static readonly Color Ink = Hex(0x1A0B05);
    private static readonly Color Paper = Hex(0xFFF8F1);
    private static readonly Color DarkPage = Hex(0x15100D);
    private static readonly Color LightPage = Hex(0xF6EFE6);

    [Test]
    public async Task Create_EmberOnDark_ReturnsTheDarkTokens()
    {
        AccentPalette palette = AccentPalette.Create(AccentPalette.Ember, isDarkTheme: true);

        await Assert.That(palette.Accent).IsEqualTo(Hex(0xFF6D45));
        await Assert.That(palette.Hover).IsEqualTo(Hex(0xFF8560));
        await Assert.That(palette.Pressed).IsEqualTo(Hex(0xE8542C));
        await Assert.That(palette.Label).IsEqualTo(Ink);
        await Assert.That(palette.Page).IsEqualTo(DarkPage);
        await Assert.That(palette.IsAdjusted).IsFalse();
    }

    [Test]
    public async Task Create_EmberOnLight_ReturnsTheLightTokens()
    {
        AccentPalette palette = AccentPalette.Create(AccentPalette.Ember, isDarkTheme: false);

        await Assert.That(palette.Accent).IsEqualTo(Hex(0xBF3517));
        await Assert.That(palette.Hover).IsEqualTo(Hex(0xA92C11));
        await Assert.That(palette.Pressed).IsEqualTo(Hex(0x8F240C));
        await Assert.That(palette.Label).IsEqualTo(Paper);
        await Assert.That(palette.Page).IsEqualTo(LightPage);
        await Assert.That(palette.IsAdjusted).IsFalse();
    }

    [Test]
    public async Task Create_VeryDarkNavyOnDark_IsLiftedJustEnough()
    {
        Color navy = Hex(0x2B1E8F);
        AccentPalette palette = AccentPalette.Create(navy, isDarkTheme: true);

        await Assert.That(palette.IsAdjusted).IsTrue();
        await Assert.That(Luminance(palette.Accent)).IsGreaterThan(Luminance(navy));
        await Assert.That(palette.PageContrast).IsGreaterThanOrEqualTo(3);
        await Assert.That(palette.LabelContrast).IsGreaterThanOrEqualTo(4.5);

        // Lifted just past the page threshold, not all the way to a pale colour.
        await Assert.That(palette.PageContrast).IsLessThan(3.3);
        await Assert.That(AccentPalette.ToHsl(palette.Accent).H).IsEqualTo(AccentPalette.ToHsl(navy).H).Within(3);
    }

    [Test]
    public async Task Create_YellowOnLight_IsDarkenedJustEnough()
    {
        Color yellow = Hex(0xFFE23D);
        AccentPalette palette = AccentPalette.Create(yellow, isDarkTheme: false);

        await Assert.That(palette.IsAdjusted).IsTrue();
        await Assert.That(Luminance(palette.Accent)).IsLessThan(Luminance(yellow));
        await Assert.That(palette.PageContrast).IsGreaterThanOrEqualTo(3);
        await Assert.That(palette.PageContrast).IsLessThan(3.3);
        await Assert.That(palette.LabelContrast).IsGreaterThanOrEqualTo(4.5);
    }

    [Test]
    public async Task Create_YellowOnDark_IsLeftAlone()
    {
        Color yellow = Hex(0xFFE23D);
        AccentPalette palette = AccentPalette.Create(yellow, isDarkTheme: true);

        await Assert.That(palette.IsAdjusted).IsFalse();
        await Assert.That(palette.Accent).IsEqualTo(yellow);
        await Assert.That(palette.Label).IsEqualTo(Ink);
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task Create_MidToneThatPassesThePageButNoLabel_IsAdjusted(bool isDarkTheme)
    {
        // Neither ink nor paper reaches 4.5:1 on this grey, though it stands out from either page.
        Color grey = Hex(0x777777);
        await Assert.That(AccentPalette.ContrastRatio(Ink, grey)).IsLessThan(4.5);
        await Assert.That(AccentPalette.ContrastRatio(Paper, grey)).IsLessThan(4.5);
        await Assert.That(AccentPalette.ContrastRatio(grey, isDarkTheme ? DarkPage : LightPage)).IsGreaterThanOrEqualTo(3);

        AccentPalette palette = AccentPalette.Create(grey, isDarkTheme);

        await Assert.That(palette.IsAdjusted).IsTrue();
        await Assert.That(palette.LabelContrast).IsGreaterThanOrEqualTo(4.5);
    }

    [Test]
    public async Task Create_ReadableColourOnDark_HoversLighterAndPressesDarker()
    {
        AccentPalette palette = AccentPalette.Create(Hex(0x2FC47E), isDarkTheme: true);

        await Assert.That(palette.IsAdjusted).IsFalse();
        await Assert.That(Luminance(palette.Hover)).IsGreaterThan(Luminance(palette.Accent));
        await Assert.That(Luminance(palette.Pressed)).IsLessThan(Luminance(palette.Accent));
    }

    [Test]
    public async Task Create_ReadableColourOnLight_HoversAndPressesDarker()
    {
        AccentPalette palette = AccentPalette.Create(Hex(0x1F5FAF), isDarkTheme: false);

        await Assert.That(palette.IsAdjusted).IsFalse();
        await Assert.That(Luminance(palette.Hover)).IsLessThan(Luminance(palette.Accent));
        await Assert.That(Luminance(palette.Pressed)).IsLessThan(Luminance(palette.Hover));
    }

    [Test]
    [Arguments(0x000000, true)]
    [Arguments(0x000000, false)]
    [Arguments(0xFFFFFF, true)]
    [Arguments(0xFFFFFF, false)]
    public async Task Create_BlackOrWhite_FinishesAndPasses(int rgb, bool isDarkTheme)
    {
        AccentPalette palette = await Task.Run(() => AccentPalette.Create(Hex((uint)rgb), isDarkTheme))
            .WaitAsync(TimeSpan.FromSeconds(5));

        await Assert.That(Failures(Hex((uint)rgb), palette)).IsEmpty();
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task Create_SweepOfHuesAndLightness_EveryPartPassesBothThresholds(bool isDarkTheme)
    {
        List<string> failures = [];
        int checkedCount = 0;
        for (int hue = 0; hue < 360; hue += 10)
        {
            foreach (double saturation in new[] { 0, 0.35, 0.7, 1 })
            {
                for (int step = 0; step <= 20; step++)
                {
                    Color requested = AccentPalette.FromHsl(hue, saturation, step / 20d);
                    failures.AddRange(Failures(requested, AccentPalette.Create(requested, isDarkTheme)));
                    checkedCount++;
                }
            }
        }

        await Assert.That(checkedCount).IsEqualTo(36 * 4 * 21);
        await Assert.That(failures).IsEmpty();
    }

    [Test]
    public async Task Create_IgnoresTheRequestedAlpha()
    {
        Color translucent = Hex(0x2FC47E);
        translucent.A = 0x40;

        AccentPalette palette = AccentPalette.Create(translucent, isDarkTheme: true);

        await Assert.That(palette.Accent).IsEqualTo(Hex(0x2FC47E));
    }

    [Test]
    public async Task ContrastRatio_MatchesTheWcagFormula()
    {
        await Assert.That(AccentPalette.ContrastRatio(Hex(0x000000), Hex(0xFFFFFF))).IsEqualTo(21d).Within(0.001);
        await Assert.That(AccentPalette.ContrastRatio(Hex(0xFF6D45), DarkPage)).IsEqualTo(6.77).Within(0.005);
    }

    /// <summary>The board's three menus: Ember dark, Ember light and Ultra dark, each with its menu surface and text.</summary>
    [Test]
    [Arguments(0xFF6D45, 0x2B221D, 0xF8F0E7, 0x553125, 10.05)]
    [Arguments(0xBF3517, 0xFFFAF4, 0x1B1411, 0xF2D3C8, 12.93)]
    [Arguments(0xFF6D45, 0x141414, 0xF2F2F2, 0x43261E, 12.22)]
    public async Task MenuHover_MixesAFifthOfTheAccentIntoTheSurface(int accent, int surface, int text, int expected, double textContrast)
    {
        Color hover = AccentPalette.MenuHover(Hex((uint)accent), Hex((uint)surface));

        await Assert.That(hover).IsEqualTo(Hex((uint)expected));
        await Assert.That(AccentPalette.ContrastRatio(Hex((uint)text), hover)).IsEqualTo(textContrast).Within(0.005);
    }

    [Test]
    [Arguments(0xFF6D45, 0x2B221D, 0x663728)]
    [Arguments(0xBF3517, 0xFFFAF4, 0xEDC3B6)]
    public async Task MenuPressed_MixesMoreOfTheAccentIn(int accent, int surface, int expected)
    {
        await Assert.That(AccentPalette.MenuPressed(Hex((uint)accent), Hex((uint)surface))).IsEqualTo(Hex((uint)expected));
    }

    [Test]
    [Arguments(0xFF6D45)]
    [Arguments(0x2B1E8F)]
    [Arguments(0x777777)]
    [Arguments(0x000000)]
    [Arguments(0xFFFFFF)]
    public async Task HslRoundTrip_KeepsTheColour(int rgb)
    {
        (double h, double s, double l) = AccentPalette.ToHsl(Hex((uint)rgb));

        await Assert.That(AccentPalette.FromHsl(h, s, l)).IsEqualTo(Hex((uint)rgb));
    }

    private static IEnumerable<string> Failures(Color requested, AccentPalette palette)
    {
        if (palette.Label != Ink && palette.Label != Paper)
        {
            yield return $"{requested}: label is neither ink nor paper";
        }

        foreach ((string part, Color colour) in new[] { ("accent", palette.Accent), ("hover", palette.Hover), ("pressed", palette.Pressed) })
        {
            double label = AccentPalette.ContrastRatio(palette.Label, colour);
            double page = AccentPalette.ContrastRatio(colour, palette.Page);
            if (label < 4.5 || page < 3)
            {
                yield return $"{requested} {part} {colour}: label {label:0.00}:1, page {page:0.00}:1";
            }
        }
    }

    /// <summary>Contrast against black rises with luminance, so it orders colours by lightness.</summary>
    private static double Luminance(Color colour) => AccentPalette.ContrastRatio(colour, Hex(0x000000));

    private static Color Hex(uint rgb) => new() { A = 255, R = (byte)(rgb >> 16), G = (byte)(rgb >> 8), B = (byte)rgb };
}
