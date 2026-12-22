using System;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Screenbox.Core.Models;

namespace Screenbox.Core.Services;

public sealed partial class DatabaseService : ITitleDetailsStore
{
    // TMDB lets its data be kept for six months at most.
    private static readonly TimeSpan TitleDetailsLifetime = TimeSpan.FromDays(180);

    /// <inheritdoc/>
    public async Task<(string Json, DateTimeOffset Fetched)?> LoadTitleDetailsAsync(string key)
    {
        await EnsureInitializedAsync();
        using var connection = CreateConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT json, fetched FROM title_details WHERE key = @key AND fetched >= @oldest;";
        cmd.Parameters.AddWithValue("@key", key);
        cmd.Parameters.AddWithValue("@oldest", (DateTimeOffset.UtcNow - TitleDetailsLifetime).UtcTicks);
        using SqliteDataReader reader = cmd.ExecuteReader();
        return reader.Read() ? (reader.GetString(0), new DateTimeOffset(reader.GetInt64(1), TimeSpan.Zero)) : null;
    }

    /// <inheritdoc/>
    public async Task SaveTitleDetailsAsync(string key, string json, DateTimeOffset fetched)
    {
        await EnsureInitializedAsync();
        using var connection = CreateConnection();
        ExecuteNonQuery(connection, "INSERT OR REPLACE INTO title_details (key, json, fetched) VALUES (@key, @json, @fetched);",
            new SqlParameterDto { Name = "@key", Value = key },
            new SqlParameterDto { Name = "@json", Value = json },
            new SqlParameterDto { Name = "@fetched", Value = fetched.UtcTicks });
    }

    private static void DeleteOldTitleDetails(SqliteConnection connection) =>
        ExecuteNonQuery(connection, "DELETE FROM title_details WHERE fetched < @oldest;",
            new SqlParameterDto { Name = "@oldest", Value = (DateTimeOffset.UtcNow - TitleDetailsLifetime).UtcTicks });
}
