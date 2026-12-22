using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using Microsoft.Extensions.Logging.Abstractions;
using Screenbox.Core.Contexts;
using Screenbox.Core.Enums;
using Screenbox.Core.Models;
using Screenbox.Core.Services;
using Screenbox.Core.Tests.Helpers;

namespace Screenbox.Core.Tests.Services;

public sealed class TitleDetailsServiceTests
{
    private const string Show = @"D:\Anime\Lantern Hours";
    private const string Season2 = Show + @"\Season 2";

    private static readonly CastCredit Mio = new(1, CastRole.Main, VoiceLanguage.Japanese, "Ruriko", "Mio", null);

    private sealed class FakeDetailsProvider(string name) : ITitleDetailsProvider
    {
        public string Name => name;

        public TitleDetails? Title { get; set; } = new("A lamp goes out.", 2021, 2024, []);

        public IReadOnlyList<CastCredit>? Cast { get; set; } = [Mio];

        public List<(string Id, int? Season)> Asked { get; } = [];

        public Task<IReadOnlyList<MetadataMatch>> SearchAsync(string query, CancellationToken ct, int? year = null) => throw new NotSupportedException();

        public Task<MetadataMatch?> FindSeasonAsync(string id, int season, CancellationToken ct) => throw new NotSupportedException();

        public Task<TitleDetails?> GetTitleAsync(string id, CancellationToken ct, string? name = null)
        {
            Asked.Add((id, null));
            return Task.FromResult(Title);
        }

        public Task<IReadOnlyList<CastCredit>?> GetCastAsync(string id, int? season, CancellationToken ct)
        {
            Asked.Add((id, season));
            return Task.FromResult(Cast);
        }
    }

    private static async Task<(TitleDetailsService Service, DatabaseService Database, LibrarySettingsContext Settings)> CreateAsync(
        TestDirectoryFixture fixture, params IMetadataProvider[] providers)
    {
        var database = new DatabaseService(NullLogger<DatabaseService>.Instance) { DbFolderPath = fixture.DirectoryPath };
        await database.InitializeAsync();
        var settings = new LibrarySettingsContext(new MemorySettingsStorage()) { MetadataEnabled = true };
        return (new TitleDetailsService(new FakeMetadataProviderFactory(providers), settings, database, database), database, settings);
    }

    private static Task MatchAsync(DatabaseService database, string path, string provider, string id) =>
        database.SaveScrapeCacheAsync(new FolderScrapeCacheDto { Path = path, Provider = provider, ProviderId = id });

    [Test]
    public async Task ASeason_UsesItsShowsMatch_UntilItHasItsOwn()
    {
        using var fixture = new TestDirectoryFixture();
        (TitleDetailsService service, DatabaseService database, _) = await CreateAsync(fixture, new FakeDetailsProvider("anilist"));
        await Assert.That(await service.FindMatchAsync(Season2)).IsNull();

        await MatchAsync(database, Show, "anilist", "1");
        await Assert.That(await service.FindMatchAsync(Season2)).IsEqualTo(new TitleMatch("anilist", "1", 2, "Lantern Hours"));
        await Assert.That(await service.FindMatchAsync(Show)).IsEqualTo(new TitleMatch("anilist", "1", null, "Lantern Hours"));

        await MatchAsync(database, Season2, "anilist", "3");
        await Assert.That((await service.FindMatchAsync(Season2))?.Id).IsEqualTo("3");
    }

    [Test]
    [Arguments("anilist:3", null)]
    [Arguments("tmdb:154", 2)]
    public async Task AChosenMatch_IsThatSeasonAtAniList_AndTheShowAtTmdb(string pin, int? season)
    {
        using var fixture = new TestDirectoryFixture();
        (TitleDetailsService service, DatabaseService database, _) = await CreateAsync(fixture, new FakeDetailsProvider("anilist"), new FakeDetailsProvider("tmdb"));
        await database.SetFolderProviderPinAsync(Season2, pin);

        await Assert.That((await service.FindMatchAsync(Season2))?.Season).IsEqualTo(season);
    }

    [Test]
    public async Task AMatchChosenForTheShow_StillLeadsToTheSeason()
    {
        using var fixture = new TestDirectoryFixture();
        (TitleDetailsService service, DatabaseService database, _) = await CreateAsync(fixture, new FakeDetailsProvider("anilist"));
        await database.SetFolderProviderPinAsync(Show, "anilist:1");

        await Assert.That((await service.FindMatchAsync(Season2))?.Season).IsEqualTo(2);
    }

