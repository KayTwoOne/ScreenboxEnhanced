using Screenbox.Core.Helpers;
using Screenbox.Core.Models;

namespace Screenbox.Core.Tests.Helpers;

public sealed class TrackDefaultsTests
{
    private static readonly TrackPreference FullSubs = new("Full Subs (English)", "English", "en");
    private static readonly TrackPreference Japanese = new("Japanese", "Japanese", "ja");

    private static ShowLocation Show(string showPath, string name, params string[] paths) => new(paths.Append(showPath).ToArray(), showPath, name);

    [Test]
    [Arguments("Lantern Hours", "lanternhours")]
    [Arguments("Lantern Hours S3", "lanternhours")]
    [Arguments("Lantern Hours S1-2", "lanternhours")]
    [Arguments("Lantern Hours Season 2 Part 2", "lanternhours")]
    [Arguments("[Group] Lantern Hours 2nd Season", "lanternhours")]
    [Arguments("Lantern Hours: Cour 2", "lanternhours")]
    [Arguments("Harbour 100", "harbour100")]
    [Arguments("Season 3", "")]
    public async Task NameKey_IgnoresSeasonsReleaseTagsAndPunctuation(string folderName, string expected)
    {
        await Assert.That(TrackDefaults.NameKey(folderName)).IsEqualTo(expected);
    }

    [Test]
    public async Task Find_TheNearestFolderWins()
    {
        ShowTrackDefaultsDto show = new(@"D:\Media\Lantern Hours", "Lantern Hours", Japanese, FullSubs);
        ShowTrackDefaultsDto season = new(@"D:\Media\Lantern Hours\Season 3", "Season 3", null, FullSubs with { Label = "English" });

        var found = TrackDefaults.Find(Show(@"D:\Media\Lantern Hours", "Lantern Hours", @"D:\Media\Lantern Hours\Season 3"), [show, season], TrackKind.Subtitle);

        await Assert.That(found!.Value.Preference.Label).IsEqualTo("English");
        await Assert.That(TrackDefaults.Find(Show(@"D:\Media\Lantern Hours", "Lantern Hours", @"D:\Media\Lantern Hours\Season 3"), [show, season], TrackKind.Audio)!.Value.Row)
            .IsEqualTo(show);
    }

    [Test]
    public async Task Find_AFolderElsewhereTitledAsTheShowUsesItsDefault()
    {
        ShowTrackDefaultsDto first = new(@"D:\Media\Lantern Hours", "Lantern Hours", Japanese, null);

        var found = TrackDefaults.Find(Show(@"F:\Downloads\Lantern Hours S3", "Lantern Hours S3"), [first], TrackKind.Audio);

        await Assert.That(found!.Value.Preference).IsEqualTo(Japanese);
    }

    [Test]
    public async Task Find_NothingForAnotherShow()
    {
        ShowTrackDefaultsDto first = new(@"D:\Media\Lantern Hours", "Lantern Hours", Japanese, null);

        await Assert.That(TrackDefaults.Find(Show(@"D:\Media\Glass Orchard", "Glass Orchard"), [first], TrackKind.Audio)).IsNull();
        await Assert.That(TrackDefaults.Find(Show(@"D:\Media\Lantern Hours", "Lantern Hours"), [first], TrackKind.Subtitle)).IsNull();
    }

    [Test]
    public async Task Match_TheSameNameIsExact()
    {
        TrackInfo[] tracks = [new("Signs and Songs (English)", "English", "en"), new("Full Subs (English)", "English", "en")];

        await Assert.That(TrackDefaults.Match(tracks, FullSubs)).IsEqualTo((1, TrackMatchQuality.Exact));
    }

    [Test]
    public async Task Match_AnotherReleaseGetsTheSameLanguage_NotSignsAndSongs()
    {
        TrackInfo[] tracks = [new("Signs (English)", "English", "en"), new("Dialogue (English)", "English", "en"), new("German", "German", "de")];

        await Assert.That(TrackDefaults.Match(tracks, FullSubs)).IsEqualTo((1, TrackMatchQuality.Close));
    }

    [Test]
    public async Task Match_PrefersTheClosestName()
    {
        TrackInfo[] tracks = [new("English (English)", "English", "en"), new("Full Subtitles (English)", "English", "en-GB")];

        await Assert.That(TrackDefaults.Match(tracks, new TrackPreference("Full Subtitles [Group] (English)", "English", "en"))).IsEqualTo((1, TrackMatchQuality.Close));
    }

    [Test]
    public async Task Match_SignsStayChosenWhenSignsWereTheDefault()
    {
        TrackInfo[] tracks = [new("Dialogue (English)", "English", "en"), new("Signs and Songs (English)", "English", "en")];

        await Assert.That(TrackDefaults.Match(tracks, new TrackPreference("Signs (English)", "English", "en"))).IsEqualTo((1, TrackMatchQuality.Close));
    }

    [Test]
    public async Task Match_NoTrackInTheLanguageIsNone()
    {
        TrackInfo[] tracks = [new("German", "German", "de")];

        await Assert.That(TrackDefaults.Match(tracks, FullSubs).Quality).IsEqualTo(TrackMatchQuality.None);
        await Assert.That(TrackDefaults.Match([], Japanese).Quality).IsEqualTo(TrackMatchQuality.None);
    }

    [Test]
    public async Task Match_SubtitlesOffIsAlwaysExact()
    {
        await Assert.That(TrackDefaults.Match([], new TrackPreference("", "", "", IsOff: true))).IsEqualTo((-1, TrackMatchQuality.Exact));
    }

    [Test]
    public async Task Match_AnUnlabelledLanguageMatchesByName()
    {
        TrackInfo[] tracks = [new("Track 1", "", ""), new("Track 2", "", "")];

        await Assert.That(TrackDefaults.Match(tracks, new TrackPreference("Track 2", "", ""))).IsEqualTo((1, TrackMatchQuality.Exact));
        await Assert.That(TrackDefaults.Match(tracks, new TrackPreference("Track 3", "", "")).Quality).IsEqualTo(TrackMatchQuality.None);
    }
}
