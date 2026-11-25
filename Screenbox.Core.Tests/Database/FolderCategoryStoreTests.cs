using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Screenbox.Core.Models;
using Screenbox.Core.Services;
using Screenbox.Core.Tests.Helpers;

namespace Screenbox.Core.Tests.Database;

public sealed class FolderCategoryStoreTests
{
    private const string Anime = @"D:\Media\Lantern Hours";
    private const string Film = @"D:\Media\Northline";
    private const string Clips = @"D:\Media\Clips";

    private static async Task<DatabaseService> OpenAsync(TestDirectoryFixture fixture)
    {
        var db = new DatabaseService(NullLogger<DatabaseService>.Instance) { DbFolderPath = fixture.DirectoryPath };
        await db.InitializeAsync();
        return db;
    }

    [Test]
    public async Task SaveThenList_ReturnsCategoriesInPositionOrderWithMembers()
    {
        using var fixture = new TestDirectoryFixture();
        DatabaseService db = await OpenAsync(fixture);

        await db.SaveFolderCategoryAsync(new FolderCategoryDto("b", "Films", 1, false, [Film]));
        await db.SaveFolderCategoryAsync(new FolderCategoryDto("a", "Anime", 0, true, [Anime, Clips]));

        List<FolderCategoryDto> list = await db.ListFolderCategoriesAsync();
        await Assert.That(string.Join(",", list.Select(c => c.Name))).IsEqualTo("Anime,Films");
        await Assert.That(list[0].IsCollapsed).IsTrue();
        await Assert.That(list[0].FolderPaths).IsEquivalentTo(new[] { Anime, Clips });
        await Assert.That(list[1].FolderPaths).IsEquivalentTo(new[] { Film });
    }

    [Test]
    public async Task Save_MovesAFolderOutOfItsOldCategory()
    {
        using var fixture = new TestDirectoryFixture();
        DatabaseService db = await OpenAsync(fixture);
        await db.SaveFolderCategoryAsync(new FolderCategoryDto("a", "Anime", 0, false, [Anime, Clips]));

        await db.SaveFolderCategoryAsync(new FolderCategoryDto("b", "Shows", 1, false, [Clips]));

        List<FolderCategoryDto> list = await db.ListFolderCategoriesAsync();
        await Assert.That(list[0].FolderPaths).IsEquivalentTo(new[] { Anime });
        await Assert.That(list[1].FolderPaths).IsEquivalentTo(new[] { Clips });
    }

    [Test]
    public async Task Save_DropsMembersNoLongerListed()
    {
        using var fixture = new TestDirectoryFixture();
        DatabaseService db = await OpenAsync(fixture);
        await db.SaveFolderCategoryAsync(new FolderCategoryDto("a", "Anime", 0, false, [Anime, Clips]));

        await db.SaveFolderCategoryAsync(new FolderCategoryDto("a", "Anime", 0, false, [Anime]));

        List<FolderCategoryDto> list = await db.ListFolderCategoriesAsync();
        await Assert.That(list[0].FolderPaths).IsEquivalentTo(new[] { Anime });
    }

    [Test]
    public async Task SetFolderCategory_Null_TakesTheFolderOut()
    {
        using var fixture = new TestDirectoryFixture();
        DatabaseService db = await OpenAsync(fixture);
        await db.SaveFolderCategoryAsync(new FolderCategoryDto("a", "Anime", 0, false, [Anime]));
        await db.SaveFolderCategoryAsync(new FolderCategoryDto("b", "Films", 1, false, []));

        await db.SetFolderCategoryAsync(Clips, "b");
        await db.SetFolderCategoryAsync(Anime, null);

        List<FolderCategoryDto> list = await db.ListFolderCategoriesAsync();
        await Assert.That(list[0].FolderPaths).IsEmpty();
        await Assert.That(list[1].FolderPaths).IsEquivalentTo(new[] { Clips });
    }