    [Test]
    [Arguments("tmdb", "movie/603")]
    [Arguments("jikan", "5")]
    public async Task AFilm_AndASourceWithoutDetails_HaveNoMatch(string provider, string id)
    {
        using var fixture = new TestDirectoryFixture();
        (TitleDetailsService service, DatabaseService database, _) =
            await CreateAsync(fixture, new FakeDetailsProvider("tmdb"), new FakeMetadataProvider("jikan"));
        await MatchAsync(database, Show, provider, id);

        await Assert.That(await service.FindMatchAsync(Show)).IsNull();
    }

    [Test]
    [Arguments(Show + @"\Lantern Hours.mkv", false, "movie/603", "show")]
    [Arguments(Show + @"\Northline.mkv", false, null, null)]
    [Arguments(Show + @"\Lantern Hours - 03.mkv", true, null, null)]
    [Arguments(Season2 + @"\Lantern Hours - 03.mkv", true, "7", "two")]
    [Arguments(@"D:\Films\Winterlight.mkv", false, "movie/9", "show")]
    [Arguments(@"D:\Films\Slack Water.mkv", false, null, null)]
    public async Task AnIntro_IsTheFilmsForAFilm_AndTheShowsForAnEpisode(string file, bool isEpisode, string? asked, string? picture)
    {
        using var fixture = new TestDirectoryFixture();
        var provider = new FakeDetailsProvider("tmdb") { Title = new("Tides.", null, null, [], ArtUrls: ["show", "one", "two"]) };
        (TitleDetailsService service, DatabaseService database, LibrarySettingsContext settings) = await CreateAsync(fixture, provider);
        await MatchAsync(database, Show, "tmdb", "movie/603");
        await MatchAsync(database, Season2, "tmdb", "7/season/2");
        await MatchAsync(database, @"D:\Films\Winterlight.mkv", "tmdb", "movie/9");
        // Looked up on its own, and not found.
        await database.SaveScrapeCacheAsync(new FolderScrapeCacheDto { Path = Show + @"\Northline.mkv" });

        await Assert.That(await service.GetVideoIntroAsync(file, isEpisode, CancellationToken.None)).IsEqualTo((asked is null ? null : "Tides.", picture));
        await Assert.That(provider.Asked.SingleOrDefault().Id).IsEqualTo(asked);

        settings.MetadataEnabled = false;
        await Assert.That(await service.GetVideoIntroAsync(file, isEpisode, CancellationToken.None)).IsEqualTo(((string?)null, (string?)null));
    }

    [Test]
    public async Task AnEpisode_NeverHasAFilmsIntro()
    {
        using var fixture = new TestDirectoryFixture();
        var provider = new FakeDetailsProvider("anilist") { Title = new("Tides.", 2021, null, [], ArtUrls: ["film"], IsFilm: true) };
        (TitleDetailsService service, DatabaseService database, _) = await CreateAsync(fixture, provider);
        await MatchAsync(database, Show, "anilist", "2");

        await Assert.That(await service.GetVideoIntroAsync(Show + @"\Lantern Hours - 03.mkv", true, CancellationToken.None)).IsEqualTo(((string?)null, (string?)null));
        await Assert.That(await service.GetVideoIntroAsync(Show + @"\Lantern Hours.mkv", false, CancellationToken.None)).IsEqualTo(("Tides.", "film"));
    }

    [Test]
    public async Task AnExtrasFolder_NeverTakesTheShowsPage()
    {
        using var fixture = new TestDirectoryFixture();
        (TitleDetailsService service, DatabaseService database, _) = await CreateAsync(fixture, new FakeDetailsProvider("anilist"));
        await MatchAsync(database, Show, "anilist", "1");
        await MatchAsync(database, Show + @"\Extras", "anilist", "1");

        await Assert.That(await service.FindMatchAsync(Show + @"\Extras")).IsNull();
    }

    [Test]
    public async Task SwitchedOff_AsksForNothing()
    {
        using var fixture = new TestDirectoryFixture();
        var provider = new FakeDetailsProvider("anilist");
        (TitleDetailsService service, DatabaseService database, LibrarySettingsContext settings) = await CreateAsync(fixture, provider);
        await MatchAsync(database, Show, "anilist", "1");
        TitleMatch match = (await service.FindMatchAsync(Show))!;
        settings.MetadataEnabled = false;

        await Assert.That(await service.FindMatchAsync(Show)).IsNull();
        await Assert.That(await service.GetTitleAsync(match, CancellationToken.None)).IsNull();
        await Assert.That(await service.GetCastAsync(match, CancellationToken.None)).IsNull();
        await Assert.That(provider.Asked).IsEmpty();
    }

