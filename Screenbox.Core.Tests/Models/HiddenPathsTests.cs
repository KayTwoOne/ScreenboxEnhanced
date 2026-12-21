using Screenbox.Core.Models;

namespace Screenbox.Core.Tests.Models;

public sealed class HiddenPathsTests
{
    [Test]
    [Arguments(@"D:\Media\Anime", true)]
    [Arguments(@"d:\media\ANIME\", true)]
    [Arguments(@"D:\Media\Anime\Lantern Hours\01.mkv", true)]
    [Arguments(@"D:\Media\Anime2", false)]
    [Arguments(@"D:\Media", false)]
    [Arguments("", false)]
    [Arguments(null, false)]
    public async Task Contains_CoversTheFolderAndEverythingBelowIt(string? path, bool expected) =>
        await Assert.That(new HiddenPaths([@"D:\Media\Anime\"]).Contains(path)).IsEqualTo(expected);

    [Test]
    public async Task Contains_WorksOnANetworkShareAndAWholeDrive()
    {
        HiddenPaths hidden = new([@"\\nas\films", @"E:\"]);

        await Assert.That(hidden.Contains(@"\\NAS\films\Northline.mkv")).IsTrue();
        await Assert.That(hidden.Contains(@"\\nas\shows\Northline.mkv")).IsFalse();
        await Assert.That(hidden.Contains(@"E:\Northline.mkv")).IsTrue();
        await Assert.That(hidden.Contains(@"E:\")).IsTrue();
    }

    [Test]
    public async Task Hides_LeavesNothingOut_OnceSomethingHiddenIsOpen()
    {
        HiddenPaths hidden = new([@"D:\Media\Extras"]);

        await Assert.That(hidden.Hides(@"D:\Media\Extras\02.mkv", @"D:\Media")).IsTrue();
        await Assert.That(hidden.Hides(@"D:\Media\Extras\02.mkv", @"D:\Media\Extras\01.mkv")).IsFalse();
    }

    [Test]
    public async Task With_AddsAndTakesOut_WhateverTheCase()
    {
        HiddenPaths hidden = HiddenPaths.None.With(@"D:\Media\Extras\", true);
        await Assert.That(hidden.Contains(@"D:\Media\Extras")).IsTrue();

        await Assert.That(hidden.With(@"d:\media\extras", false).Paths).IsEmpty();
    }
}
