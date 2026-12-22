using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Screenbox.Core.Contexts;
using Screenbox.Core.Enums;
using Screenbox.Core.Factories;
using Screenbox.Core.Helpers;
using Screenbox.Core.MediaSources;
using Screenbox.Core.Models;
using Screenbox.Core.Services;
using Screenbox.Core.Tests.Helpers;
using Screenbox.Core.ViewModels;

namespace Screenbox.Core.Tests.ViewModels;

public sealed class TitlePageViewModelTests
{
    private const string Library = @"V:\Library";

    private static readonly IReadOnlyList<CastCredit> Voices =
    [
        new(1, CastRole.Main, VoiceLanguage.Japanese, "Ruriko Asagiri", "Mio", null),
        new(1, CastRole.Main, VoiceLanguage.English, "Tessa Marrowby", "Mio", null),
        new(2, CastRole.Supporting, VoiceLanguage.Japanese, "Taiga", "The Ferryman", null),
        new(3, CastRole.Smaller, VoiceLanguage.Japanese, "Sota Kurosumi", "Fisherman", null),
        new(3, CastRole.Smaller, VoiceLanguage.English, "Owen Penhallick", "Fisherman", null),
    ];

    private sealed class FakeDetails : ITitleDetailsService
    {
        public Dictionary<string, TitleMatch> Matches { get; } = new(StringComparer.OrdinalIgnoreCase);
        public IReadOnlyList<CastCredit>? Cast { get; set; } = Voices;
        public TitleDetails? Title { get; set; } = new("A summary.", 2021, 2024, [MediaGenre.Fantasy]);
        public bool Throws { get; set; }
        public int Requests { get; private set; }
        public TitleMatch? LastTitle { get; private set; }

        public Task<TitleMatch?> FindMatchAsync(string folderPath, bool isFilm = false)
        {
            AskedForFilm = isFilm;
            return Task.FromResult(Matches.GetValueOrDefault(folderPath));
        }

        public bool AskedForFilm { get; private set; }

        public Task<TitleDetails?> GetTitleAsync(TitleMatch match, CancellationToken ct)
        {
            Requests++;
            LastTitle = match;
            return Throws ? throw new InvalidOperationException() : Task.FromResult(Title);
        }

        public Task<(string? Summary, string? ArtUrl, string? LogoUrl)> GetVideoIntroAsync(string filePath, bool isEpisode, CancellationToken ct) => throw new NotSupportedException();

        public Task<IReadOnlyList<CastCredit>?> GetCastAsync(TitleMatch match, CancellationToken ct)
        {
            Requests++;
            return Throws ? throw new InvalidOperationException() : Task.FromResult(Cast);
        }
    }

    private sealed class FakeDefaults : IShowTrackDefaultsStore
    {
        public List<ShowTrackDefaultsDto> Rows { get; } = [];

        public Task<List<ShowTrackDefaultsDto>> ListShowTrackDefaultsAsync() => Task.FromResult(Rows);

        public Task SaveShowTrackDefaultsAsync(ShowTrackDefaultsDto defaults) => Task.CompletedTask;
    }

    private readonly FakeDetails _details = new();
    private readonly FakeDefaults _defaults = new();
    private readonly LibraryContext _library = new();
    private readonly LibrarySettingsContext _settings = new(new MemorySettingsStorage());

    private TitlePageViewModel Create() => new(_details, _defaults, _library, _settings, NullLogger<TitlePageViewModel>.Instance);

    private void AddVideos(MediaNameKind kind, params string[] paths)
    {
        var factory = new MediaSourceFactory(new FilesService(NullLogger<FilesService>.Instance));
        List<MediaViewModel> videos = [.. _library.Videos.All];
        foreach (string path in paths)
        {
            var media = new MediaViewModel(factory.Create(Path.Combine(Library, path)));
            media.Describe(new MediaName(kind, "Lantern Hours", null, null));
            videos.Add(media);
        }

        _library.Videos = new VideosLibrary(videos);
    }

    private string Match(string folder, int? season = null)
    {
        string path = Path.Combine(Library, folder);
        _details.Matches[path] = new TitleMatch("anilist", "1", season, "Lantern Hours");
        return path;
    }

    private async Task<TitlePageViewModel> OpenSeasonAsync()
    {
        AddVideos(MediaNameKind.Episode, @"Lantern Hours\Season 2\e1.mkv", @"Lantern Hours\Season 2\e2.mkv");
        TitlePageViewModel page = Create();
        await page.FindAsync(Match(@"Lantern Hours\Season 2", 2));
        await page.LoadAsync();
        return page;
    }

