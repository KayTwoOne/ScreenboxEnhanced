using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Screenbox.Core.Models;

namespace Screenbox.Core.Services;

public sealed partial class DatabaseService : IShowTrackDefaultsStore
{
    // subtitle_state: no default, a track, or subtitles off.
    private const int SubtitleStateNone = 0;
    private const int SubtitleStateTrack = 1;
    private const int SubtitleStateOff = 2;

    /// <inheritdoc/>
    public async Task<List<ShowTrackDefaultsDto>> ListShowTrackDefaultsAsync()
    {
        await EnsureInitializedAsync();
        using var connection = CreateConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT show_path, show_name, has_audio, audio_label, audio_language, audio_tag,
                   subtitle_state, subtitle_label, subtitle_language, subtitle_tag
            FROM show_track_defaults;
            """;
        var results = new List<ShowTrackDefaultsDto>();
        using SqliteDataReader reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            TrackPreference? audio = reader.GetInt32(2) != 0
                ? new TrackPreference(reader.GetString(3), reader.GetString(4), reader.GetString(5))
                : null;
            TrackPreference? subtitle = reader.GetInt32(6) switch
            {
                SubtitleStateTrack => new TrackPreference(reader.GetString(7), reader.GetString(8), reader.GetString(9)),
                SubtitleStateOff => new TrackPreference(string.Empty, string.Empty, string.Empty, IsOff: true),
                _ => null
            };
            results.Add(new ShowTrackDefaultsDto(reader.GetString(0), reader.GetString(1), audio, subtitle));
        }

        return results;
    }

    /// <inheritdoc/>
    public async Task SaveShowTrackDefaultsAsync(ShowTrackDefaultsDto defaults)
    {
        await EnsureInitializedAsync();
        using var connection = CreateConnection();
        if (defaults.Audio is null && defaults.Subtitle is null)
        {
            ExecuteNonQuery(connection, "DELETE FROM show_track_defaults WHERE show_path = @path;",
                new SqlParameterDto { Name = "@path", Value = defaults.ShowPath });
            return;
        }

        TrackPreference? subtitle = defaults.Subtitle;
        int subtitleState = subtitle is null ? SubtitleStateNone : subtitle.IsOff ? SubtitleStateOff : SubtitleStateTrack;
        ExecuteNonQuery(connection, """
            INSERT OR REPLACE INTO show_track_defaults
                (show_path, show_name, has_audio, audio_label, audio_language, audio_tag,
                 subtitle_state, subtitle_label, subtitle_language, subtitle_tag)
            VALUES (@path, @name, @hasAudio, @audioLabel, @audioLanguage, @audioTag,
                    @subtitleState, @subtitleLabel, @subtitleLanguage, @subtitleTag);
            """,
            new SqlParameterDto { Name = "@path", Value = defaults.ShowPath },
            new SqlParameterDto { Name = "@name", Value = defaults.ShowName },
            new SqlParameterDto { Name = "@hasAudio", Value = defaults.Audio is null ? 0 : 1 },
            new SqlParameterDto { Name = "@audioLabel", Value = defaults.Audio?.Label ?? string.Empty },
            new SqlParameterDto { Name = "@audioLanguage", Value = defaults.Audio?.Language ?? string.Empty },
            new SqlParameterDto { Name = "@audioTag", Value = defaults.Audio?.LanguageTag ?? string.Empty },
            new SqlParameterDto { Name = "@subtitleState", Value = subtitleState },
            new SqlParameterDto { Name = "@subtitleLabel", Value = subtitle?.Label ?? string.Empty },
            new SqlParameterDto { Name = "@subtitleLanguage", Value = subtitle?.Language ?? string.Empty },
            new SqlParameterDto { Name = "@subtitleTag", Value = subtitle?.LanguageTag ?? string.Empty });
    }
}
