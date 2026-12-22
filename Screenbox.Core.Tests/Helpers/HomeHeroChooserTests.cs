using Screenbox.Core.Helpers;
using Screenbox.Core.Models;

namespace Screenbox.Core.Tests.Helpers;

public sealed class HomeHeroChooserTests
{
    private static readonly EpisodeInfo NothingParsed = new(null, null, null, null, false, true);

    [Test]
    public async Task Choose_PrefersWhatIsInProgressOverAnythingRecent()
    {
        HomeHeroChoice<string>? choice = HomeHeroChooser.Choose<string>(["paused", "older pause"], ["newest", "older"]);

        await Assert.That(choice).IsNotNull();
        await Assert.That(choice!.Value.Item).IsEqualTo("paused");
        await Assert.That(choice.Value.IsInProgress).IsTrue();
    }

    [Test]
    public async Task Choose_FallsBackToTheNewestRecentItemWhenNothingIsInProgress()
    {
        HomeHeroChoice<string>? choice = HomeHeroChooser.Choose<string>([], ["newest", "older"]);

        await Assert.That(choice).IsNotNull();
        await Assert.That(choice!.Value.Item).IsEqualTo("newest");
        await Assert.That(choice.Value.IsInProgress).IsFalse();
    }

    [Test]
    public async Task Choose_ReturnsNothingForAnEmptyLibrary()
    {
        await Assert.That(HomeHeroChooser.Choose<string>([], [])).IsNull();
    }

    [Test]
    public async Task FormatEpisodeFigure_ShowsSeasonAndAPaddedEpisode()
    {
        EpisodeInfo info = new(2, 14, null, null, false, false);
        await Assert.That(HomeHeroChooser.FormatEpisodeFigure(info)).IsEqualTo("S2 E14");

        info = new EpisodeInfo(1, 3, null, null, false, false);
        await Assert.That(HomeHeroChooser.FormatEpisodeFigure(info)).IsEqualTo("S1 E03");
    }

    [Test]
    public async Task FormatEpisodeFigure_LeavesOutASeasonTheNameDoesNotCarry()
    {
        EpisodeInfo info = new(null, 7, null, null, false, false);

        await Assert.That(HomeHeroChooser.FormatEpisodeFigure(info)).IsEqualTo("E07");
    }

    [Test]
    public async Task FormatEpisodeFigure_IsEmptyWhenNothingParsed()
    {
        await Assert.That(HomeHeroChooser.FormatEpisodeFigure(NothingParsed)).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task ChooseTitle_ACustomFolderTitleWinsOverEverything()
    {
        EpisodeInfo info = new(1, 1, null, null, false, false);

        string title = HomeHeroChooser.ChooseTitle("My Name", "Folder Name", info, "file.mkv", "file.mkv");

        await Assert.That(title).IsEqualTo("My Name");
    }

    [Test]
    public async Task ChooseTitle_AnEpisodeTakesItsSeriesFolderName()
    {
        EpisodeInfo info = new(1, 1, null, null, false, false);

        string title = HomeHeroChooser.ChooseTitle(null, "Folder Name", info, "file.mkv", "file.mkv");

        await Assert.That(title).IsEqualTo("Folder Name");
    }

    [Test]
    public async Task ChooseTitle_AFilmInADownloadsFolderDoesNotBecomeDownloads()
    {
        string title = HomeHeroChooser.ChooseTitle(null, "Downloads", NothingParsed, "Northline.mkv", "Northline.mkv");

        await Assert.That(title).IsEqualTo("Northline");
    }

    [Test]
    public async Task ChooseTitle_KeepsATitleFromTheFilesOwnMetadataWhole()
    {
        string title = HomeHeroChooser.ChooseTitle(null, null, NothingParsed, "Mr. Robot", "mr_robot_copy.mkv");

        await Assert.That(title).IsEqualTo("Mr. Robot");
    }

    [Test]
    public async Task ChooseTitle_AnEpisodeWithNoSeriesFolderUsesTheFileTitle()
    {
        EpisodeInfo info = new(null, 2, null, null, false, false);

        string title = HomeHeroChooser.ChooseTitle(null, null, info, "Show - 02.mkv", "Show - 02.mkv");

        await Assert.That(title).IsEqualTo("Show - 02");
    }

    [Test]
    public async Task IsSeasonOrSpecialsFolder_FindsFoldersThatBelongToTheirParent()
    {
        await Assert.That(HomeHeroChooser.IsSeasonOrSpecialsFolder("Season 2")).IsTrue();
        await Assert.That(HomeHeroChooser.IsSeasonOrSpecialsFolder("2nd Season")).IsTrue();
        await Assert.That(HomeHeroChooser.IsSeasonOrSpecialsFolder("Extras")).IsTrue();
    }

    [Test]
    public async Task IsSeasonOrSpecialsFolder_LeavesASeriesThatNamesItsOwnSeasonAlone()
    {
        await Assert.That(HomeHeroChooser.IsSeasonOrSpecialsFolder("Attack on Titan Season 1")).IsFalse();
        await Assert.That(HomeHeroChooser.IsSeasonOrSpecialsFolder("Mob Psycho 100")).IsFalse();
        await Assert.That(HomeHeroChooser.IsSeasonOrSpecialsFolder(null)).IsFalse();
    }

    [Test]
    public async Task IsNamedPart_IsOnlyAFolderWithAnotherNameAndNoSeason()
    {
        await Assert.That(HomeHeroChooser.IsNamedPart("Harbour Lights The Long Winter", "Harbour Lights")).IsTrue();
        await Assert.That(HomeHeroChooser.IsNamedPart("Harbour Lights Season 2", "Harbour Lights")).IsFalse();
        await Assert.That(HomeHeroChooser.IsNamedPart("[Group] Harbour Lights (1080p)", "Harbour Lights")).IsFalse();
        await Assert.That(HomeHeroChooser.IsNamedPart("Extras", "Harbour Lights")).IsFalse();
        await Assert.That(HomeHeroChooser.IsNamedPart(null, "Harbour Lights")).IsFalse();
    }
}
