using Screenbox.Core.Helpers;

namespace Screenbox.Core.Tests.Helpers;

public sealed class FolderQueueTests
{
    private static readonly string[] Library =
    [
        @"D:\Anime\JJK\Season 3\Jujutsu Kaisen - 057.mkv",
        @"D:\Anime\JJK\Season 2\Jujutsu Kaisen - 030.mkv",
        @"D:\Anime\JJK\Season 3\Jujutsu Kaisen - 048.mkv",
        @"D:\Anime\JJK\Season 3\Jujutsu Kaisen - 056.mkv",
        @"D:\Anime\JJK\Season 3\Jujutsu Kaisen - 049.mkv",
    ];

    [Test]
    public async Task Build_KeepsOnlyTheFolder_InEpisodeOrder()
    {
        List<string> queue = FolderQueue.Build(Library, l => l, @"d:\anime\jjk\season 3\Jujutsu Kaisen - 056.mkv");

        string[] expected =
        [
            @"D:\Anime\JJK\Season 3\Jujutsu Kaisen - 048.mkv",
            @"D:\Anime\JJK\Season 3\Jujutsu Kaisen - 049.mkv",
            @"D:\Anime\JJK\Season 3\Jujutsu Kaisen - 056.mkv",
            @"D:\Anime\JJK\Season 3\Jujutsu Kaisen - 057.mkv",
        ];
        await Assert.That(string.Join("|", queue)).IsEqualTo(string.Join("|", expected));
    }

    [Test]
    public async Task Build_IsEmpty_WhenTheItemIsNotInTheLibrary()
    {
        List<string> queue = FolderQueue.Build(Library, l => l, @"D:\Anime\JJK\Season 3\Jujutsu Kaisen - 060.mkv");

        await Assert.That(queue).IsEmpty();
    }
}
