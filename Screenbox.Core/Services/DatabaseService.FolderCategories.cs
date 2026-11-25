using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Screenbox.Core.Models;

namespace Screenbox.Core.Services;

public sealed partial class DatabaseService : IFolderCategoryStore
{
    /// <inheritdoc/>
    public async Task<List<FolderCategoryDto>> ListFolderCategoriesAsync()
    {
        await EnsureInitializedAsync();
        using var connection = CreateConnection();

        var members = new Dictionary<string, List<string>>();
        using (var cmd = connection.CreateCommand())
        {
            cmd.CommandText = "SELECT folder_path, category_id FROM folder_category_members;";
            using SqliteDataReader reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                string categoryId = reader.GetString(1);
                if (!members.TryGetValue(categoryId, out List<string>? paths)) members[categoryId] = paths = [];
                paths.Add(reader.GetString(0));
            }
        }

        var results = new List<FolderCategoryDto>();
        using (var cmd = connection.CreateCommand())
        {
            cmd.CommandText = "SELECT id, name, position, is_collapsed FROM folder_categories ORDER BY position, name;";
            using SqliteDataReader reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                string id = reader.GetString(0);
                results.Add(new FolderCategoryDto(id, reader.GetString(1), reader.GetInt32(2), reader.GetInt32(3) != 0,
                    members.TryGetValue(id, out List<string>? paths) ? paths : []));
            }
        }

        return results;
    }

    /// <inheritdoc/>
    public async Task SaveFolderCategoryAsync(FolderCategoryDto category)
    {
        await EnsureInitializedAsync();
        using var connection = CreateConnection();
        using var transaction = connection.BeginTransaction();

        ExecuteNonQuery(connection, """
            INSERT INTO folder_categories (id, name, position, is_collapsed) VALUES (@id, @name, @position, @collapsed)
            ON CONFLICT(id) DO UPDATE SET name = excluded.name, position = excluded.position, is_collapsed = excluded.is_collapsed;
            """, new SqlParameterDto { Name = "@id", Value = category.Id }, new SqlParameterDto { Name = "@name", Value = category.Name }, new SqlParameterDto { Name = "@position", Value = category.Position }, new SqlParameterDto { Name = "@collapsed", Value = category.IsCollapsed ? 1 : 0 });

        // Folders no longer ticked leave; ticked ones join, leaving whatever category they were in.
        HashSet<string> keep = category.FolderPaths.ToHashSet();
        var current = new List<string>();
        using (var cmd = connection.CreateCommand())
        {
            cmd.CommandText = "SELECT folder_path FROM folder_category_members WHERE category_id = @id;";
            cmd.Parameters.AddWithValue("@id", category.Id);
            using SqliteDataReader reader = cmd.ExecuteReader();
            while (reader.Read()) current.Add(reader.GetString(0));
        }

        foreach (string path in current.Where(path => !keep.Contains(path)))
        {
            ExecuteNonQuery(connection, "DELETE FROM folder_category_members WHERE folder_path = @path;", new SqlParameterDto { Name = "@path", Value = path });
        }

        foreach (string path in keep)
        {
            ExecuteNonQuery(connection, "INSERT OR REPLACE INTO folder_category_members (folder_path, category_id) VALUES (@path, @id);",
                new SqlParameterDto { Name = "@path", Value = path }, new SqlParameterDto { Name = "@id", Value = category.Id });
        }

        transaction.Commit();
    }

    /// <inheritdoc/>
    public async Task SetFolderCategoryAsync(string folderPath, string? categoryId)
    {
        await EnsureInitializedAsync();
        using var connection = CreateConnection();
        if (categoryId is null)
        {
            ExecuteNonQuery(connection, "DELETE FROM folder_category_members WHERE folder_path = @path;", new SqlParameterDto { Name = "@path", Value = folderPath });
        }
        else
        {
            ExecuteNonQuery(connection, "INSERT OR REPLACE INTO folder_category_members (folder_path, category_id) VALUES (@path, @id);",
                new SqlParameterDto { Name = "@path", Value = folderPath }, new SqlParameterDto { Name = "@id", Value = categoryId });
        }
    }

    /// <inheritdoc/>
    public async Task DeleteFolderCategoryAsync(string id)
    {
        await EnsureInitializedAsync();
        using var connection = CreateConnection();
        using var transaction = connection.BeginTransaction();
        ExecuteNonQuery(connection, "DELETE FROM folder_category_members WHERE category_id = @id;", new SqlParameterDto { Name = "@id", Value = id });
        ExecuteNonQuery(connection, "DELETE FROM folder_categories WHERE id = @id;", new SqlParameterDto { Name = "@id", Value = id });
        transaction.Commit();
    }

    /// <inheritdoc/>
    public async Task SetFolderCategoryOrderAsync(IReadOnlyList<string> idsInOrder)
    {
        await EnsureInitializedAsync();
        using var connection = CreateConnection();
        using var transaction = connection.BeginTransaction();
        for (int i = 0; i < idsInOrder.Count; i++)
        {
            ExecuteNonQuery(connection, "UPDATE folder_categories SET position = @position WHERE id = @id;", new SqlParameterDto { Name = "@position", Value = i }, new SqlParameterDto { Name = "@id", Value = idsInOrder[i] });
        }

        transaction.Commit();
    }

    /// <inheritdoc/>
    public async Task SetFolderCategoryCollapsedAsync(string id, bool isCollapsed)
    {
        await EnsureInitializedAsync();
        using var connection = CreateConnection();
        ExecuteNonQuery(connection, "UPDATE folder_categories SET is_collapsed = @collapsed WHERE id = @id;", new SqlParameterDto { Name = "@collapsed", Value = isCollapsed ? 1 : 0 }, new SqlParameterDto { Name = "@id", Value = id });
    }
}
