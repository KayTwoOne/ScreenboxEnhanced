using Screenbox.Core.Helpers;
using Screenbox.Core.Models;

namespace Screenbox.Core.Tests.Helpers;

public sealed class ResumeItemChooserTests
{
    private static WatchStateDto Played(string location) => new() { Location = location };

    private static double Halfway(string location) => 0.5;

    [Test]
    public async Task Choose_TakesTheMostRecentlyPlayedItemInTheFolder()
    {
        WatchStateDto[] states = [Played(@"D:\SHOW\EP2.MKV"), Played(@"D:\SHOW\EP1.MKV")];
        string[] items = [@"D:\SHOW\EP1.MKV", @"D:\SHOW\EP2.MKV"];

        string? chosen = ResumeItemChooser.Choose(states, items, item => item, Halfway);

        await Assert.That(chosen).IsEqualTo(@"D:\SHOW\EP2.MKV");
    }

    [Test]
    public async Task Choose_SkipsWhatWasPlayedInOtherFolders()
    {
        WatchStateDto[] states = [Played(@"D:\OTHER\EP9.MKV"), Played(@"D:\SHOW\EP1.MKV")];
        string[] items = [@"D:\SHOW\EP1.MKV"];

        string? chosen = ResumeItemChooser.Choose(states, items, item => item, Halfway);

        await Assert.That(chosen).IsEqualTo(@"D:\SHOW\EP1.MKV");
    }

    [Test]
    public async Task Choose_MatchesTheUpperCaseKeysWatchStateIsStoredUnder()
    {
        WatchStateDto[] states = [Played(@"D:\SHOW\EP1.MKV")];
        string[] items = [@"D:\Show\Ep1.mkv"];

        string? chosen = ResumeItemChooser.Choose(states, items, item => item, Halfway);

        await Assert.That(chosen).IsEqualTo(@"D:\Show\Ep1.mkv");
    }

    [Test]
    public async Task Choose_IgnoresAnItemPlayedForNoRecordedTime()
    {
        WatchStateDto[] states = [Played(@"D:\SHOW\EP1.MKV")];
        string[] items = [@"D:\SHOW\EP1.MKV"];

        string? chosen = ResumeItemChooser.Choose(states, items, item => item, _ => 0d);

        await Assert.That(chosen).IsNull();
    }

    [Test]
    public async Task Choose_ReturnsNothingWhenNothingInTheFolderIsInProgress()
    {
        WatchStateDto[] states = [Played(@"D:\OTHER\EP9.MKV")];
        string[] items = [@"D:\SHOW\EP1.MKV"];

        string? chosen = ResumeItemChooser.Choose(states, items, item => item, Halfway);

        await Assert.That(chosen).IsNull();
    }
}