    [Test]
    public async Task Delete_RemovesTheCategoryAndItsMembersOnly()
    {
        using var fixture = new TestDirectoryFixture();
        DatabaseService db = await OpenAsync(fixture);
        await db.SaveFolderCategoryAsync(new FolderCategoryDto("a", "Anime", 0, false, [Anime]));
        await db.SaveFolderCategoryAsync(new FolderCategoryDto("b", "Films", 1, false, [Film]));

        await db.DeleteFolderCategoryAsync("a");

        List<FolderCategoryDto> list = await db.ListFolderCategoriesAsync();
        await Assert.That(list).HasSingleItem();
        await Assert.That(list[0].FolderPaths).IsEquivalentTo(new[] { Film });

        // The deleted category's folder is free to join another one.
        await db.SetFolderCategoryAsync(Anime, "b");
        await Assert.That((await db.ListFolderCategoriesAsync())[0].FolderPaths.Count).IsEqualTo(2);
    }

    [Test]
    public async Task SetOrder_And_SetCollapsed_AreKeptAfterReopening()
    {
        using var fixture = new TestDirectoryFixture();
        DatabaseService db = await OpenAsync(fixture);
        await db.SaveFolderCategoryAsync(new FolderCategoryDto("a", "Anime", 0, false, [Anime]));
        await db.SaveFolderCategoryAsync(new FolderCategoryDto("b", "Films", 1, false, [Film]));

        await db.SetFolderCategoryOrderAsync(["b", "a"]);
        await db.SetFolderCategoryCollapsedAsync("a", true);

        DatabaseService reopened = await OpenAsync(fixture);
        List<FolderCategoryDto> list = await reopened.ListFolderCategoriesAsync();
        await Assert.That(string.Join(",", list.Select(c => c.Id))).IsEqualTo("b,a");
        await Assert.That(list[1].IsCollapsed).IsTrue();
        await Assert.That(list[0].IsCollapsed).IsFalse();
    }

    [Test]
    public async Task ExistingDatabase_GainsTablesAndKeepsFolderMetadata()
    {
        using var fixture = new TestDirectoryFixture();
        DatabaseService first = await OpenAsync(fixture);
        await first.SetFolderCustomTitleAsync(Anime, "My title");

        // As if the database came from a build before categories: their tables are missing.
        string dbPath = Path.Combine(fixture.DirectoryPath, "screenbox.db");
        using (var connection = new SqliteConnection($"Data Source={dbPath};Pooling=False"))
        {
            connection.Open();
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "DROP TABLE folder_categories; DROP TABLE folder_category_members;";
            cmd.ExecuteNonQuery();
        }

        DatabaseService upgraded = await OpenAsync(fixture);
        await upgraded.SaveFolderCategoryAsync(new FolderCategoryDto("a", "Anime", 0, false, [Anime]));

        await Assert.That((await upgraded.LoadFolderMetadataAsync(Anime))?.CustomTitle).IsEqualTo("My title");
        await Assert.That((await upgraded.ListFolderCategoriesAsync())).HasSingleItem();
    }

    [Test]
    public async Task UnknownColumn_RebuildKeepsCategoryRows()
    {
        using var fixture = new TestDirectoryFixture();
        DatabaseService first = await OpenAsync(fixture);
        await first.SaveFolderCategoryAsync(new FolderCategoryDto("a", "Anime", 3, true, [Anime]));

        // A column this build does not know forces the copy-across rebuild rather than ALTER TABLE.
        string dbPath = Path.Combine(fixture.DirectoryPath, "screenbox.db");
        using (var connection = new SqliteConnection($"Data Source={dbPath};Pooling=False"))
        {
            connection.Open();
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "ALTER TABLE folder_categories ADD COLUMN extra TEXT; ALTER TABLE folder_category_members ADD COLUMN extra TEXT;";
            cmd.ExecuteNonQuery();
        }

        DatabaseService reopened = await OpenAsync(fixture);
        List<FolderCategoryDto> list = await reopened.ListFolderCategoriesAsync();
        await Assert.That(list).HasSingleItem();
        await Assert.That(list[0].Name).IsEqualTo("Anime");
        await Assert.That(list[0].Position).IsEqualTo(3);
        await Assert.That(list[0].IsCollapsed).IsTrue();
        await Assert.That(list[0].FolderPaths).IsEquivalentTo(new[] { Anime });
    }
}
