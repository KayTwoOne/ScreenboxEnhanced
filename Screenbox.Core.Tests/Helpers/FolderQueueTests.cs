using Screenbox.Core.Helpers;

namespace Screenbox.Core.Tests.Helpers;

public sealed class FolderQueueTests
{
    private static readonly string[] Library =
    [
        @"D:\Shows\LH\Season 3\Lantern Hours - 057.mkv",
        @"D:\Shows\LH\Season 2\Lantern Hours - 030.mkv",
        @"D:\Shows\LH\Season 3\Lantern Hours - 048.mkv",
        @"D:\Shows\LH\Season 3\Lantern Hours - 056.mkv",
        @"D:\Shows\LH\Season 3\Lantern Hours - 049.mkv",
    ];

    [Test]
    public async Task Build_KeepsOnlyTheFolder_InEpisodeOrder()
    {
        List<string> queue = FolderQueue.Build(Library, l => l, @"d:\shows\lh\season 3\Lantern Hours - 056.mkv");

        string[] expected =
        [
            @"D:\Shows\LH\Season 3\Lantern Hours - 048.mkv",
            @"D:\Shows\LH\Season 3\Lantern Hours - 049.mkv",
            @"D:\Shows\LH\Season 3\Lantern Hours - 056.mkv",
            @"D:\Shows\LH\Season 3\Lantern Hours - 057.mkv",
        ];
        await Assert.That(string.Join("|", queue)).IsEqualTo(string.Join("|", expected));
    }

    [Test]
    public async Task Build_IsEmpty_WhenTheItemIsNotInTheLibrary()
    {
        List<string> queue = FolderQueue.Build(Library, l => l, @"D:\Shows\LH\Season 3\Lantern Hours - 060.mkv");

        await Assert.That(queue).IsEmpty();
    }
}