    [Test]
    [Arguments(true, "Slack Water.mkv")]
    [Arguments(true, "Slack Water CD1.mkv", "Slack Water CD2.mkv")]
    [Arguments(true, "Slack Water.mkv", @"Extras\Making of.mkv")]
    [Arguments(false, "Slack Water.mkv", "Northline.mkv")]
    [Arguments(false, @"Slack Water\Slack Water.mkv")]
    public async Task AFolderHoldingOneFilm_IsThatFilmsPage(bool isFilm, params string[] files)
    {
        AddVideos(MediaNameKind.Film, [.. files.Select(file => Path.Combine("Tides", file))]);
        TitlePageViewModel page = Create();
        await page.FindAsync(Match("Tides"));

        await Assert.That(page.Kind).IsEqualTo(isFilm ? TitlePageKind.Film : TitlePageKind.None);
        await Assert.That(page.Film?.Location).IsEqualTo(isFilm ? Path.Combine(Library, "Tides", files[0]) : null);
        if (isFilm) await Assert.That(_details.AskedForFilm).IsTrue();
    }

    [Test]
    [Arguments(@"Lantern Hours\e1.mkv", TitlePageKind.None)]
    [Arguments(@"Extras\e1.mkv", TitlePageKind.Film)]
    [Arguments("e1.mkv", TitlePageKind.Season)]
    public async Task AFilmBesideEpisodes_IsOnlyAFilmsPageWhenTheyAreExtras(string episode, TitlePageKind expected)
    {
        AddVideos(MediaNameKind.Film, @"Tides\Slack Water.mkv");
        AddVideos(MediaNameKind.Episode, Path.Combine("Tides", episode));
        TitlePageViewModel page = Create();
        await page.FindAsync(Match("Tides"));

        await Assert.That(page.Kind).IsEqualTo(expected);
    }

    [Test]
    public async Task AFilmShowsTwelvePeople_ThenEveryone_AndKeepsThatInAnotherLanguage()
    {
        AddVideos(MediaNameKind.Film, @"Slack Water\Slack Water.mkv");
        _details.Cast = [.. Enumerable.Range(0, 28).Select(i => new CastCredit(i / 2, i < 26 ? CastRole.Supporting : CastRole.Main,
            i % 2 == 0 ? VoiceLanguage.Japanese : VoiceLanguage.English, $"Person {i}", null, null))];
        TitlePageViewModel page = Create();
        await page.FindAsync(Match("Slack Water"));
        await page.LoadAsync();
        await Assert.That(page.People.Count).IsEqualTo(12);
        await Assert.That(page.People[0].Credit.Name).IsEqualTo("Person 26");
        await Assert.That(page.ShownCount).IsEqualTo(14);

        page.ToggleEveryoneCommand.Execute(null);
        page.ChooseVoiceCommand.Execute(VoiceLanguage.English);
        await Assert.That(page.People.Count).IsEqualTo(14);
        await Assert.That(page.People[0].Credit.Name).IsEqualTo("Person 27");

        page.ToggleEveryoneCommand.Execute(null);
        await Assert.That(page.People.Count).IsEqualTo(12);
    }

    [Test]
    public async Task APageLeftBeforeItsMatchIsFound_AsksForNothing()
    {
        AddVideos(MediaNameKind.Episode, @"Lantern Hours\Season 2\e1.mkv");
        TitlePageViewModel page = Create();
        Task find = page.FindAsync(Match(@"Lantern Hours\Season 2", 2));
        page.Stop();
        await find;
        await page.LoadAsync();

        await Assert.That(_details.Requests).IsEqualTo(0);
    }

    [Test]
    public async Task AFolderOpenedWhileTheLibraryLoads_IsLookedAtAgain()
    {
        _library.IsLoadingVideos = true;
        TitlePageViewModel page = Create();
        await page.FindAsync(Match("Lantern Hours"));
        await page.LoadAsync();
        await Assert.That(page.Kind).IsEqualTo(TitlePageKind.None);

        AddVideos(MediaNameKind.Episode, @"Lantern Hours\Season 1\e1.mkv", @"Lantern Hours\Season 2\e1.mkv");
        _library.IsLoadingVideos = false;
        for (int i = 0; i < 100 && page.Details is null; i++) await Task.Delay(20);

        await Assert.That(page.Kind).IsEqualTo(TitlePageKind.Show);
        await Assert.That(page.SeasonCount).IsEqualTo(2);
        await Assert.That(page.Details).IsNotNull();
    }

    [Test]
    public async Task AFilm_IsNotTakenFromPartOfTheLibrary()
    {
        AddVideos(MediaNameKind.Film, @"Tides\Slack Water.mkv");
        _library.IsLoadingVideos = true;
        TitlePageViewModel page = Create();

        await page.FindAsync(Match("Tides"));

        await Assert.That(page.Kind).IsEqualTo(TitlePageKind.None);
    }

