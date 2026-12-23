using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging.Abstractions;
using Screenbox.Core.Contexts;
using Screenbox.Core.Enums;
using Screenbox.Core.Helpers;
using Screenbox.Core.MediaSources;
using Screenbox.Core.Models;
using Screenbox.Core.Services;
using Screenbox.Core.Tests.Helpers;
using Screenbox.Core.ViewModels;
using Windows.Storage;

namespace Screenbox.Core.Tests.ViewModels;

/// <summary>Covers how <see cref="FolderViewPageViewModel"/> shows and changes the Videos library's categories.</summary>
public sealed class FolderViewPageCategoryTests
{
    private sealed class Library : IDisposable
    {
        public TestDirectoryFixture Fixture { get; } = new();
        public DatabaseService Database { get; private set; } = null!;
        public LibrarySettingsContext Settings { get; } = new(new MemorySettingsStorage());
        public List<StorageItemViewModel> Folders { get; } = [];
        public LibraryContext Context { get; } = new();
        public WatchStateService Watched { get; private set; } = null!;

        public static async Task<Library> CreateAsync(params string[] names)
        {
            var library = new Library();
            string dbDir = Path.Combine(library.Fixture.DirectoryPath, "db");
            Directory.CreateDirectory(dbDir);
            library.Database = new DatabaseService(NullLogger<DatabaseService>.Instance) { DbFolderPath = dbDir };
            await library.Database.InitializeAsync();
            library.Watched = new WatchStateService(library.Database, NullLogger<WatchStateService>.Instance);
            foreach (string name in names)
            {
                string path = Path.Combine(library.Fixture.DirectoryPath, name);
                Directory.CreateDirectory(path);
                StorageFolder folder = await StorageFolder.GetFolderFromPathAsync(path);
                library.Folders.Add(new StorageItemViewModel(null!, null!, null!, NullLogger<StorageItemViewModel>.Instance, folder, null!, null!, null!));
            }

            return library;
        }

        public FolderViewPageViewModel CreateViewModel(IFolderCategoryStore? store = null,
            MediaPlaybackType library = MediaPlaybackType.Video)
        {
            DispatcherQueueTestHelper.EnsureDispatcherQueue();
            var vm = new FolderViewPageViewModel(null!, null!, null!, null!, Database, null!, Watched,
                store ?? Database, Settings, Context, NullLogger<FolderViewPageViewModel>.Instance, new WeakReferenceMessenger())
            {
                IsCategoryRoot = true,
                Library = library
            };
            foreach (StorageItemViewModel folder in Folders) vm.Items.Add(folder);
            return vm;
        }

        /// <summary>Puts a video in a folder, added on the given day of the month.</summary>
        public async Task<string> AddVideoAsync(int folder, string name, int day, MediaNameKind kind = MediaNameKind.Episode)
        {
            string path = Path.Combine(Folders[folder].Path, name);
            await File.WriteAllTextAsync(path, "x");
            var media = new MediaViewModel(new MediaSourceFactory(new FilesService(NullLogger<FilesService>.Instance)).Create(path))
            {
                DateAdded = new DateTimeOffset(2026, 12, day, 0, 0, 0, TimeSpan.Zero)
            };
            media.Describe(new MediaName(kind, name, null, null));
            Context.Videos = new VideosLibrary([.. Context.Videos.Videos, media]);
            return path;
        }

        public void Dispose() => Fixture.Dispose();
    }

    private sealed class ThrowingStore : IFolderCategoryStore
    {
        public Task<List<FolderCategoryDto>> ListFolderCategoriesAsync(MediaPlaybackType library) => Task.FromResult(new List<FolderCategoryDto> { new("a", "Anime", 0, false, []) });
        public Task SaveFolderCategoryAsync(MediaPlaybackType library, FolderCategoryDto category) => throw new IOException("disk full");
        public Task SetFolderCategoryAsync(MediaPlaybackType library, string folderPath, string? categoryId) => throw new IOException("disk full");
        public Task DeleteFolderCategoryAsync(MediaPlaybackType library, string id) => throw new IOException("disk full");
        public Task SetFolderCategoryOrderAsync(MediaPlaybackType library, IReadOnlyList<string> idsInOrder) => throw new IOException("disk full");
        public Task SetFolderCategoryCollapsedAsync(MediaPlaybackType library, string id, bool isCollapsed) => throw new IOException("disk full");
    }

    private static string Describe(FolderViewPageViewModel vm) =>
        string.Join(" | ", vm.Groups.Select(g => (g.IsOther ? "Other" : g.Name) + (g.IsCollapsed ? " (collapsed)" : "") + ": " + string.Join(", ", g.Select(f => f.Name))));

