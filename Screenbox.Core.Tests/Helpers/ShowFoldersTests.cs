using Screenbox.Core.Helpers;

namespace Screenbox.Core.Tests.Helpers;

public sealed class ShowFoldersTests
{
    private static readonly HashSet<string> Roots = new([@"D:\Media", @"E:\Lantern Hours"], StringComparer.OrdinalIgnoreCase);

    [Test]
    public async Task Walk_StopsBelowTheLibraryFolder()
    {
        (IReadOnlyList<string> paths, bool inLibrary) = ShowFolders.Walk(@"D:\Media\Lantern Hours\Season 2\E01.mkv", Roots, 32);

        await Assert.That(inLibrary).IsTrue();
        await Assert.That(paths).IsEquivalentTo(new[] { @"D:\Media\Lantern Hours\Season 2", @"D:\Media\Lantern Hours" });
    }

    [Test]
    public async Task Walk_OutsideTheLibrary_StopsAboveTheDrive()
    {
        (IReadOnlyList<string> paths, bool inLibrary) = ShowFolders.Walk(@"F:\Downloads\Glass Orchard\E01.mkv", Roots, 32);

        await Assert.That(inLibrary).IsFalse();
        await Assert.That(paths).IsEquivalentTo(new[] { @"F:\Downloads\Glass Orchard", @"F:\Downloads" });
    }

    [Test]
    public async Task Locate_TheShowIsTheFolderAboveItsSeasons()
    {
        ShowLocation? show = ShowFolders.Locate(@"D:\Media\Lantern Hours\Season 2\E01.mkv", Roots, 32);

        await Assert.That(show!.ShowPath).IsEqualTo(@"D:\Media\Lantern Hours");
        await Assert.That(show.ShowName).IsEqualTo("Lantern Hours");
        await Assert.That(show.Paths).IsEquivalentTo(new[] { @"D:\Media\Lantern Hours\Season 2", @"D:\Media\Lantern Hours" });
    }

    [Test]
    public async Task Locate_ALibraryFolderCanBeTheShow()
    {
        ShowLocation? show = ShowFolders.Locate(@"E:\Lantern Hours\Season 3\E01.mkv", Roots, 32);

        await Assert.That(show!.ShowPath).IsEqualTo(@"E:\Lantern Hours");
        await Assert.That(show.ShowName).IsEqualTo("Lantern Hours");
    }

    [Test]
    public async Task Locate_NamesTheShowWithoutItsSeasonSuffix()
    {
        ShowLocation? show = ShowFolders.Locate(@"D:\Media\Lantern Hours Season 3\E01.mkv", Roots, 32);

        await Assert.That(show!.ShowPath).IsEqualTo(@"D:\Media\Lantern Hours Season 3");
        await Assert.That(show.ShowName).IsEqualTo("Lantern Hours");
    }

    [Test]
    [Arguments(@"F:\Downloads\Lantern Hours S3\E25.mkv", "Lantern Hours")]
    [Arguments(@"F:\Downloads\[Group] Lantern Hours Part 2\E25.mkv", "Lantern Hours")]
    public async Task Locate_NamesAReleaseFolderAsItsShow(string file, string expected)
    {
        await Assert.That(ShowFolders.Locate(file, Roots, 32)!.ShowName).IsEqualTo(expected);
    }

    [Test]
    public async Task Locate_AFileAtADriveRootHasNoShow()
    {
        await Assert.That(ShowFolders.Locate(@"F:\E01.mkv", Roots, 32)).IsNull();
    }
}