    [Test]
    public async Task ACast_IsAskedForOnce_AndKeptPerSeason()
    {
        using var fixture = new TestDirectoryFixture();
        var provider = new FakeDetailsProvider("anilist");
        (TitleDetailsService service, _, _) = await CreateAsync(fixture, provider);
        var match = new TitleMatch("anilist", "1", 2, "Lantern Hours");

        await service.GetCastAsync(match, CancellationToken.None);
        IReadOnlyList<CastCredit>? again = await service.GetCastAsync(match, CancellationToken.None);
        await service.GetCastAsync(match with { Season = 1 }, CancellationToken.None);

        await Assert.That(again!.Single()).IsEqualTo(Mio);
        await Assert.That(provider.Asked).IsEquivalentTo(new (string, int?)[] { ("1", 2), ("1", 1) });
    }

    [Test]
    [Arguments(31, true)]
    [Arguments(181, false)]
    public async Task WithNoAnswer_AnOldCastIsShown_ButNotOneTooOldToKeep(int days, bool isShown)
    {
        using var fixture = new TestDirectoryFixture();
        var provider = new FakeDetailsProvider("anilist") { Cast = null };
        (TitleDetailsService service, DatabaseService database, _) = await CreateAsync(fixture, provider);
        await database.SaveTitleDetailsAsync("cast:anilist:1:2", """[{"Part":1,"Name":"Ruriko","Character":"Mio"}]""", DateTimeOffset.UtcNow.AddDays(-days));

        IReadOnlyList<CastCredit>? cast = await service.GetCastAsync(new TitleMatch("anilist", "1", 2, "Lantern Hours"), CancellationToken.None);

        await Assert.That(cast?.Single().Name).IsEqualTo(isShown ? "Ruriko" : null);
        await Assert.That(provider.Asked).HasCount(1);
    }

    [Test]
    public async Task ADamagedEntry_IsAskedForAgain()
    {
        using var fixture = new TestDirectoryFixture();
        (TitleDetailsService service, DatabaseService database, _) = await CreateAsync(fixture, new FakeDetailsProvider("anilist"));
        await database.SaveTitleDetailsAsync("cast:anilist:1:2", "{", DateTimeOffset.UtcNow);

        await Assert.That((await service.GetCastAsync(new TitleMatch("anilist", "1", 2, ""), CancellationToken.None))!).HasCount(1);
    }

    [Test]
    [Arguments(2021, "https://image.tmdb.org/t/p/original/right.png")]
    [Arguments(2019, null)]
    public async Task AnAniListShow_IsFoundAtTmdbWithoutItsSubtitle_OnlyFromTheSameYear(int year, string? logo)
    {
        using var fixture = new TestDirectoryFixture();
        StubHttpMessageHandler handler = new((request, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(request.RequestUri!.AbsolutePath switch
            {
                "/3/search/tv" => $$"""
                    {"results":[{"id":8,"name":"Lantern Hours: The Long Way Back to Harbour","genre_ids":[16],"first_air_date":"{{year}}-04-01"}]}
                    """,
                "/3/tv/8" => """{"images":{"logos":[{"file_path":"/right.png","iso_639_1":"en"}]}}""",
                _ => """{"results":[]}"""
            })
        }));
        (TitleDetailsService service, _, _) = await CreateAsync(fixture, new FakeDetailsProvider("anilist"),
            new TmdbMetadataProvider(new HttpClient(handler), "key"));

        TitleDetails? title = await service.GetTitleAsync(new TitleMatch("anilist", "1", null, "Lantern Hours"), CancellationToken.None);

        await Assert.That(title?.LogoUrl).IsEqualTo(logo);
    }

    [Test]
    public async Task AnAniListShow_TakesItsLogoFromTheAnimatedNamesakeAtTmdb()
    {
        using var fixture = new TestDirectoryFixture();
        StubHttpMessageHandler handler = new((request, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(request.RequestUri!.AbsolutePath switch
            {
                "/3/search/tv" => """
                    {"results":[{"id":7,"name":"Lantern Hours","genre_ids":[18],"first_air_date":"2021-01-01"},
                    {"id":8,"name":"Lantern Hours","genre_ids":[16],"first_air_date":"2021-04-01"}]}
                    """,
                "/3/tv/8" => """{"images":{"logos":[{"file_path":"/right.png","iso_639_1":"en"}]}}""",
                _ => """{"results":[]}"""
            })
        }));
        (TitleDetailsService service, _, _) = await CreateAsync(fixture, new FakeDetailsProvider("anilist"),
            new TmdbMetadataProvider(new HttpClient(handler), "key"));

        TitleDetails? title = await service.GetTitleAsync(new TitleMatch("anilist", "1", null, "Lantern Hours"), CancellationToken.None);

        await Assert.That(title?.LogoUrl).IsEqualTo("https://image.tmdb.org/t/p/original/right.png");
        await Assert.That(title?.Synopsis).IsEqualTo("A lamp goes out.");
    }
}
