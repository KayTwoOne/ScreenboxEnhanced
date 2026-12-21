using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Screenbox.Core.Models;

namespace Screenbox.Core.Services;

public sealed partial class DatabaseService : IHiddenPathsStore
{
    /// <inheritdoc/>
    public async Task<List<string>> ListHiddenPathsAsync()
    {
        await EnsureInitializedAsync();
        using var connection = CreateConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT path FROM hidden_paths;";
        var paths = new List<string>();
        using SqliteDataReader reader = cmd.ExecuteReader();
        while (reader.Read()) paths.Add(reader.GetString(0));
        return paths;
    }

    /// <inheritdoc/>
    public async Task SetPathHiddenAsync(string path, bool isHidden)
    {
        await EnsureInitializedAsync();
        using var connection = CreateConnection();
        ExecuteNonQuery(connection,
            isHidden ? "INSERT OR IGNORE INTO hidden_paths (path) VALUES (@path);" : "DELETE FROM hidden_paths WHERE path = @path;",
            new SqlParameterDto { Name = "@path", Value = HiddenPaths.Trim(path) });
    }
}
