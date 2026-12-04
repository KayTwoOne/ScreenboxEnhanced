using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Screenbox.Core.Enums;
using Screenbox.Core.Models;
using Screenbox.Core.Services;
using Screenbox.Core.Tests.Helpers;

namespace Screenbox.Core.Tests.Database;

public sealed class ShowTrackDefaultsStoreTests
{
    private const string Show = @"D:\Media\Lantern Hours";

    private static async Task<DatabaseService> OpenAsync(TestDirectoryFixture fixture)
    {
        var db = new DatabaseService(NullLogger<DatabaseService>.Instance) { DbFolderPath = fixture.DirectoryPath };
        await db.InitializeAsync();
        return db;
    }

    [Test]
    public async Task SaveThenList_KeepsBothTracks()
    {
        using var fixture = new TestDirectoryFixture();
        DatabaseService db = await OpenAsync(fixture);
        ShowTrackDefaultsDto saved = new(Show, "Lantern Hours", new TrackPreference("Japanese", "Japanese", "ja"),
            new TrackPreference("Full Subs (English)", "English", "en"));

        await db.SaveShowTrackDefaultsAsync(saved);

        List<ShowTrackDefaultsDto> list = await db.ListShowTrackDefaultsAsync();
        await Assert.That(list.Count).IsEqualTo(1);
        await Assert.That(list[0]).IsEqualTo(saved);
    }

    [Test]
    public async Task SubtitlesOff_IsKept()
    {
        using var fixture = new TestDirectoryFixture();
        DatabaseService db = await OpenAsync(fixture);

        await db.SaveShowTrackDefaultsAsync(new ShowTrackDefaultsDto(Show, "Lantern Hours", null, new TrackPreference("", "", "", IsOff: true)));

        ShowTrackDefaultsDto row = (await db.ListShowTrackDefaultsAsync())[0];
        await Assert.That(row.Audio).IsNull();
        await Assert.That(row.Subtitle!.IsOff).IsTrue();
    }

    [Test]
    public async Task SavingNeither_RemovesTheRow()
    {
        using var fixture = new TestDirectoryFixture();
        DatabaseService db = await OpenAsync(fixture);
        await db.SaveShowTrackDefaultsAsync(new ShowTrackDefaultsDto(Show, "Lantern Hours", new TrackPreference("Japanese", "Japanese", "ja"), null));

        await db.SaveShowTrackDefaultsAsync(new ShowTrackDefaultsDto(Show, "Lantern Hours", null, null));

        await Assert.That((await db.ListShowTrackDefaultsAsync()).Count).IsEqualTo(0);
    }

    [Test]
    public async Task ADatabaseFromBeforeTheTable_GainsIt_AndKeepsItsCategories()
    {
        using var fixture = new TestDirectoryFixture();
        DatabaseService db = await OpenAsync(fixture);
        await db.SaveFolderCategoryAsync(MediaPlaybackType.Video, new FolderCategoryDto("a", "Anime", 0, false, [Show]));
        using (var connection = new SqliteConnection($"Data Source={Path.Combine(fixture.DirectoryPath, "screenbox.db")};Pooling=False"))
        {
            connection.Open();
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "DROP TABLE show_track_defaults;";
            cmd.ExecuteNonQuery();
        }

        DatabaseService reopened = await OpenAsync(fixture);
        await reopened.SaveShowTrackDefaultsAsync(new ShowTrackDefaultsDto(Show, "Lantern Hours", new TrackPreference("Japanese", "Japanese", "ja"), null));

        await Assert.That((await reopened.ListShowTrackDefaultsAsync()).Count).IsEqualTo(1);
        await Assert.That((await reopened.ListFolderCategoriesAsync(MediaPlaybackType.Video))[0].FolderPaths).IsEquivalentTo(new[] { Show });
    }
}
