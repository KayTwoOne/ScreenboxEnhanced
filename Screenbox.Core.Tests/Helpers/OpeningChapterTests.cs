using Screenbox.Core.Helpers;

namespace Screenbox.Core.Tests.Helpers;

public sealed class OpeningChapterTests
{
    private static readonly TimeSpan S = TimeSpan.FromSeconds(1);

    private static readonly ChapterSpan[] Episode =
    [
        new("Opening", TimeSpan.Zero, 90 * S),
        new("Part A", 90 * S, 700 * S),
        new("Ending", 790 * S, 90 * S)
    ];

    [Test]
    [Arguments("Opening", true)]
    [Arguments("OP", true)]
    [Arguments("op2", true)]
    [Arguments("OP 3", true)]
    [Arguments("Intro", true)]
    [Arguments("  Opening Credits ", true)]
    [Arguments("Opening theme", true)]
    [Arguments("OP10", false)]
    [Arguments("Opening Act", false)]
    [Arguments("Chapter 1", false)]
    [Arguments("Prologue", false)]
    [Arguments("", false)]
    [Arguments(null, false)]
    public async Task IsOpening_OnlyChaptersNamedAsAnOpening(string? title, bool expected)
    {
        await Assert.That(OpeningChapter.IsOpening(title)).IsEqualTo(expected);
    }

    [Test]
    [Arguments(0, true)]
    [Arguments(44, true)]
    [Arguments(45, false)]
    [Arguments(46, false)]
    [Arguments(100, false)]
    public async Task Evaluate_ShowsForTheFirstHalfOfTheOpening(int seconds, bool expected)
    {
        await Assert.That(OpeningChapter.Evaluate(Episode, seconds * S).Visible).IsEqualTo(expected);
    }

    [Test]
    public async Task Evaluate_SkipsToTheEndOfTheOpening()
    {
        await Assert.That(OpeningChapter.Evaluate(Episode, 10 * S).SkipTo).IsEqualTo(90 * S);
    }

    [Test]
    public async Task Evaluate_AnOpeningAfterAColdOpen()
    {
        ChapterSpan[] chapters = [new("Prologue", TimeSpan.Zero, 120 * S), new("OP", 120 * S, 90 * S), new("Part A", 210 * S, 600 * S)];

        await Assert.That(OpeningChapter.Evaluate(chapters, 60 * S).Visible).IsFalse();
        await Assert.That(OpeningChapter.Evaluate(chapters, 130 * S)).IsEqualTo((true, 210 * S));
    }

    [Test]
    public async Task Evaluate_NothingWithoutChapters_OrWithUnnamedOnes()
    {
        await Assert.That(OpeningChapter.Evaluate([], TimeSpan.Zero).Visible).IsFalse();
        await Assert.That(OpeningChapter.Evaluate([new("Chapter 1", TimeSpan.Zero, 90 * S)], 10 * S).Visible).IsFalse();
        await Assert.That(OpeningChapter.Evaluate([new("Opening", TimeSpan.Zero, TimeSpan.Zero)], TimeSpan.Zero).Visible).IsFalse();
    }
}
