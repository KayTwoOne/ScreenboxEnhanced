using System.Runtime.CompilerServices;
using Microsoft.Extensions.Logging.Abstractions;
using Screenbox.Core.Contexts;
using Screenbox.Core.Coordinators;
using Screenbox.Core.Factories;
using Screenbox.Core.MediaSources;
using Screenbox.Core.Models;
using Screenbox.Core.Services;
using Screenbox.Core.Tests.Helpers;
using Screenbox.Core.ViewModels;
using Windows.Storage;
using Windows.Storage.Search;

namespace Screenbox.Core.Tests.Coordinators;

/// <summary>Covers the rule that only the newest library refresh is shown.</summary>
public sealed class LibraryCoordinatorTests
{
    private sealed class FakeLibraryService : ILibraryService
    {
        public List<(TaskCompletionSource<VideosLibrary> Source, CancellationToken Token)> Calls { get; } = [];

        public Task<VideosLibrary> FetchVideosAsync(StorageLibrary library, StorageFileQueryResult queryResult, bool useCache,
            CancellationToken cancellationToken, IProgress<VideosLibrary>? progress = null)
        {
            var source = new TaskCompletionSource<VideosLibrary>();
            Calls.Add((source, cancellationToken));
            return source.Task;
        }

        public Task<MusicLibrary> FetchMusicAsync(StorageLibrary library, StorageFileQueryResult queryResult, bool useCache,
            CancellationToken cancellationToken, IProgress<MusicLibrary>? progress = null) => throw new NotSupportedException();
        public Task<StorageLibrary> InitializeMusicLibraryAsync() => throw new NotSupportedException();
        public Task<StorageLibrary> InitializeVideosLibraryAsync() => throw new NotSupportedException();
        public StorageFileQueryResult CreateMusicLibraryQuery(bool useIndexer) => throw new NotSupportedException();
        public StorageFileQueryResult CreateVideosLibraryQuery(bool useIndexer) => throw new NotSupportedException();
    }

    private sealed class NothingHidden : IHiddenPathsService
    {
        public Task LoadAsync() => Task.CompletedTask;
        public Task<bool> SetHiddenAsync(string path, bool isHidden) => throw new NotSupportedException();
    }

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_videosQuery")]
    private static extern ref StorageFileQueryResult? VideosQuery(LibraryCoordinator coordinator);

    private static T Blank<T>() where T : class => Unsafe.As<T>(RuntimeHelpers.GetUninitializedObject(typeof(T)));

    private static LibraryCoordinator Create(LibraryContext context, FakeLibraryService service)
    {
        DispatcherQueueTestHelper.EnsureDispatcherQueue();
        context.VideosStorageLibrary = Blank<StorageLibrary>();
        var files = new FilesService(NullLogger<FilesService>.Instance);

        // Folder titles cannot be read here, which the coordinator allows for.
        var coordinator = new LibraryCoordinator(context, service, new LibrarySettingsContext(new MemorySettingsStorage()),
            new ThrowingDatabaseService(), new MediaViewModelFactory(new MediaSourceFactory(files), context),
            new NothingHidden(), NullLogger<LibraryCoordinator>.Instance);
        VideosQuery(coordinator) = Blank<StorageFileQueryResult>();
        return coordinator;
    }

    [Test]
    public async Task AThirdRefresh_CancelsTheSecond_AndTheOlderResultIsDropped()
    {
        var context = new LibraryContext();
        var service = new FakeLibraryService();
        LibraryCoordinator coordinator = Create(context, service);

        Task first = coordinator.FetchVideosAsync();
        Task second = coordinator.FetchVideosAsync();
        service.Calls[0].Source.SetCanceled(service.Calls[0].Token);
        await first;
        Task third = coordinator.FetchVideosAsync();
        await Assert.That(service.Calls[1].Token.IsCancellationRequested).IsTrue();

        var newest = new List<MediaViewModel>();
        service.Calls[2].Source.SetResult(new VideosLibrary(newest));
        await third;
        service.Calls[1].Source.SetResult(new VideosLibrary(new List<MediaViewModel>()));
        await second;

        await Assert.That(ReferenceEquals(context.Videos.All, newest)).IsTrue();
        await Assert.That(context.IsLoadingVideos).IsFalse();
    }

    [Test]
    public async Task ASupersededRefresh_ThatStillFinishes_LeavesTheNewerOneLoading()
    {
        var context = new LibraryContext();
        var service = new FakeLibraryService();
        LibraryCoordinator coordinator = Create(context, service);

        Task first = coordinator.FetchVideosAsync();
        Task second = coordinator.FetchVideosAsync();
        service.Calls[0].Source.SetResult(new VideosLibrary(new List<MediaViewModel>()));
        await first;
        await Assert.That(context.IsLoadingVideos).IsTrue();
        await Assert.That(context.HasReadVideos).IsFalse();

        service.Calls[1].Source.SetResult(VideosLibrary.Empty);
        await second;
        await Assert.That(context.IsLoadingVideos).IsFalse();
    }
}
