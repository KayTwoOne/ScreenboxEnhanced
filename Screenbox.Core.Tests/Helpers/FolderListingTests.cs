#nullable enable

using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Screenbox.Core.Helpers;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using Windows.Storage;

namespace Screenbox.Core.Tests.Helpers;

public class FolderListingTests
{
    [Test]
    public async Task AnotherFoldersItems_AreAskedForAgain()
    {
        using var fixture = new TestDirectoryFixture();
        StorageFile own = await CreateAsync(fixture, "Kestrel Road");
        StorageFile other = await CreateAsync(fixture, "Northline");
        string folder = Path.GetDirectoryName(own.Path)!;
        int asked = 0;

        IReadOnlyList<StorageFile> files = await FolderListing.ListAsync(folder,
            () => Task.FromResult<IReadOnlyList<StorageFile>>([asked++ == 0 ? other : own]));

        await Assert.That(files[0].Path).IsEqualTo(own.Path);
        await Assert.That(asked).IsEqualTo(2);
    }

    [Test]
    public async Task AnAnswerThatStaysTheSame_IsKept()
    {
        using var fixture = new TestDirectoryFixture();
        StorageFile file = await CreateAsync(fixture, "Northline");

        IReadOnlyList<StorageFile> files = await FolderListing.ListAsync(@"D:\NORTHL~1",
            () => Task.FromResult<IReadOnlyList<StorageFile>>([file]));

        await Assert.That(files.Count).IsEqualTo(1);
    }

    [Test]
    [Arguments(@"D:\", @"D:\film.mkv", true)]
    [Arguments(@"D:\Videos", @"d:\videos\film.mkv", true)]
    [Arguments(@"D:\Videos", @"D:\Videos 2\film.mkv", false)]
    [Arguments("", @"D:\Videos\film.mkv", true)]
    public async Task IsIn_ComparesTheFolder(string folder, string item, bool expected) =>
        await Assert.That(FolderListing.IsIn(folder, item)).IsEqualTo(expected);

    private static async Task<StorageFile> CreateAsync(TestDirectoryFixture fixture, string folder)
    {
        string path = Path.Combine(Directory.CreateDirectory(Path.Combine(fixture.DirectoryPath, folder)).FullName, "poster.jpg");
        await File.WriteAllTextAsync(path, "x");
        return await StorageFile.GetFileFromPathAsync(path);
    }
}
