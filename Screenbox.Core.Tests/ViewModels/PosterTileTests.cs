using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Screenbox.Core.Contexts;
using Screenbox.Core.Factories;
using Screenbox.Core.Services;
using Screenbox.Core.Tests.Helpers;
using Screenbox.Core.ViewModels;
using Windows.Storage;

namespace Screenbox.Core.Tests.ViewModels;

/// <summary>Covers which pages show portrait posters.</summary>
public sealed class PosterTileTests
{
    [Test]
    [Arguments(5, 5, true)]
    [Arguments(40, 43, true)]
    [Arguments(3, 4, true)]
    [Arguments(1, 13, false)]
    [Arguments(1, 2, false)]
    [Arguments(0, 6, false)]
    public async Task SuitsPosters_WhenMostAreTitles(int titles, int total, bool expected)
    {
        await Assert.That(FolderViewPageViewModel.SuitsPosters(titles, total)).IsEqualTo(expected);
    }

    [Test]
    [Arguments(1000, 1500, false)]
    [Arguments(500, 707, false)]
    [Arguments(225, 281, false)]
    [Arguments(1000, 1000, true)]
    [Arguments(1920, 1080, true)]
    public async Task IsTooWideForPoster_KeepsSquareAndWidePicturesWhole(int width, int height, bool expected)
    {
        await Assert.That(StorageItemViewModel.IsTooWideForPoster(width, height)).IsEqualTo(expected);
    }

    private static async IAsyncEnumerable<IReadOnlyList<IStorageItem>> ReadAsync(IStorageItem[] items)
    {
        await Task.CompletedTask;
        yield return items;
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task FolderOfFolders_FollowsTheSetting(bool prefersPosters)
    {
        using TestDirectoryFixture fixture = new();
        Directory.CreateDirectory(Path.Combine(fixture.DirectoryPath, "Lantern Hours"));
        StorageFolder root = await StorageFolder.GetFolderFromPathAsync(fixture.DirectoryPath);
        StorageFolder inside = await root.GetFolderAsync("Lantern Hours");
        DispatcherQueueTestHelper.EnsureDispatcherQueue();
        IFilesService files = FolderLoadFailureTests.FakeFilesService.Create(() => ReadAsync([inside]));
        StorageItemViewModelFactory factory = new(files, null!, null!, NullLogger<StorageItemViewModel>.Instance, null!, null!, null!);
        FolderViewPageViewModel vm = new(files, null!, factory, null!, null!, null!, null!, null!, new LibrarySettingsContext(new MemorySettingsStorage()),
            new LibraryContext(), NullLogger<FolderViewPageViewModel>.Instance) { PrefersPosters = prefersPosters };
        SynchronizationContext.SetSynchronizationContext(null);

        await vm.OnNavigatedTo(new[] { root });

        await Assert.That(vm.ShowsPosters).IsEqualTo(prefersPosters);
        await Assert.That(vm.Items.Single().IsPosterTile).IsEqualTo(prefersPosters);
    }
}
