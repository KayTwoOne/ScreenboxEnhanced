using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Screenbox.Core.Enums;
using Screenbox.Core.Models;

namespace Screenbox.Core.Services;

public sealed partial class DatabaseService
{
    /// <inheritdoc/>
    public async Task<FolderStats> GetFolderStatsAsync(string folderPath)
    {
        if (string.IsNullOrEmpty(folderPath)) return default;

        await EnsureInitializedAsync();
        using var connection = CreateConnection();
        using var cmd = connection.CreateCommand();

        // The trailing separator stops "Attack On Titan" matching "Attack On Titan Abridged"
        // (a true string prefix, unlike same-length lookalikes such as "Dan Da Dan" vs
        // "Dandadan 2nd Season", which never collide as a LIKE prefix regardless of this).
        // The watch_state join is case-insensitive because watch_state.location is stored
        // upper-invariant while media_records.path keeps its original casing.
        cmd.CommandText = """
            SELECT
                COUNT(*),
                COALESCE(SUM(m.duration_ticks), 0),
                SUM(CASE WHEN w.completed = 1 THEN 0 ELSE 1 END)
            FROM media_records m
            LEFT JOIN watch_state w
                ON UPPER(w.location) = UPPER(m.path)
            WHERE UPPER(m.path) LIKE UPPER(@prefix) ESCAPE '\'
                AND (m.media_type <> @video OR NOT EXISTS (
                    SELECT 1 FROM hidden_paths h
                    WHERE substr(m.path || '\', 1, length(h.path) + 1) = h.path || '\' COLLATE NOCASE));
            """;

        string prefix = folderPath.TrimEnd(Path.DirectorySeparatorChar)
            + Path.DirectorySeparatorChar;
        // The % must be appended AFTER EscapeLike; escaping the wildcard itself makes every
        // query silently return nothing.
        cmd.Parameters.AddWithValue("@prefix", EscapeLike(prefix) + "%");

        // Only videos can be hidden, and a music folder may be inside a hidden one.
        cmd.Parameters.AddWithValue("@video", (int)MediaPlaybackType.Video);

        using SqliteDataReader reader = cmd.ExecuteReader();
        if (!reader.Read()) return default;

        int count = reader.GetInt32(0);
        long ticks = reader.GetInt64(1);
        int unwatched = reader.IsDBNull(2) ? 0 : reader.GetInt32(2);
        return new FolderStats(count, new TimeSpan(ticks), unwatched);
    }

    /// <summary>
    /// Escapes LIKE wildcards so a folder name containing % or _ matches literally.
    /// </summary>
    private static string EscapeLike(string value) =>
        value.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_");
}
