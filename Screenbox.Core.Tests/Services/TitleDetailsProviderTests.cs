using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using Screenbox.Core.Enums;
using Screenbox.Core.Models;
using Screenbox.Core.Services;
using Screenbox.Core.Tests.Helpers;

namespace Screenbox.Core.Tests.Services;

/// <summary>The parts of AniList and TMDB that answer for a season, a show's details and a cast.</summary>
public sealed class TitleDetailsProviderTests
{
    // Season 1, a film, then season 2: AniList links each only to its neighbours.
    private const string Chain = """
        {"data":{"Page":{"media":[{"id":1,"format":"TV","title":{"english":"Lantern Hours"},"startDate":{"year":2021,"month":4,"day":3},
          "endDate":{"year":2021},"description":"A <i>lamp</i> goes out.","bannerImage":"https://img.example/banner.jpg","genres":["Drama"],
          "relations":{"edges":[
            {"relationType":"SOURCE","node":{"id":90,"type":"MANGA","format":"MANGA","title":{"english":"Lantern Hours"}}},
            {"relationType":"SIDE_STORY","node":{"id":80,"type":"ANIME","format":"TV","title":{"english":"Lantern Hours Minis"},"startDate":{"year":2021,"month":5}}},
            {"relationType":"SEQUEL","node":{"id":2,"type":"ANIME","format":"MOVIE","title":{"english":"Lantern Hours: The Film"},"startDate":{"year":2022,"month":1},
              "relations":{"edges":[{"relationType":"SEQUEL","node":{"id":3,"type":"ANIME","format":"TV","title":{"english":"Lantern Hours: Harbour Arc"},
                "startDate":{"year":2024,"month":1},"endDate":{"year":2024},"coverImage":{"large":"https://img.example/s2.jpg"}}}]}}}]}}]}}}
        """;

    private const string ChainEnd = """{"data":{"Page":{"media":[{"id":3,"format":"TV","title":{"english":"Lantern Hours: Harbour Arc"},"startDate":{"year":2024},"relations":{"edges":[]}}]}}}""";

    private static readonly Func<string, string> ChainAnswers = body => body.Contains("media(id: 3,") && !body.Contains("characters") ? ChainEnd : Chain;

    private static string CastPage(int first, int count, bool hasNext) => $$$"""
        {"data":{"Page":{"media":[{"id":3,"characters":{"pageInfo":{"hasNextPage":{{{(hasNext ? "true" : "false")}}} },
        "edges":[{{{string.Join(',', Enumerable.Range(first, count).Select(Character))}}}]} }]} } }
        """;

    private static string Character(int id) => $$$"""
        {"role":"{{{(id == 1 ? "MAIN" : id < 4 ? "SUPPORTING" : "BACKGROUND")}}}","node":{"id":{{{id}}},"name":{"full":"Part {{{id}}}"}},
         "ja":[{"roleNotes":null,"voiceActor":{"id":{{{id + 100}}},"name":{"full":"Voice {{{id}}}"},"image":{"large":"https://img.example/{{{id}}}.jpg"} } }],"en":[]}
        """;

    private static (AniListMetadataProvider Provider, StubHttpMessageHandler Handler) AniList(Func<string, string?> answer)
    {
        StubHttpMessageHandler handler = new(async (request, ct) =>
        {
            string? body = answer(await request.Content!.ReadAsStringAsync(ct));
            return new HttpResponseMessage(body is null ? HttpStatusCode.TooManyRequests : HttpStatusCode.OK) { Content = new StringContent(body ?? "") };
        });
        return (new AniListMetadataProvider(new HttpClient(handler)), handler);
    }

    private static (TmdbMetadataProvider Provider, List<string> Asked) Tmdb(Func<string, (HttpStatusCode, string)> answer)
    {
        List<string> asked = [];
        StubHttpMessageHandler handler = new((request, _) =>
        {
            asked.Add(request.RequestUri!.PathAndQuery);
            (HttpStatusCode code, string body) = answer(request.RequestUri.AbsolutePath);
            return Task.FromResult(new HttpResponseMessage(code) { Content = new StringContent(body) });
        });
        return (new TmdbMetadataProvider(new HttpClient(handler), "key"), asked);
    }

    [Test]
    [Arguments(1, "1")]
    [Arguments(2, "3")]
    public async Task AniList_FindsASeasonThroughTheFilmBetweenThem(int season, string expected)
    {
        MetadataMatch? found = await AniList(ChainAnswers).Provider.FindSeasonAsync("1", season, CancellationToken.None);

        await Assert.That(found?.ProviderId).IsEqualTo(expected);
    }