    [Test]
    public async Task WithNoCategories_ThePageIsNotGrouped()
    {
        using Library library = await Library.CreateAsync("Lantern Hours", "Northline");
        FolderViewPageViewModel vm = library.CreateViewModel();

        await vm.LoadCategoriesAsync();

        await Assert.That(vm.IsGrouped).IsFalse();
        await Assert.That(vm.Groups).IsEmpty();
    }

    [Test]
    public async Task AwayFromTheRoot_ThePageIsNotGrouped()
    {
        using Library library = await Library.CreateAsync("Lantern Hours");
        FolderViewPageViewModel vm = library.CreateViewModel();
        await vm.SaveCategoryAsync(null, "Anime", [library.Folders[0].Path]);

        vm.IsCategoryRoot = false;
        await vm.LoadCategoriesAsync();

        await Assert.That(vm.IsGrouped).IsFalse();
    }

    [Test]
    public async Task SaveCategory_RegroupsWithOtherFoldersLast()
    {
        using Library library = await Library.CreateAsync("Lantern Hours", "Northline", "Clips");
        FolderViewPageViewModel vm = library.CreateViewModel();

        await Assert.That(await vm.SaveCategoryAsync(null, "  Anime ", [library.Folders[0].Path])).IsTrue();
        await vm.SaveCategoryAsync(null, "Films", [library.Folders[1].Path]);

        await Assert.That(vm.IsGrouped).IsTrue();
        await Assert.That(Describe(vm)).IsEqualTo("Anime: Lantern Hours | Films: Northline | Other: Clips");
        await Assert.That(vm.Groups[0].CanMoveUp).IsFalse();
        await Assert.That(vm.Groups[0].CanMoveDown).IsTrue();
        await Assert.That(vm.Groups[1].CanMoveDown).IsFalse();
        await Assert.That(vm.Groups[2].CanMoveUp).IsFalse();
        await Assert.That(vm.GetCategoryId(library.Folders[1])).IsEqualTo(vm.Groups[1].Id);
    }

    [Test]
    public async Task ToggleCollapsed_EmptiesTheSectionAndIsKeptAfterReopening()
    {
        using Library library = await Library.CreateAsync("Lantern Hours", "Glass Orchard", "Clips");
        FolderViewPageViewModel vm = library.CreateViewModel();
        await vm.SaveCategoryAsync(null, "Anime", [library.Folders[0].Path, library.Folders[1].Path]);

        await vm.ToggleCollapsedAsync(vm.Groups[0]);
        await vm.ToggleCollapsedAsync(vm.Groups[1]);

        await Assert.That(Describe(vm)).IsEqualTo("Anime (collapsed):  | Other (collapsed): ");
        await Assert.That(vm.Groups[0].FolderCount).IsEqualTo(2);
        await Assert.That(library.Settings.VideosOtherFoldersCollapsed).IsTrue();

        FolderViewPageViewModel reopened = library.CreateViewModel();
        await reopened.LoadCategoriesAsync();
        await Assert.That(Describe(reopened)).IsEqualTo("Anime (collapsed):  | Other (collapsed): ");

        await reopened.ToggleCollapsedAsync(reopened.Groups[0]);
        await Assert.That(Describe(reopened)).IsEqualTo("Anime: Lantern Hours, Glass Orchard | Other (collapsed): ");
    }

    [Test]
    public async Task MoveCategory_And_MoveFolder_AndDelete()
    {
        using Library library = await Library.CreateAsync("Lantern Hours", "Northline");
        FolderViewPageViewModel vm = library.CreateViewModel();
        await vm.SaveCategoryAsync(null, "Anime", [library.Folders[0].Path]);
        await vm.SaveCategoryAsync(null, "Films", []);

        await vm.MoveCategoryAsync(vm.Groups[1].Id!, -1);
        await vm.MoveFolderToCategoryAsync(library.Folders[1], vm.Groups[0].Id);
        await Assert.That(Describe(vm)).IsEqualTo("Films: Northline | Anime: Lantern Hours");

        await vm.DeleteCategoryAsync(vm.Groups[1].Id!);
        await Assert.That(Describe(vm)).IsEqualTo("Films: Northline | Other: Lantern Hours");
    }

