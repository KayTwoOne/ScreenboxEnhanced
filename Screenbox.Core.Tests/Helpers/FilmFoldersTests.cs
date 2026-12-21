using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Screenbox.Core.Helpers;
using Screenbox.Core.Services;

namespace Screenbox.Core.Tests.Helpers;

public sealed class FilmFoldersTests
{
    private const string Root = @"D:\Media";
    private static readonly HashSet<string> Roots = new(StringComparer.OrdinalIgnoreCase) { Root };
    private static readonly Dictionary<string, string> NoTitles = new(StringComparer.OrdinalIgnoreCase);

    private static string NameOf(string path, params string[] films) =>
        MediaNames.Describe(path, Roots, NoTitles, FilmFolders.FindShared(films)).Line;

    [Test]
    public async Task FilmsInOneFolder_KeepTheirOwnNames()
    {
        string[] films = [$@"{Root}\Collection\Kestrel Road (2007).mkv", $@"{Root}\Collection\Winterlight.2014.1080p.BluRay.mkv"];

        await Assert.That(NameOf(films[0], films)).IsEqualTo("Kestrel Road (2007)");
        await Assert.That(NameOf(films[1], films)).IsEqualTo("Winterlight (2014)");
    }

    [Test]
    public async Task FilmAloneInItsFolder_StillTakesTheFoldersName()
    {
        string film = $@"{Root}\Kestrel Road\Turmfalkenweg.1080p.mkv";

        await Assert.That(NameOf(film, film)).IsEqualTo("Kestrel Road");
    }

    [Test]
    public async Task OnlyFilmInAFolderCalledMovies_IsNotCalledMovies()
    {
        string film = $@"{Root}\Movies\Kestrel Road (2007).mkv";

        await Assert.That(NameOf(film, film)).IsEqualTo("Kestrel Road (2007)");
    }

    [Test]
    public async Task CustomTitleOfASharedFolder_DoesNotNameItsFilms()
    {
        string[] films = [$@"{Root}\Collection\Kestrel Road.mkv", $@"{Root}\Collection\Winterlight.mkv"];
        Dictionary<string, string> titles = new(StringComparer.OrdinalIgnoreCase) { [$@"{Root}\Collection"] = "Film Night" };

        await Assert.That(MediaNames.Describe(films[0], Roots, titles, FilmFolders.FindShared(films)).Line).IsEqualTo("Kestrel Road");
    }

    [Test]
    [Arguments("Kestrel Road CD1.avi", "Kestrel Road CD2.avi", false)]
    [Arguments("Kestrel.Road.2007.1080p.mkv", "Kestrel.Road.2007.2160p.mkv", false)]
    [Arguments("Kestrel Road.mkv", "Kestrel Road-sample.mkv", false)]
    [Arguments("Lantern Hours (1981).mkv", "Lantern Hours (2013).mkv", true)]
    [Arguments("Kestrel Road.mkv", "Kestrel Road 2.mkv", true)]
    public async Task FindShared_CountsFilmsRatherThanFiles(string first, string second, bool shared)
    {
        await Assert.That(FilmFolders.FindShared([$@"{Root}\X\{first}", $@"{Root}\X\{second}"]).Contains($@"{Root}\X")).IsEqualTo(shared);
    }

    [Test]
    public async Task ChooseTargets_LooksUpWhatIsOneTitle()
    {
        string[] films =
        [
            $@"{Root}\Loose (2001).mkv",
            $@"{Root}\Movies\Alpha.mkv", $@"{Root}\Movies\Beta.mkv",
            $@"{Root}\Films\Gamma (2010)\gamma.mkv",
            $@"{Root}\Delta\Delta.mkv", $@"{Root}\Delta\Making of Delta.mkv",
            $@"{Root}\Show\The Film.mkv"
        ];
        string[] episodes = [$@"{Root}\Show\Season 1\Show - S01E01.mkv"];
        string[] known = [$@"{Root}\Movies", $@"{Root}\Show", $@"{Root}\Delta", $@"{Root}\Movies\Alpha.mkv", $@"{Root}\Movies\Gone.mkv", $@"{Root}\Unread"];

        Dictionary<string, bool> targets = FilmFolders.ChooseTargets(known, films, episodes, Roots)
            .ToDictionary(target => target.Path[(Root.Length + 1)..], target => target.IsFilm);

        await Assert.That(targets).IsEquivalentTo(new Dictionary<string, bool>
        {
            ["Show"] = false,
            ["Delta"] = true,
            ["Unread"] = false,
            [@"Films\Gamma (2010)"] = true,
            ["Loose (2001).mkv"] = true,
            [@"Movies\Alpha.mkv"] = true,
            [@"Movies\Beta.mkv"] = true,
            [@"Delta\Delta.mkv"] = true,
            [@"Delta\Making of Delta.mkv"] = true
        });
    }

    [Test]
    public async Task ChooseTargets_LooksUpSeriesThatWereNeverOpened()
    {
        string[] episodes =
        [
            $@"{Root}\Lantern Hours\Season 1\e01.mkv",
            $@"{Root}\Shelf\Glass Orchard\Glass Orchard Season 2\e01.mkv",
            $@"{Root}\Quiet Harbour\S01\e01.mkv",
            $@"{Root}\Iron Vesper\Iron Vesper S02\e01.mkv",
            $@"{Root}\TV Shows\Kestrel Road - S01E01.mkv",
            $@"{Root}\Loose - S01E01.mkv"
        ];

        await Assert.That(FilmFolders.ChooseTargets([], [], episodes, Roots).Select(target => target.Path[(Root.Length + 1)..]))
            .IsEquivalentTo(new[]
            {
                "Lantern Hours", @"Shelf\Glass Orchard\Glass Orchard Season 2", @"Shelf\Glass Orchard",
                "Quiet Harbour", @"Iron Vesper\Iron Vesper S02", "Iron Vesper"
            });
    }

    [Test]
    [Arguments("Kestrel Road (2007) [1080p]", "Kestrel Road", 2007)]
    [Arguments("Kestrel.Road.2007.1080p.BluRay.x264", "Kestrel Road", 2007)]
    [Arguments("Iron Vesper Season 2 (2021)", "Iron Vesper", 2021)]
    [Arguments("Mr. Vale", "Mr. Vale", null)]
    [Arguments("Glass Tide 100", "Glass Tide 100", null)]
    [Arguments("Season 1", "", null)]
    [Arguments("S01", "", null)]
    [Arguments("Iron Vesper S2", "Iron Vesper", null)]
    [Arguments("Extras", "", null)]
    public async Task ToQuery_LeavesTheTitleAndItsYear(string name, string title, int? year)
    {
        await Assert.That(SeriesNameNormalizer.ToQuery(name)).IsEqualTo((title, year));
    }

    [Test]
    public async Task AFilmsRow_LastsAsLongAsItsFile()
    {
        using var fixture = new TestDirectoryFixture();
        string film = Path.Combine(fixture.DirectoryPath, "Kestrel Road.mkv");
        await File.WriteAllTextAsync(film, string.Empty);

        await Assert.That(ArtworkService.IsOrphanedFolderPath(film, [fixture.DirectoryPath], Path.Exists)).IsFalse();
        File.Delete(film);
        await Assert.That(ArtworkService.IsOrphanedFolderPath(film, [fixture.DirectoryPath], Path.Exists)).IsTrue();
    }
}