    [Test]
    [Arguments("Lantern Hours", false)]
    [Arguments("Lantern Hours The Final Season", true)]
    [Arguments("Season 2", false)]
    public async Task ASeasonNamedWithoutANumber_KeepsItsOwnName(string folder, bool expected)
    {
        AddVideos(MediaNameKind.Episode, folder + @"\e1.mkv");
        TitlePageViewModel page = Create();
        await page.FindAsync(Match(folder));

        await Assert.That(page.HasOwnName).IsEqualTo(expected);
    }

    [Test]
    public async Task AFinalSeasonWithoutANumber_IsCounted()
    {
        AddVideos(MediaNameKind.Episode, @"Lantern Hours\Season 1\e1.mkv", @"Lantern Hours\Lantern Hours The Final Season\e1.mkv", @"Lantern Hours\Extras\e1.mkv");
        TitlePageViewModel page = Create();
        await page.FindAsync(Match("Lantern Hours"));

        await Assert.That(page.SeasonCount).IsEqualTo(2);
    }

    [Test]
    public async Task AFolderOfSeasons_IsAShow_AndLoadsNoCast()
    {
        AddVideos(MediaNameKind.Episode, @"Lantern Hours\Season 1\e1.mkv", @"Lantern Hours\Lantern Hours S2\e1.mkv", @"Lantern Hours\Season 0\e1.mkv");
        TitlePageViewModel page = Create();
        await page.FindAsync(Match("Lantern Hours"));
        await page.LoadAsync();

        await Assert.That(page.Kind).IsEqualTo(TitlePageKind.Show);
        await Assert.That(page.SeasonCount).IsEqualTo(2);
        await Assert.That(_details.Requests).IsEqualTo(1);
        await Assert.That(page.HasCast).IsFalse();
        await Assert.That(page.IsLoadingDetails).IsFalse();
    }

    [Test]
    public async Task AShowThatWasNotScanned_IsKnownByItsSeason()
    {
        AddVideos(MediaNameKind.Episode, @"Lantern Hours\Season 1\e1.mkv");
        Match(@"Lantern Hours\Season 1", 1);
        TitlePageViewModel page = Create();
        await page.FindAsync(Path.Combine(Library, "Lantern Hours"));

        await Assert.That(page.Kind).IsEqualTo(TitlePageKind.Show);
    }

    [Test]
    [Arguments(false, "part")]
    [Arguments(true, "show")]
    public async Task AShowWithNamedParts_IsDescribedByThePart_UnlessTheUserChoseAMatch(bool isPinned, string expected)
    {
        AddVideos(MediaNameKind.Episode, @"Kestrel Road\Dusk\Kestrel Road - Dusk 01.mkv", @"Kestrel Road\Extras\Kestrel Road - 01.mkv");
        string show = Path.Combine(Library, "Kestrel Road");
        _details.Matches[show] = new TitleMatch("anilist", "show", null, "Kestrel Road", isPinned);
        _details.Matches[Path.Combine(show, "Dusk")] = new TitleMatch("anilist", "part", null, "Dusk");
        TitlePageViewModel page = Create();
        await page.FindAsync(show);
        await page.LoadAsync();

        await Assert.That(page.Kind).IsEqualTo(TitlePageKind.Show);
        await Assert.That(_details.LastTitle?.Id).IsEqualTo(expected);
        await Assert.That(page.HasOwnName).IsEqualTo(!isPinned);
    }

    [Test]
    [Arguments(@"D\Dusk Road\Dusk Road 01.mkv", @"D\Dawn Road\Dawn Road 01.mkv", TitlePageKind.None)]
    [Arguments(@"Dusk\Dusk Road\Dusk Road 01.mkv", @"Dusk\Dusk Harbour\Dusk Harbour 01.mkv", TitlePageKind.None)]
    [Arguments(@"Kestrel Road\Dusk\Kestrel Road Dusk 01.mkv", @"Kestrel Road\Kestrel Road 01.mkv", TitlePageKind.Season)]
    public async Task FoldersNamedAlike_AreNotTheShowsParts(string first, string second, TitlePageKind expected)
    {
        AddVideos(MediaNameKind.Episode, first, second);
        Match(Path.GetDirectoryName(first)!);
        TitlePageViewModel page = Create();
        await page.FindAsync(Match(first.Split('\\')[0]));

        await Assert.That(page.Kind).IsEqualTo(expected);
    }

    [Test]
    public async Task AFolderThatGathersShows_IsNotOne()
    {
        AddVideos(MediaNameKind.Episode, @"To watch\Lantern Hours S2\e1.mkv", @"To watch\Northline Season 1\e1.mkv");
        Match(@"To watch\Lantern Hours S2", 2);
        TitlePageViewModel page = Create();
        await page.FindAsync(Path.Combine(Library, "To watch"));

        await Assert.That(page.Kind).IsEqualTo(TitlePageKind.None);
        await Assert.That(page.IsKindKnown).IsTrue();
    }