    [Test]
    public async Task MoveFoldersToCategory_MovesASelectionTogetherAndBackOut()
    {
        using Library library = await Library.CreateAsync("Lantern Hours", "Northline", "Glass Orchard");
        FolderViewPageViewModel vm = library.CreateViewModel();
        await vm.SaveCategoryAsync(null, "Anime", []);

        await Assert.That(await vm.MoveFoldersToCategoryAsync([library.Folders[0], library.Folders[2]], vm.Groups[0].Id)).IsTrue();
        await Assert.That(Describe(vm)).IsEqualTo("Anime: Lantern Hours, Glass Orchard | Other: Northline");

        await vm.MoveFoldersToCategoryAsync([library.Folders[0], library.Folders[2]], null);
        await Assert.That(Describe(vm)).IsEqualTo("Anime:  | Other: Lantern Hours, Northline, Glass Orchard");
    }

    [Test]
    public async Task SaveCategory_KeepsMembersThatAreNotInTheLibraryRightNow()
    {
        using Library library = await Library.CreateAsync("Lantern Hours");
        await library.Database.SaveFolderCategoryAsync(MediaPlaybackType.Video, new FolderCategoryDto("a", "Anime", 0, false, [@"E:\Unplugged\Kestrel Road"]));
        FolderViewPageViewModel vm = library.CreateViewModel();
        await vm.LoadCategoriesAsync();

        // The dialog only lists what is in the library, so an edit must not drop the unplugged drive's folder.
        await vm.SaveCategoryAsync("a", "Anime", [library.Folders[0].Path]);

        List<FolderCategoryDto> saved = await library.Database.ListFolderCategoriesAsync(MediaPlaybackType.Video);
        await Assert.That(saved[0].FolderPaths).Contains(@"E:\Unplugged\Kestrel Road");
        await Assert.That(saved[0].FolderPaths.Count).IsEqualTo(2);
    }

    [Test]
    public async Task FailedWrite_ReturnsFalseAndKeepsTheSections()
    {
        using Library library = await Library.CreateAsync("Lantern Hours");
        FolderViewPageViewModel vm = library.CreateViewModel(new ThrowingStore());
        await vm.LoadCategoriesAsync();

        await Assert.That(await vm.SaveCategoryAsync(null, "Films", [])).IsFalse();
        await Assert.That(await vm.MoveFolderToCategoryAsync(library.Folders[0], "a")).IsFalse();
        await Assert.That(await vm.ToggleCollapsedAsync(vm.Groups[0])).IsFalse();
        await Assert.That(vm.Groups.Count).IsEqualTo(2);
    }

    [Test]
    public async Task OnMusic_OnlyMusicCategoriesShow_AndVideosKeepTheirs()
    {
        using Library library = await Library.CreateAsync("Lantern Hours OST", "Downloads");
        FolderViewPageViewModel videos = library.CreateViewModel();
        await videos.SaveCategoryAsync(null, "Anime", [library.Folders[0].Path]);

        FolderViewPageViewModel music = library.CreateViewModel(library: MediaPlaybackType.Music);
        await music.LoadCategoriesAsync();
        await Assert.That(music.IsGrouped).IsFalse();

        await music.SaveCategoryAsync(null, "Soundtracks", [library.Folders[0].Path]);
        await Assert.That(Describe(music)).IsEqualTo("Soundtracks: Lantern Hours OST | Other: Downloads");

        await videos.LoadCategoriesAsync();
        await Assert.That(Describe(videos)).IsEqualTo("Anime: Lantern Hours OST | Other: Downloads");
    }

    [Test]
    public async Task OnMusic_CollapsingOtherFolders_LeavesVideosAlone()
    {
        using Library library = await Library.CreateAsync("Lantern Hours OST", "Downloads");
        FolderViewPageViewModel music = library.CreateViewModel(library: MediaPlaybackType.Music);
        await music.SaveCategoryAsync(null, "Soundtracks", [library.Folders[0].Path]);

        await music.ToggleCollapsedAsync(music.Groups[1]);

        await Assert.That(library.Settings.MusicOtherFoldersCollapsed).IsTrue();
        await Assert.That(library.Settings.VideosOtherFoldersCollapsed).IsFalse();
    }

    /// <summary>Three folders: one half watched, one not started and added last, and one film that is finished.</summary>
    private static async Task<Library> CreateWatchedLibraryAsync()
    {
        Library library = await Library.CreateAsync("Kestrel", "Kestrel Road", "Northline");
        string first = await library.AddVideoAsync(0, "Kestrel - 01.mkv", 1);
        await library.AddVideoAsync(0, "Kestrel - 02.mkv", 2);
        for (int i = 1; i <= 3; i++) await library.AddVideoAsync(1, $"Kestrel Road - 0{i}.mkv", 9);
        string film = await library.AddVideoAsync(2, "Northline.mkv", 5, MediaNameKind.Film);
        await library.Watched.SetWatchedAsync(first, true);
        await library.Watched.SetWatchedAsync(film, true);
        return library;
    }

