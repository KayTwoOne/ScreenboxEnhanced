using CommunityToolkit.Mvvm.Messaging;
using CommunityToolkit.Mvvm.Messaging.Messages;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Screenbox.Core.Contexts;
using Screenbox.Core.MediaSources;
using Screenbox.Core.Models;
using Screenbox.Core.Services;
using Screenbox.Core.Tests.Helpers;
using Screenbox.Core.ViewModels;

namespace Screenbox.Core.Tests.Services;

public sealed class HiddenPathsServiceTests
{
    private const string Show = @"D:\Media\Lantern Hours";
    private const string Episode = Show + @"\Lantern Hours 01.mkv";
    private const string Film = @"D:\Media\Northline.mkv";

    private sealed class FailingStore : IHiddenPathsStore
    {
        public Task<List<string>> ListHiddenPathsAsync() => Task.FromResult(new List<string>());
        public Task SetPathHiddenAsync(string path, bool isHidden) => throw new IOException("disk full");
    }

    private static async Task<DatabaseService> OpenAsync(TestDirectoryFixture fixture)
    {
        var db = new DatabaseService(NullLogger<DatabaseService>.Instance) { DbFolderPath = fixture.DirectoryPath };
        await db.InitializeAsync();
        return db;
    }

    private static MediaViewModel CreateMedia(string path) =>
        new(new MediaSourceFactory(new FilesService(NullLogger<FilesService>.Instance)).Create(path));

    private static HiddenPathsService CreateService(IHiddenPathsStore store, LibraryContext context, IDatabaseService? db = null) =>
        new(store, context, new FolderStatsService(db!, NullLogger<FolderStatsService>.Instance), NullLogger<HiddenPathsService>.Instance);

    [Test]
    public async Task Hiding_TakesVideosOutAtOnce_AndShowingAgainPutsThemBack_WithoutAScan()
    {
        using var fixture = new TestDirectoryFixture();
        DatabaseService db = await OpenAsync(fixture);
        MediaViewModel episode = CreateMedia(Episode), film = CreateMedia(Film);
        var context = new LibraryContext { Videos = new VideosLibrary([episode, film]) { IsComplete = false } };
        HiddenPathsService service = CreateService(db, context, db);

        await Assert.That(await service.SetHiddenAsync(Show, true)).IsTrue();
        await Assert.That(context.Videos.Videos).IsEquivalentTo(new[] { film });

        // A hidden video played from Explorer must be the same item, or its title and progress would be read twice.
        await Assert.That(context.Videos.FindVideoByLocation(Episode)).IsSameReferenceAs(episode);
        await Assert.That(context.Videos.IsComplete).IsFalse();

        await service.SetHiddenAsync(Show, false);
        await Assert.That(context.Videos.Videos).IsEquivalentTo(new[] { episode, film });
    }

    [Test]
    public async Task WhatIsHidden_IsStillHiddenAfterARestart()
    {
        using var fixture = new TestDirectoryFixture();
        await CreateService(await OpenAsync(fixture), new LibraryContext()).SetHiddenAsync(Show + @"\", true);

        var context = new LibraryContext { Videos = new VideosLibrary([CreateMedia(Episode), CreateMedia(Film)]) };
        await CreateService(await OpenAsync(fixture), context).LoadAsync();

        await Assert.That(context.Hidden.Paths).IsEquivalentTo(new[] { Show });
        await Assert.That(context.Videos.Videos.Count).IsEqualTo(1);
    }

    [Test]
    public async Task AFailedSave_ChangesNothing()
    {
        var context = new LibraryContext { Videos = new VideosLibrary([CreateMedia(Film)]) };

        await Assert.That(await CreateService(new FailingStore(), context).SetHiddenAsync(Film, true)).IsFalse();

        await Assert.That(context.Videos.Videos.Count).IsEqualTo(1);
        await Assert.That(context.Hidden.Paths).IsEmpty();
    }

    [Test]
    public async Task ADatabaseFromBeforeTheTable_GainsIt()
    {
        using var fixture = new TestDirectoryFixture();
        await OpenAsync(fixture);
        using (var connection = new SqliteConnection($"Data Source={Path.Combine(fixture.DirectoryPath, "screenbox.db")};Pooling=False"))
        {
            connection.Open();
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "DROP TABLE hidden_paths;";
            cmd.ExecuteNonQuery();
        }

        DatabaseService reopened = await OpenAsync(fixture);
        await reopened.SetPathHiddenAsync(Show, true);
        await reopened.SetPathHiddenAsync(Show.ToUpperInvariant(), true);

        await Assert.That(await reopened.ListHiddenPathsAsync()).IsEquivalentTo(new[] { Show });
    }
}