    [Test]
    public async Task AniList_HasNoSeasonThatIsNotThere()
    {
        await Assert.That(await AniList(ChainAnswers).Provider.FindSeasonAsync("1", 3, CancellationToken.None)).IsNull();
        await Assert.That((await AniList(ChainAnswers).Provider.GetCastAsync("1", 3, CancellationToken.None))!).IsEmpty();
    }

    [Test]
    public async Task AniList_DescribesTheShowByItsFirstSeason()
    {
        TitleDetails? title = await AniList(ChainAnswers).Provider.GetTitleAsync("1", CancellationToken.None);

        await Assert.That(title?.Synopsis).IsEqualTo("A lamp goes out.");
        await Assert.That((title?.FirstYear, title?.LastYear)).IsEqualTo((2021, 2024));
        // The second season has none of its own.
        await Assert.That(title!.ArtUrls!).IsEquivalentTo(["https://img.example/banner.jpg", "https://img.example/banner.jpg", "https://img.example/banner.jpg"]);
        await Assert.That(title.IsFilm).IsFalse();
    }

    [Test]
    [Arguments("Dusk Harbour", "The harbour freezes.", 2023)]
    [Arguments("Lantern Hours", "A lamp goes out.", 2021)]
    [Arguments("Something Else", "A lamp goes out.", 2021)]
    public async Task AniList_APartWithItsOwnName_SpeaksForItself(string name, string synopsis, int year)
    {
        const string Answer = """
            {"data":{"Page":{"media":[{"id":5,"format":"TV","title":{"english":"Dusk Harbour: Lantern Hours"},"startDate":{"year":2023},"description":"The harbour freezes.",
            "relations":{"edges":[{"relationType":"PREQUEL","node":{"id":1,"type":"ANIME","format":"TV","title":{"english":"Lantern Hours"},"startDate":{"year":2021},"description":"A lamp goes out.",
            "relations":{"edges":[]}}}]}}]}}}
            """;
        TitleDetails? title = await AniList(_ => Answer).Provider.GetTitleAsync("5", CancellationToken.None, name);

        await Assert.That((title?.Synopsis, title?.FirstYear)).IsEqualTo((synopsis, year));
    }

    [Test]
    public async Task AniList_AFilmSpeaksForItself()
    {
        TitleDetails? title = await AniList(ChainAnswers).Provider.GetTitleAsync("2", CancellationToken.None);

        await Assert.That((title?.IsFilm, title?.FirstYear, title?.ArtUrls?.Count)).IsEqualTo((true, 2022, 0));
    }