    [Test]
    public async Task FilmsAndFoldersWithoutAMatch_AreLeftAlone()
    {
        AddVideos(MediaNameKind.Film, @"Weekend films\Winterlight.mkv", @"Weekend films\Harbour Lights.mkv");
        AddVideos(MediaNameKind.Episode, @"Northline\e1.mkv");
        foreach (string folder in (string[])[Match("Weekend films"), Path.Combine(Library, "Northline")])
        {
            TitlePageViewModel page = Create();
            await page.FindAsync(folder);
            await page.LoadAsync();
            await Assert.That(page.Kind).IsEqualTo(TitlePageKind.None);
        }

        await Assert.That(_details.Requests).IsEqualTo(0);
    }

    [Test]
    public async Task ASeason_ListsItsCastByPart()
    {
        TitlePageViewModel page = await OpenSeasonAsync();

        await Assert.That(page.Kind).IsEqualTo(TitlePageKind.Season);
        await Assert.That(page.Season).IsEqualTo(2);
        await Assert.That(page.EpisodeCount).IsEqualTo(2);
        await Assert.That(page.CastState).IsEqualTo(CastState.Loaded);
        await Assert.That(page.CastCount).IsEqualTo(3);
        await Assert.That(page.HasVoiceChoice).IsTrue();
        await Assert.That(page.Voice).IsEqualTo(VoiceLanguage.Japanese);
        await Assert.That(page.Groups.Select(group => group.Role).SequenceEqual([CastRole.Main, CastRole.Supporting, CastRole.Smaller])).IsTrue();
        await Assert.That(page.Groups[0].Entries[0].Initials).IsEqualTo("RA");
        await Assert.That(page.Groups[1].Entries[0].Initials).IsEqualTo("T");
        await Assert.That(page.MissingParts).IsEqualTo(0);
    }

    [Test]
    public async Task English_ListsOnlyThePartsThatHaveIt_AndCountsTheRest()
    {
        TitlePageViewModel page = await OpenSeasonAsync();
        page.ChooseVoiceCommand.Execute(VoiceLanguage.English);

        await Assert.That(page.ShownCount).IsEqualTo(2);
        await Assert.That(page.MissingParts).IsEqualTo(1);
        await Assert.That(page.Groups[1].Entries.Count).IsEqualTo(0);
        await Assert.That(page.Groups[0].Entries[0].Credit.Name).IsEqualTo("Tessa Marrowby");
        await Assert.That(page.CastCount).IsEqualTo(3);
    }

    [Test]
    public async Task TheCastStartsInTheLanguageOfTheShowsAudio()
    {
        _defaults.Rows.Add(new ShowTrackDefaultsDto(@"W:\Elsewhere\Lantern Hours", "Lantern Hours", new TrackPreference("English", "eng", "en-GB"), null));

        await Assert.That((await OpenSeasonAsync()).Voice).IsEqualTo(VoiceLanguage.English);
    }

    [Test]
    public async Task ALiveActionCast_HasNoLanguageChoice()
    {
        _details.Cast = [new(1, CastRole.Main, VoiceLanguage.None, "Maren", "Mara Quill", null), new(2, CastRole.Guest, VoiceLanguage.None, "Dev", "Diver", null, null, 2)];
        TitlePageViewModel page = await OpenSeasonAsync();

        await Assert.That(page.HasVoiceChoice).IsFalse();
        await Assert.That(page.ShownCount).IsEqualTo(2);
        await Assert.That(page.MissingParts).IsEqualTo(0);
    }

    [Test]
    public async Task AnEmptyCast_TakesTheTabAway_AndAFailedOneCanBeTriedAgain()
    {
        _details.Cast = [];
        await Assert.That((await OpenSeasonAsync()).HasCast).IsFalse();

        _details.Cast = null;
        TitlePageViewModel page = await OpenSeasonAsync();
        await Assert.That(page.HasCast).IsTrue();
        await Assert.That(page.CastState).IsEqualTo(CastState.Failed);

        _details.Throws = true;
        await page.LoadCastCommand.ExecuteAsync(null);
        await Assert.That(page.CastState).IsEqualTo(CastState.Failed);

        _details.Throws = false;
        _details.Cast = Voices;
        await page.LoadCastCommand.ExecuteAsync(null);
        await Assert.That(page.CastState).IsEqualTo(CastState.Loaded);
    }

    [Test]
    public async Task AClosedGroup_StaysClosedOnTheNextPage()
    {
        TitlePageViewModel page = await OpenSeasonAsync();
        page.ToggleGroup(page.Groups[2]);

        TitlePageViewModel next = await OpenSeasonAsync();
        await Assert.That(next.Groups.Select(group => group.IsCollapsed).SequenceEqual([false, false, true])).IsTrue();
    }
}
