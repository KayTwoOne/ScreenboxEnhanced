using Microsoft.Extensions.Logging.Abstractions;
using Screenbox.Core.Contexts;
using Screenbox.Core.Enums;
using Screenbox.Core.Factories;
using Screenbox.Core.MediaSources;
using Screenbox.Core.Models;
using Screenbox.Core.Services;
using Screenbox.Core.Tests.Helpers;
using Screenbox.Core.ViewModels;
using Windows.Storage;
using Windows.Storage.Search;

namespace Screenbox.Core.Tests.Services;

/// <summary>Covers the rule that a library scan Windows refuses leaves the cached library alone.</summary>
public sealed class LibraryScanFailureTests
{
    [Test]
    public async Task AFailedScan_KeepsTheCachedLibrary()
    {
        using var fixture = new TestDirectoryFixture();
        var database = new DatabaseService(NullLogger<DatabaseService>.Instance) { DbFolderPath = fixture.DirectoryPath };
        await database.InitializeAsync();
        await database.SaveMusicCacheAsync([@"D:\Songs"], [new MusicCacheRecordDto { Path = @"D:\Songs\Paper Harbour.mp3", Title = "Paper Harbour" }]);
        await database.SaveVideoCacheAsync([@"D:\Shows"], [new VideoCacheRecordDto { Path = @"D:\Shows\Kestrel Road.mkv", Title = "Kestrel Road" }]);

        var files = new FilesService(NullLogger<FilesService>.Instance);
        var service = new LibraryService(new LibrarySettingsContext(new MemorySettingsStorage()), null!, database, null!,
            new MediaViewModelFactory(new MediaSourceFactory(files), new LibraryContext()), NullLogger<LibraryService>.Instance);
        StorageFileQueryResult query = await CreateFailingQueryAsync(fixture.DirectoryPath);

        // No library is needed: the scan never gets as far as saving its folders.
        MusicLibrary music = await service.FetchMusicAsync(null!, query, useCache: false, CancellationToken.None);
        VideosLibrary videos = await service.FetchVideosAsync(null!, query, useCache: false, CancellationToken.None);

        await Assert.That(music.Songs).IsEmpty();
        await Assert.That(videos.Videos).IsEmpty();
        await Assert.That((await database.LoadLibraryCacheAsync(MediaPlaybackType.Music)).Records.Count).IsEqualTo(1);
        await Assert.That((await database.LoadLibraryCacheAsync(MediaPlaybackType.Video)).Records.Count).IsEqualTo(1);
    }

    [Test]
    public async Task ReadingEverythingAgain_KeepsWhenEachVideoWasAdded()
    {
        using var fixture = new TestDirectoryFixture();
        string shows = Directory.CreateDirectory(Path.Combine(fixture.DirectoryPath, "Shows")).FullName;
        string known = Path.Combine(shows, "Kestrel Road.mkv");
        await File.WriteAllTextAsync(known, "x");
        await File.WriteAllTextAsync(Path.Combine(shows, "Northline.mkv"), "x");
        var added = new DateTimeOffset(2025, 3, 4, 0, 0, 0, TimeSpan.Zero);
        var database = new DatabaseService(NullLogger<DatabaseService>.Instance) { DbFolderPath = fixture.DirectoryPath };
        await database.InitializeAsync();
        await database.SaveVideoCacheAsync([shows], [new VideoCacheRecordDto { Path = known, Title = "Kestrel Road", DateAdded = added }]);
        var files = new FilesService(NullLogger<FilesService>.Instance);
        var service = new LibraryService(new LibrarySettingsContext(new MemorySettingsStorage()), new TestMetadataService(), database, null!,
            new MediaViewModelFactory(new MediaSourceFactory(files), new LibraryContext()), NullLogger<LibraryService>.Instance);
        StorageFileQueryResult query = (await StorageFolder.GetFolderFromPathAsync(shows)).CreateFileQuery();

        var found = new Found();
        try
        {
            await service.FetchVideosAsync(null!, query, useCache: false, CancellationToken.None, found);
        }
        catch (NullReferenceException)
        {
            // Saving needs a real library. What was found is reported before that.
        }

        await Assert.That(found.Videos.Count).IsEqualTo(2);
        await Assert.That(found.Videos.Single(video => video.Location == known).DateAdded).IsEqualTo(added);
        await Assert.That(found.Videos.Single(video => video.Location != known).DateAdded.Year).IsGreaterThan(2025);
    }

    private sealed class Found : IProgress<VideosLibrary>
    {
        public IReadOnlyList<MediaViewModel> Videos { get; private set; } = [];

        public void Report(VideosLibrary value) => Videos = value.Videos;
    }

    /// <summary>Windows refuses a search by title on a folder it has not indexed, and the temporary folder is not indexed.</summary>
    private static async Task<StorageFileQueryResult> CreateFailingQueryAsync(string path)
    {
        StorageFolder folder = await StorageFolder.GetFolderFromPathAsync(path);
        StorageFileQueryResult query = folder.CreateFileQueryWithOptions(new QueryOptions(CommonFileQuery.OrderByTitle, [".mp3"]));
        Exception? failure = null;
        try
        {
            await query.GetFilesAsync(0, 50);
        }
        catch (Exception e)
        {
            failure = e;
        }

        Skip.When(failure is null, "Windows answers this search here, so there is no failed scan to test.");
        return query;
    }

    [Test]
    public async Task ASecondQuery_IsReadFromItsOwnStart()
    {
        using var fixture = new TestDirectoryFixture();
        await File.WriteAllTextAsync(Path.Combine(fixture.DirectoryPath, "Kestrel Road.mkv"), "x");
        await File.WriteAllTextAsync(Path.Combine(fixture.DirectoryPath, "Northline.mkv"), "x");
        var sources = new MediaSourceFactory(new FilesService(NullLogger<FilesService>.Instance));
        var service = new LibraryService(new LibrarySettingsContext(new MemorySettingsStorage()), new TestMetadataService(), null!, null!,
            new MediaViewModelFactory(sources, new LibraryContext()), NullLogger<LibraryService>.Instance);
        StorageFileQueryResult query = (await StorageFolder.GetFolderFromPathAsync(fixture.DirectoryPath)).CreateFileQuery();
        List<MediaViewModel> found = [new(sources.Create(@"D:\Shows\Lantern Hours.mkv")), new(sources.Create(@"D:\Shows\Paper Harbour.mkv"))];

        bool finished = await service.BatchFetchVideosAsync(query, found, new Dictionary<string, DateTimeOffset>(), CancellationToken.None, null);

        await Assert.That(finished).IsTrue();
        await Assert.That(found.Count).IsEqualTo(4);
    }
}