    private static string DescribeShown(FolderViewPageViewModel vm) => string.Join(", ", vm.ShownItems.Select(item => item.Name));

    [Test]
    public async Task Filter_ShowsOnlyMatchingFolders_AndKeepsThemAll()
    {
        using Library library = await CreateWatchedLibraryAsync();
        FolderViewPageViewModel vm = library.CreateViewModel();
        await vm.LoadCategoriesAsync();
        await Assert.That(ReferenceEquals(vm.ShownItems, vm.Items)).IsTrue();
        vm.FolderCount = 3;

        vm.Filter = FolderFilter.Unwatched;
        await Assert.That(DescribeShown(vm)).IsEqualTo("Kestrel, Kestrel Road");
        await Assert.That(vm.FolderCount).IsEqualTo(2);

        vm.Filter = FolderFilter.InProgress;
        await Assert.That(DescribeShown(vm)).IsEqualTo("Kestrel");
        await Assert.That(vm.Items.Count).IsEqualTo(3);

        vm.Filter = FolderFilter.All;
        await Assert.That(vm.FolderCount).IsEqualTo(3);
        await Assert.That(vm.Items[2].IsFilms).IsTrue();
        await Assert.That(vm.Items[0].IsFilms).IsFalse();
    }

    [Test]
    [Arguments(FolderSortOrder.Name, "Kestrel, Kestrel Road, Northline")]
    [Arguments(FolderSortOrder.DateAdded, "Kestrel Road, Northline, Kestrel")]
    [Arguments(FolderSortOrder.Unwatched, "Kestrel Road, Kestrel, Northline")]
    public async Task SortBy_OrdersTheFoldersAndIsRemembered(FolderSortOrder order, string expected)
    {
        using Library library = await CreateWatchedLibraryAsync();
        library.CreateViewModel().SortBy = order;

        FolderViewPageViewModel vm = library.CreateViewModel();
        await vm.LoadCategoriesAsync();

        await Assert.That(vm.SortBy).IsEqualTo(order);
        await Assert.That(DescribeShown(vm)).IsEqualTo(expected);
    }

    [Test]
    public async Task AwayFromTheRoot_FoldersAreStillCounted()
    {
        using Library library = await CreateWatchedLibraryAsync();
        FolderViewPageViewModel vm = library.CreateViewModel();
        vm.IsCategoryRoot = false;

        vm.Rearrange();

        await Assert.That(vm.Items[0].Stats!.Value.UnwatchedCount).IsEqualTo(1);
        await Assert.That(vm.Items[0].IsFilms).IsFalse();
        await Assert.That(vm.Items[2].IsFilms).IsTrue();

        // "Kestrel" must not take in "Kestrel Road". One of its two is watched, so both choices would change something.
        IReadOnlyList<MediaViewModel> videos = vm.GetVideosIn(vm.Items[0]);
        await Assert.That(videos.Count).IsEqualTo(2);
        await Assert.That(vm.GetWatchedChoices(videos)).IsEqualTo((true, true));
        await Assert.That(vm.GetWatchedChoices(vm.GetVideosIn(vm.Items[2]))).IsEqualTo((false, true));
    }

    [Test]
    public async Task Filter_HidesEmptyCategories_AndSavingOneKeepsWhatIsHidden()
    {
        using Library library = await CreateWatchedLibraryAsync();
        FolderViewPageViewModel vm = library.CreateViewModel();
        await vm.SaveCategoryAsync(null, "Films", [library.Folders[2].Path]);
        await vm.SaveCategoryAsync(null, "Series", [library.Folders[0].Path, library.Folders[1].Path]);

        vm.Filter = FolderFilter.InProgress;
        await Assert.That(Describe(vm)).IsEqualTo("Series: Kestrel");
        await Assert.That(vm.Groups[0].CanMoveUp).IsFalse();
        await Assert.That(vm.CountFolders(vm.Groups[0])).IsEqualTo(2);

        // The dialog lists every folder, so it hands back the hidden one too.
        await vm.SaveCategoryAsync(vm.Groups[0].Id, "Shows", [library.Folders[0].Path, library.Folders[1].Path]);
        await vm.MoveFolderToCategoryAsync(library.Folders[0], vm.Categories[0].Id);
        await Assert.That(Describe(vm)).IsEqualTo("Films: Kestrel");

        vm.Filter = FolderFilter.All;
        await Assert.That(Describe(vm)).IsEqualTo("Films: Kestrel, Northline | Shows: Kestrel Road");
    }

