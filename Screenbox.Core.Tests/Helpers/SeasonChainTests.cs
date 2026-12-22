using System.Linq;
using Screenbox.Core.Helpers;

namespace Screenbox.Core.Tests.Helpers;

public sealed class SeasonChainTests
{
    private static SeasonEntry Entry(int id, int? year, params string[] titles) => new(id, titles, year * 10000 + 401);

    private static int? Find(int season, params SeasonEntry[] entries) => SeasonChain.Find(entries, season)?.Id;

    [Test]
    public async Task UnnumberedSeasons_CountInOrderOfTheirStart()
    {
        SeasonEntry[] entries = [Entry(3, 2023, "Lantern Hours: Harbour Arc"), Entry(1, 2019, "Lantern Hours"), Entry(2, 2021, "Lantern Hours: Winter Arc")];

        await Assert.That(Enumerable.Range(1, 4).Select(season => Find(season, entries))).IsEquivalentTo(new int?[] { 1, 2, 3, null });
    }

    [Test]
    public async Task ASecondPart_BelongsToTheSeasonBeforeIt()
    {
        SeasonEntry[] entries = [Entry(1, 2019, "Northline"), Entry(2, 2020, "Northline Part 2"), Entry(3, 2021, "Northline: The Thaw"), Entry(4, 2022, "Northline: The Thaw 2nd Cour")];

        await Assert.That(Find(1, entries)).IsEqualTo(1);
        await Assert.That(Find(2, entries)).IsEqualTo(3);
        await Assert.That(Find(3, entries)).IsNull();
    }

    [Test]
    [Arguments("Winterlight Season 3")]
    [Arguments("Winterlight 3rd Season")]
    [Arguments("Winterlight III")]
    [Arguments("Winterlight 3")]
    public async Task ANumberInTheTitle_Wins(string title)
    {
        // The second season is missing from the source, so counting would call this one the second.
        SeasonEntry[] entries = [Entry(1, 2019, "Winterlight"), Entry(3, 2023, title)];

        await Assert.That(Find(3, entries)).IsEqualTo(3);
        await Assert.That(Find(2, entries)).IsNull();
    }

    [Test]
    public async Task ASplitNumberedSeason_IsItsFirstPart()
    {
        SeasonEntry[] entries = [Entry(1, 2019, "Slack Water"), Entry(3, 2022, "Slack Water Season 2 Part 2"), Entry(2, 2021, "Slack Water Season 2")];

        await Assert.That(Find(2, entries)).IsEqualTo(2);
    }

    [Test]
    public async Task AShowNamedForANumber_IsNotThatSeason()
    {
        await Assert.That(Find(1, Entry(1, 2019, "Route 86"))).IsEqualTo(1);
    }

    [Test]
    public async Task AnUndatedSeason_ComesLast()
    {
        await Assert.That(Find(2, Entry(1, null, "Kestrel Road: Return"), Entry(9, 2020, "Kestrel Road"))).IsEqualTo(1);
    }

    [Test]
    [Arguments(3, 2, 4)]
    [Arguments(4, 2, 4)]
    [Arguments(1, 2, 2)]
    [Arguments(3, 1, 3)]
    [Arguments(2, 1, 1)]
    public async Task APartThatNumbersItsSeasonsAgain_IsCountedFromItself(int from, int season, int expected)
    {
        SeasonEntry[] entries = [Entry(1, 2014, "Kestrel Road"), Entry(2, 2015, "Kestrel Road A"), Entry(3, 2018, "Kestrel Road:dusk"), Entry(4, 2019, "Kestrel Road:dusk 2")];

        await Assert.That(SeasonChain.FindFrom(entries, from, season)?.Id).IsEqualTo(expected);
    }
}
