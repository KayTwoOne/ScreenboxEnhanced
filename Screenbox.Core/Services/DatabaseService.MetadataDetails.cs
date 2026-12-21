using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Screenbox.Core.Enums;

namespace Screenbox.Core.Services;

public sealed partial class DatabaseService
{
    /// <inheritdoc/>
    public async Task SaveGenresAsync(string provider, string providerId, IReadOnlyList<MediaGenre> genres)
    {
        await EnsureInitializedAsync();
        using var connection = CreateConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            INSERT OR REPLACE INTO metadata_details (provider, provider_id, genres)
            VALUES (@provider, @providerId, @genres);
            """;
        cmd.Parameters.AddWithValue("@provider", provider);
        cmd.Parameters.AddWithValue("@providerId", providerId);
        cmd.Parameters.AddWithValue("@genres", string.Join(',', genres));
        cmd.ExecuteNonQuery();
    }

    /// <inheritdoc/>
    public async Task<bool> HasGenresAsync(string provider, string providerId)
    {
        await EnsureInitializedAsync();
        using var connection = CreateConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT 1 FROM metadata_details WHERE provider = @provider AND provider_id = @providerId;";
        cmd.Parameters.AddWithValue("@provider", provider);
        cmd.Parameters.AddWithValue("@providerId", providerId);
        return cmd.ExecuteScalar() is not null;
    }

    /// <inheritdoc/>
    public async Task<Dictionary<string, IReadOnlyList<MediaGenre>>> ListGenresAsync()
    {
        await EnsureInitializedAsync();
        using var connection = CreateConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT match.path, details.genres
            FROM folder_scrape_cache AS match
            JOIN metadata_details AS details
                ON details.provider = match.provider AND details.provider_id = match.provider_id;
            """;

        var genres = new Dictionary<string, IReadOnlyList<MediaGenre>>(StringComparer.OrdinalIgnoreCase);
        using SqliteDataReader reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            // A name this version does not know, left by a newer one, is skipped.
            genres[reader.GetString(0)] = reader.GetString(1).Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Where(name => Enum.TryParse<MediaGenre>(name, out _))
                .Select(name => Enum.Parse<MediaGenre>(name))
                .ToList();
        }

        return genres;
    }
}