    [Test]
    public async Task Filter_WithNothingLeft_SaysSoRatherThanEmpty()
    {
        using Library library = await Library.CreateAsync("Kestrel");
        FolderViewPageViewModel vm = library.CreateViewModel();
        vm.Filter = FolderFilter.InProgress;
        await Assert.That(vm.HasNoMatches).IsTrue();
        await Assert.That(vm.IsEmpty).IsFalse();

        // Music has no watched state, so the choice made for Videos must not empty it.
        FolderViewPageViewModel music = library.CreateViewModel(library: MediaPlaybackType.Music);
        await music.LoadCategoriesAsync();
        await Assert.That(music.HasNoMatches).IsFalse();
        await Assert.That(DescribeShown(music)).IsEqualTo("Kestrel");
    }

    [Test]
    public async Task NewCategory_ThatTheFilterWouldHide_ShowsEverythingAgain()
    {
        using Library library = await CreateWatchedLibraryAsync();
        FolderViewPageViewModel vm = library.CreateViewModel();
        vm.Filter = FolderFilter.Unwatched;

        await vm.SaveCategoryAsync(null, "Films", [library.Folders[2].Path]);

        await Assert.That(vm.Filter).IsEqualTo(FolderFilter.All);
        await Assert.That(Describe(vm)).IsEqualTo("Films: Northline | Other: Kestrel, Kestrel Road");
    }

    [Test]
    public async Task Rearrange_WaitsWhileFoldersAreHeld_AndCountsAgainAfterwards()
    {
        using Library library = await CreateWatchedLibraryAsync();
        FolderViewPageViewModel vm = library.CreateViewModel();
        vm.SortBy = FolderSortOrder.Unwatched;
        await Assert.That(vm.Items[0].Stats?.UnwatchedCount).IsEqualTo(1);

        vm.IsHeld = true;
        for (int i = 3; i <= 6; i++) await library.AddVideoAsync(0, $"Kestrel - 0{i}.mkv", 20);
        vm.Rearrange();
        await Assert.That(DescribeShown(vm)).IsEqualTo("Kestrel Road, Kestrel, Northline");

        vm.IsHeld = false;
        await Assert.That(DescribeShown(vm)).IsEqualTo("Kestrel, Kestrel Road, Northline");
        await Assert.That(vm.Items[0].Stats?.UnwatchedCount).IsEqualTo(5);
    }

    [Test]
    public async Task Rearrange_FollowsTheLibrary_AndLeavesAnUnchangedPageAlone()
    {
        using Library library = await CreateWatchedLibraryAsync();
        FolderViewPageViewModel vm = library.CreateViewModel();
        vm.SortBy = FolderSortOrder.DateAdded;
        int relistings = 0;
        vm.Relisting += () => relistings++;

        vm.Rearrange();
        await Assert.That(relistings).IsEqualTo(0);

        await library.AddVideoAsync(0, "Kestrel - 03.mkv", 20);
        vm.Rearrange();
        await Assert.That(relistings).IsEqualTo(1);
        await Assert.That(DescribeShown(vm)).IsEqualTo("Kestrel, Kestrel Road, Northline");
    }

    [Test]
    public async Task Genre_ShowsOnlyItsFolders_UntilItIsCleared()
    {
        using Library library = await Library.CreateAsync("Lantern Hours", "Northline", "Films");
        await library.Database.SaveScrapeCacheAsync(new FolderScrapeCacheDto { Path = library.Folders[0].Path, Provider = "anilist", ProviderId = "1" });
        await library.Database.SaveGenresAsync("anilist", "1", [MediaGenre.Comedy]);
        await library.Database.SaveScrapeCacheAsync(new FolderScrapeCacheDto { Path = Path.Combine(library.Folders[2].Path, "Kestrel Road.mkv"), Provider = "tmdb", ProviderId = "movie/3" });
        await library.Database.SaveGenresAsync("tmdb", "movie/3", [MediaGenre.Comedy, MediaGenre.Drama]);
        library.Context.VideosGenre = MediaGenre.Comedy;
        FolderViewPageViewModel vm = library.CreateViewModel();

        await vm.LoadGenresAsync();
        await vm.LoadCategoriesAsync();
        await Assert.That(string.Join(", ", vm.ShownItems.Select(item => item.Name))).IsEqualTo("Lantern Hours, Films");

        vm.ClearGenreCommand.Execute(null);
        await Assert.That(vm.ShownItems.Count).IsEqualTo(3);
        await Assert.That(library.Context.VideosGenre).IsNull();
    }
}
