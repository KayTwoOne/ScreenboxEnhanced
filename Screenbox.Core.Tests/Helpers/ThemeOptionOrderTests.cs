using Screenbox.Core.Enums;
using Screenbox.Core.Helpers;
using Windows.UI.Xaml;

namespace Screenbox.Core.Tests.Helpers;

public sealed class ThemeOptionOrderTests
{
    /// <summary>Settings saves the number, so a theme added later must not change what an earlier one means.</summary>
    [Test]
    [Arguments(ThemeOption.Auto, 0)]
    [Arguments(ThemeOption.Light, 1)]
    [Arguments(ThemeOption.Dark, 2)]
    [Arguments(ThemeOption.UltraDark, 3)]
    public async Task StoredValues_KeepTheirNumbers(ThemeOption theme, int stored)
    {
        await Assert.That((int)theme).IsEqualTo(stored);
    }

    [Test]
    [Arguments(ThemeOption.Light, 0)]
    [Arguments(ThemeOption.Dark, 1)]
    [Arguments(ThemeOption.UltraDark, 2)]
    [Arguments(ThemeOption.Auto, 3)]
    public async Task List_ReadsLightDarkUltraDarkThenSystem(ThemeOption theme, int index)
    {
        await Assert.That(ThemeOptionOrder.ToIndex(theme)).IsEqualTo(index);
        await Assert.That(ThemeOptionOrder.FromIndex(index)).IsEqualTo(theme);
    }

    [Test]
    public async Task UnknownStoredValue_SelectsNothing()
    {
        await Assert.That(ThemeOptionOrder.ToIndex((ThemeOption)9)).IsEqualTo(-1);
    }

    /// <summary>Ultra dark runs as the Dark theme, and Use system setting still means only Light or Dark.</summary>
    [Test]
    [Arguments(ThemeOption.Auto, ElementTheme.Default)]
    [Arguments(ThemeOption.Light, ElementTheme.Light)]
    [Arguments(ThemeOption.Dark, ElementTheme.Dark)]
    [Arguments(ThemeOption.UltraDark, ElementTheme.Dark)]
    public async Task ToElementTheme_RunsUltraDarkAsDark(ThemeOption theme, ElementTheme expected)
    {
        await Assert.That(theme.ToElementTheme()).IsEqualTo(expected);
    }
}
