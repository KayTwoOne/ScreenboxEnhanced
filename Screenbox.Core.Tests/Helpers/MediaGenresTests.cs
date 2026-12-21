using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Screenbox.Core.Enums;
using Screenbox.Core.Helpers;

namespace Screenbox.Core.Tests.Helpers;

public sealed class MediaGenresTests
{
    private static Dictionary<string, IReadOnlyList<MediaGenre>> Matches(params (string Path, MediaGenre[] Genres)[] matches) =>
        matches.ToDictionary(match => match.Path, match => (IReadOnlyList<MediaGenre>)match.Genres, StringComparer.OrdinalIgnoreCase);

    [Test]
    public async Task FromTmdb_SplitsJoinedGenresAndLeavesOutWhatItDoesNotKnow()
    {
        await Assert.That(MediaGenres.FromTmdb([10765, 878, 10770, 999999]))
            .IsEquivalentTo(new[] { MediaGenre.ScienceFiction, MediaGenre.Fantasy });
        await Assert.That(MediaGenres.FromTmdb(null)).IsEmpty();
    }

    [Test]
    public async Task FromNames_ReadsBothAnimeSourcesAsOneList()
    {
        await Assert.That(MediaGenres.FromNames(["Sci-Fi", "Suspense", "Thriller", "Award Winning", null]))
            .IsEquivalentTo(new[] { MediaGenre.ScienceFiction, MediaGenre.Thriller });
    }

    [Test]
    public async Task FindTitles_AreDirectlyBeneathALibraryFolder()
    {
        var roots = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { @"D:\Media", @"E:\" };

        await Assert.That(MediaGenres.FindTitles(
                [@"D:\Media\Show\Season 1\e1.mkv", @"D:\media\show\Season 2\e1.mkv", @"D:\Media\Loose.mkv", @"E:\Films\a.mkv", @"C:\Else\b.mkv"], roots))
            .IsEquivalentTo(new[] { @"D:\Media\Show", @"D:\Media\Loose.mkv", @"E:\Films" });
    }

    [Test]
    public async Task ForTitles_PrefersATitlesOwnMatchToWhatIsInsideIt()
    {
        Dictionary<string, IReadOnlyCollection<MediaGenre>> titles = MediaGenres.ForTitles([@"D:\Media\Show", @"D:\Media\Films", @"D:\Media\Unmatched"],
            Matches((@"D:\Media\Show", [MediaGenre.Drama]), (@"D:\Media\Show\Season 2", [MediaGenre.Horror]),
                (@"D:\Media\Films\a.mkv", [MediaGenre.Comedy]), (@"D:\Media\Films\b.mkv", [MediaGenre.War]), (@"D:\Gone", [MediaGenre.Kids])));

        await Assert.That(titles[@"d:\media\show"]).IsEquivalentTo(new[] { MediaGenre.Drama });
        await Assert.That(titles[@"D:\Media\Films"]).IsEquivalentTo(new[] { MediaGenre.Comedy, MediaGenre.War });
        await Assert.That(titles.Count).IsEqualTo(2);
    }

    [Test]
    public async Task CreateCards_WaitForThreeGenresWithTwoTitlesEach()
    {
        MediaGenre[] three = [MediaGenre.Drama, MediaGenre.Comedy, MediaGenre.War];
        var titles = new Dictionary<string, IReadOnlyCollection<MediaGenre>> { ["a"] = three, ["b"] = [MediaGenre.Drama, MediaGenre.Comedy] };
        await Assert.That(MediaGenres.CreateCards(titles, new Dictionary<string, string>())).IsEmpty();

        titles["c"] = [MediaGenre.War, MediaGenre.Drama];
        IReadOnlyList<GenreCard> cards = MediaGenres.CreateCards(titles, new Dictionary<string, string> { ["c"] = "c.jpg", ["a"] = "a.jpg" });

        await Assert.That(string.Join(", ", cards.Select(card => $"{card.Genre} {card.Titles}"))).IsEqualTo("Drama 3, Comedy 2, War 2");
        await Assert.That(string.Join(", ", cards[0].Posters)).IsEqualTo("a.jpg, c.jpg");
    }
}
