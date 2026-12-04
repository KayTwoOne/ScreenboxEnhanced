using Screenbox.Core.Enums;
using Screenbox.Core.Helpers;

namespace Screenbox.Core.Tests.Helpers;

public sealed class TileSizeScaleTests
{
    [Test]
    [Arguments(TileSizeOption.Small, 0.85)]
    [Arguments(TileSizeOption.Medium, 1d)]
    [Arguments(TileSizeOption.Large, 1.25)]
    public async Task Factor_MatchesThePlan(TileSizeOption size, double expected)
    {
        await Assert.That(TileSizeScale.Factor(size)).IsEqualTo(expected);
    }

    [Test]
    [Arguments(168d, 160d, 232d, 128d)]
    public async Task Medium_KeepsTodaysSizes(double commonWidth, double commonHeight, double wideWidth, double wideHeight)
    {
        await Assert.That(TileSizeScale.Scale(commonWidth, TileSizeOption.Medium)).IsEqualTo(commonWidth);
        await Assert.That(TileSizeScale.Scale(commonHeight, TileSizeOption.Medium)).IsEqualTo(commonHeight);
        await Assert.That(TileSizeScale.Scale(wideWidth, TileSizeOption.Medium)).IsEqualTo(wideWidth);
        await Assert.That(TileSizeScale.Scale(wideHeight, TileSizeOption.Medium)).IsEqualTo(wideHeight);
    }

    [Test]
    [Arguments(168d, 143d)]
    [Arguments(160d, 136d)]
    [Arguments(232d, 197d)]
    [Arguments(128d, 109d)]
    public async Task Small_ScalesBothItemSizesToWholePixels(double medium, double expected)
    {
        await Assert.That(TileSizeScale.Scale(medium, TileSizeOption.Small)).IsEqualTo(expected);
    }

    [Test]
    [Arguments(168d, 210d)]
    [Arguments(160d, 200d)]
    [Arguments(232d, 290d)]
    [Arguments(128d, 160d)]
    public async Task Large_ScalesBothItemSizes(double medium, double expected)
    {
        await Assert.That(TileSizeScale.Scale(medium, TileSizeOption.Large)).IsEqualTo(expected);
    }

    [Test]
    public async Task UnknownSize_KeepsTheMediumSize()
    {
        await Assert.That(TileSizeScale.Scale(168, (TileSizeOption)9)).IsEqualTo(168d);
    }
}