    [Test]
    public async Task ASeasonsPicture_IsItsOwn_WhileThereAreEnough()
    {
        TitleDetails title = new(null, null, null, [], ArtUrls: ["show", "one", "two"]);

        await Assert.That(new[] { title.GetArtUrl(null), title.GetArtUrl(1), title.GetArtUrl(2), title.GetArtUrl(3) })
            .IsEquivalentTo(new[] { "show", "one", "two", "show" }, TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await Assert.That((title with { ArtUrls = [] }).GetArtUrl(1)).IsNull();
        await Assert.That((title with { ArtUrls = null }).GetArtUrl(1)).IsNull();
    }

    [Test]
    public async Task AniList_ReadsEveryPageOfTheRightSeasonsCast()
    {
        (AniListMetadataProvider provider, _) = AniList(body =>
            !body.Contains("characters") ? ChainAnswers(body)
            : !body.Contains("media(id: 3,") ? null
            : body.Contains("page: 1,") ? CastPage(1, 25, hasNext: true) : CastPage(26, 5, hasNext: false));

        IReadOnlyList<CastCredit>? cast = await provider.GetCastAsync("1", 2, CancellationToken.None);

        await Assert.That(cast!.Count).IsEqualTo(30);
        await Assert.That(cast.Count(credit => credit.Role == CastRole.Main)).IsEqualTo(1);
        await Assert.That(cast.Count(credit => credit.Role == CastRole.Smaller)).IsEqualTo(27);
        await Assert.That(cast[0]).IsEqualTo(new CastCredit(1, CastRole.Main, VoiceLanguage.Japanese, "Voice 1", "Part 1", "https://img.example/1.jpg"));
    }

    [Test]
    public async Task AniList_ASeasonFoundByCounting_IsNotCountedAgainForItsCast()
    {
        const string Answer = """
            {"data":{"Page":{"media":[{"id":3,"format":"TV","title":{"english":"Lantern Hours: Dusk"},"startDate":{"year":2022},"relations":{"edges":[
            {"relationType":"PREQUEL","node":{"id":1,"type":"ANIME","format":"TV","title":{"english":"Lantern Hours"},"startDate":{"year":2021},"relations":{"edges":[]}}},
            {"relationType":"SEQUEL","node":{"id":4,"type":"ANIME","format":"TV","title":{"english":"Lantern Hours: Dusk 2"},"startDate":{"year":2023},"relations":{"edges":[]}}}]}}]}}}
            """;
        (AniListMetadataProvider provider, _) = AniList(body => !body.Contains("characters") ? Answer : body.Contains("media(id: 3,") ? CastPage(1, 2, hasNext: false) : null);

        await Assert.That((await provider.GetCastAsync("3", 2, CancellationToken.None))?.Count).IsEqualTo(2);
        await Assert.That((await provider.FindSeasonAsync("3", 2, CancellationToken.None))?.ProviderId).IsEqualTo("4");
    }

    [Test]
    public async Task AniList_ACastThatStopsPartWay_IsNoAnswer()
    {
        (AniListMetadataProvider provider, _) = AniList(body => body.Contains("page: 1,") ? CastPage(1, 25, hasNext: true) : null);

        await Assert.That(await provider.GetCastAsync("3", null, CancellationToken.None)).IsNull();
    }

    [Test]
    public async Task AniList_KeepsBothActorsOfAPart_AndDropsThePlaceholderPhoto()
    {
        const string body = """
            {"data":{"Page":{"media":[{"id":3,"characters":{"pageInfo":{"hasNextPage":false},"edges":[{"role":"MAIN","node":{"id":7,"name":{"full":"Mio"}},
            "ja":[{"roleNotes":null,"voiceActor":{"id":1,"name":{"full":"Ruriko"},"image":{"large":"https://s4.example/staff/large/default.jpg"}}}],
            "en":[{"roleNotes":"","voiceActor":{"id":2,"name":{"full":"Ada"}}},{"roleNotes":"Young","voiceActor":{"id":3,"name":{"full":"Bea"}}},null]}]}}]}}}
            """;

        IReadOnlyList<CastCredit>? cast = await AniList(_ => body.Replace(",null]", "]")).Provider.GetCastAsync("3", null, CancellationToken.None);

        await Assert.That(cast!.Select(credit => (credit.Part, credit.Name, credit.Note, credit.PhotoUrl)))
            .IsEquivalentTo(new (int, string, string?, string?)[] { (7, "Ruriko", null, null), (7, "Ada", null, null), (7, "Bea", "Young", null) });
    }

    [Test]
    public async Task AniList_LooksUpHowAShowsSeasonsBelongTogetherOnce()
    {
        (AniListMetadataProvider provider, StubHttpMessageHandler handler) = AniList(ChainAnswers);
        await provider.FindSeasonAsync("1", 1, CancellationToken.None);
        int asked = handler.CallCount;

        await Assert.That((await provider.FindSeasonAsync("3", 1, CancellationToken.None))?.ProviderId).IsEqualTo("1");
        await Assert.That(handler.CallCount).IsEqualTo(asked);
    }

    [Test]
    public async Task AniList_WaitsAndAsksAgainWhenToldItIsTooSoon()
    {
        int calls = 0;
        StubHttpMessageHandler handler = new((_, _) =>
        {
            var response = new HttpResponseMessage(calls++ == 0 ? HttpStatusCode.TooManyRequests : HttpStatusCode.OK) { Content = new StringContent(ChainEnd) };
            response.Headers.RetryAfter = new(TimeSpan.Zero);
            return Task.FromResult(response);
        });

        await Assert.That(await new AniListMetadataProvider(new HttpClient(handler)).FindByIdAsync("3", CancellationToken.None)).IsNotNull();
        await Assert.That(calls).IsEqualTo(2);
    }

    [Test]
    public async Task Tmdb_FindsASeason_AndNamesItByTheShow()
    {
        (TmdbMetadataProvider provider, List<string> asked) = Tmdb(_ => (HttpStatusCode.OK, """{"name":"Season 2","overview":"More.","air_date":"2024-01-05","poster_path":"/p.jpg"}"""));

        MetadataMatch? found = await provider.FindSeasonAsync("154/season/1", 2, CancellationToken.None);

        await Assert.That(asked.Single()).StartsWith("/3/tv/154/season/2?");
        await Assert.That((found?.ProviderId, found?.Year)).IsEqualTo(("154/season/2", 2024));
        await Assert.That(TmdbMetadataProvider.GetShowId(found!.ProviderId)).IsEqualTo("154");
    }

    [Test]
    public async Task Tmdb_ChoosesTheEnglishLogo_AndWordlessPictures_TheSharpOnesFirst()
    {
        const string body = """
            {"overview":"Tides.","first_air_date":"2021-03-01","last_air_date":"2024-02-01","genres":[{"id":18}],"backdrop_path":"/b0.jpg","images":{
            "logos":[{"file_path":"/l1.svg","iso_639_1":"en","vote_average":9},{"file_path":"/l2.png","iso_639_1":"en","vote_average":5},{"file_path":"/l3.png","iso_639_1":null,"vote_average":8}],
            "backdrops":[{"file_path":"/b1.jpg","iso_639_1":"en","vote_average":9,"width":3840},{"file_path":"/b2.jpg","iso_639_1":null,"vote_average":5,"width":1920},{"file_path":"/b3.jpg","iso_639_1":null,"vote_average":8,"width":640},
            {"file_path":"/b4.jpg","iso_639_1":null,"vote_average":7,"width":1280},{"file_path":"/b5.jpg","iso_639_1":null,"vote_average":6,"width":3840}]}}
            """;

        TitleDetails? title = await Tmdb(_ => (HttpStatusCode.OK, body)).Provider.GetTitleAsync("154", CancellationToken.None);

        await Assert.That(title?.LogoUrl).IsEqualTo("https://image.tmdb.org/t/p/original/l2.png");
        await Assert.That(title!.ArtUrls!).IsEquivalentTo(
            new[] { "/b5.jpg", "/b2.jpg", "/b4.jpg" }.Select(path => "https://image.tmdb.org/t/p/original" + path), TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await Assert.That((title?.FirstYear, title?.LastYear)).IsEqualTo((2021, 2024));
    }

    [Test]
    public async Task Tmdb_FindsAFilmsPicture()
    {
        (TmdbMetadataProvider provider, List<string> asked) = Tmdb(_ => (HttpStatusCode.OK, """{"overview":"Tides.","backdrop_path":"/b0.jpg"}"""));

        TitleDetails? title = await provider.GetTitleAsync("movie/154", CancellationToken.None);

        await Assert.That(asked.Single()).StartsWith("/3/movie/154?");
        await Assert.That(title?.ArtUrls?.Single()).IsEqualTo("https://image.tmdb.org/t/p/original/b0.jpg");
        await Assert.That(title!.IsFilm).IsTrue();
    }

    [Test]
    public async Task Tmdb_TellsGuestsFromTheMainCast()
    {
        const string body = """
            {"cast":[{"id":3,"name":"Cy","order":0,"total_episode_count":2,"roles":[{"character":"A ferryman"}]},
            {"id":2,"name":"Bo","order":2,"total_episode_count":5,"roles":[{"character":"Ines"},{"character":""}]},
            {"id":1,"name":"Al","order":1,"total_episode_count":10,"profile_path":"/a.jpg","roles":[{"character":"Tam"}]}]}
            """;

        IReadOnlyList<CastCredit>? cast = await Tmdb(_ => (HttpStatusCode.OK, body)).Provider.GetCastAsync("154", 1, CancellationToken.None);

        await Assert.That(cast!.Select(credit => (credit.Name, credit.Role, credit.Character))).IsEquivalentTo(
            new[] { ("Al", CastRole.Main, (string?)"Tam"), ("Bo", CastRole.Main, "Ines"), ("Cy", CastRole.Guest, "A ferryman") });
        await Assert.That(cast[0].PhotoUrl).IsEqualTo("https://image.tmdb.org/t/p/w185/a.jpg");
    }

    [Test]
    public async Task Tmdb_ReadsAFilmsYearAndItsCastInOrder()
    {
        const string body = """
            {"release_date":"2023-12-21","cast":[{"id":2,"name":"Bo","order":1,"character":"Ren"},
            {"id":1,"name":"Al","order":0,"profile_path":"/a.jpg","character":"Mio (voice)"},{"id":3,"name":"Cy","order":2,"character":""}]}
            """;
        (TmdbMetadataProvider provider, _) = Tmdb(request => (HttpStatusCode.OK, body));

        await Assert.That((await provider.GetTitleAsync("movie/9", CancellationToken.None))?.FirstYear).IsEqualTo(2023);
        IReadOnlyList<CastCredit>? cast = await provider.GetCastAsync("movie/9", null, CancellationToken.None);
        await Assert.That(string.Join("; ", cast!.Select(credit => $"{credit.Name}, {credit.Role}, {credit.Character}")))
            .IsEqualTo("Al, Main, Mio; Bo, Main, Ren; Cy, Main, ");
    }

    [Test]
    public async Task Tmdb_AMissingSeasonIsNobody_ButAFailureIsNoAnswer()
    {
        await Assert.That((await Tmdb(_ => (HttpStatusCode.NotFound, "{}")).Provider.GetCastAsync("154", 9, CancellationToken.None))!).IsEmpty();
        await Assert.That(await Tmdb(_ => (HttpStatusCode.InternalServerError, "")).Provider.GetCastAsync("154", 1, CancellationToken.None)).IsNull();
        await Assert.That(await Tmdb(_ => (HttpStatusCode.OK, "<html>")).Provider.GetCastAsync("154", 1, CancellationToken.None)).IsNull();
    }
}
