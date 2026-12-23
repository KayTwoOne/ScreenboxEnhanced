using Screenbox.Core.Helpers;

namespace Screenbox.Core.Tests.Helpers;

public sealed class ReleaseNotesParserTests
{
    [Test]
    public async Task Parse_ReadsWhatTheReleaseNotesUse()
    {
        IReadOnlyList<ReleaseNotesBlock> blocks = ReleaseNotesParser.Parse(
            "## Added\r\n\r\n- **Clip.** Press `[`. See [the policy](https://example.com/a).\r\n1. Extract it.");

        await Assert.That(blocks.Count).IsEqualTo(3);
        await Assert.That(blocks[0].IsHeading).IsTrue();
        await Assert.That(blocks[1].Marker).IsEqualTo("\u2022");
        await Assert.That(blocks[1].Runs[0]).IsEqualTo(new ReleaseNotesRun("Clip.", true));
        await Assert.That(blocks[1].Runs[2]).IsEqualTo(new ReleaseNotesRun("[", true));
        await Assert.That(blocks[1].Runs[4]).IsEqualTo(new ReleaseNotesRun("the policy", false, new Uri("https://example.com/a")));
        await Assert.That(blocks[2].Marker).IsEqualTo("1.");
    }

    [Test]
    public async Task Parse_DropsImagesAndHtmlAndUnsafeLinks()
    {
        IReadOnlyList<ReleaseNotesBlock> blocks = ReleaseNotesParser.Parse(
            "![shot](https://example.com/a.png)\n<!-- hidden\nnote -->\n<b>Kept</b>\n[run](file:///C:/a.exe)");

        await Assert.That(blocks.Count).IsEqualTo(2);
        await Assert.That(blocks[0].Runs[0].Text).IsEqualTo("Kept");
        await Assert.That(blocks[1].Runs[0]).IsEqualTo(new ReleaseNotesRun("run"));
    }
}
