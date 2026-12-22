using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Screenbox.Core.Models.Serialization;

/// <summary>Response envelope for TMDB's <c>/search/tv</c> and <c>/search/movie</c> endpoints.</summary>
public sealed class TmdbSearchResponse
{
    [JsonPropertyName("results")]
    public List<TmdbResult>? Results { get; set; }
}

/// <summary>A series or a film. Each fills its own title and date fields and leaves the other's null.</summary>
public sealed class TmdbResult
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    /// <summary>A series' title.</summary>
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("original_name")]
    public string? OriginalName { get; set; }

    /// <summary>A film's title.</summary>
    [JsonPropertyName("title")]
    public string? Title { get; set; }

    [JsonPropertyName("original_title")]
    public string? OriginalTitle { get; set; }

    /// <summary>A film's date, with the same traps as <see cref="FirstAirDate"/>.</summary>
    [JsonPropertyName("release_date")]
    public string? ReleaseDate { get; set; }

    [JsonPropertyName("overview")]
    public string? Overview { get; set; }

    /// <summary>
    /// A "YYYY-MM-DD" string that can be an empty string. Never <c>int.Parse</c> this raw - parse
    /// defensively to a nullable year.
    /// </summary>
    [JsonPropertyName("first_air_date")]
    public string? FirstAirDate { get; set; }

    /// <summary>Nullable, and a PATH rather than a URL - prefix with TMDB's image base URL.</summary>
    [JsonPropertyName("poster_path")]
    public string? PosterPath { get; set; }

    [JsonPropertyName("genre_ids")]
    public List<int>? GenreIds { get; set; }
}

/// <summary>A series by id, with its pictures.</summary>
public sealed class TmdbSeries
{
    [JsonPropertyName("overview")]
    public string? Overview { get; set; }

    [JsonPropertyName("first_air_date")]
    public string? FirstAirDate { get; set; }

    [JsonPropertyName("last_air_date")]
    public string? LastAirDate { get; set; }

    /// <summary>When a film came out. A series has the two above instead.</summary>
    [JsonPropertyName("release_date")]
    public string? ReleaseDate { get; set; }

    [JsonPropertyName("backdrop_path")]
    public string? BackdropPath { get; set; }

    [JsonPropertyName("genres")]
    public List<TmdbGenre>? Genres { get; set; }

    [JsonPropertyName("images")]
    public TmdbImages? Images { get; set; }
}

public sealed class TmdbGenre
{
    [JsonPropertyName("id")]
    public int Id { get; set; }
}

public sealed class TmdbImages
{
    [JsonPropertyName("logos")]
    public List<TmdbImage>? Logos { get; set; }

    [JsonPropertyName("backdrops")]
    public List<TmdbImage>? Backdrops { get; set; }
}

public sealed class TmdbImage
{
    [JsonPropertyName("file_path")]
    public string? Path { get; set; }

    /// <summary>The language of the words on it, or null when there are none.</summary>
    [JsonPropertyName("iso_639_1")]
    public string? Language { get; set; }

    [JsonPropertyName("vote_average")]
    public double Score { get; set; }

    [JsonPropertyName("width")]
    public int Width { get; set; }
}

public sealed class TmdbSeason
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("overview")]
    public string? Overview { get; set; }

    [JsonPropertyName("air_date")]
    public string? AirDate { get; set; }

    [JsonPropertyName("poster_path")]
    public string? PosterPath { get; set; }
}

/// <summary>Everyone in a series or a season, with the parts and episodes of each added up.</summary>
public sealed class TmdbCredits
{
    [JsonPropertyName("cast")]
    public List<TmdbCastMember>? Cast { get; set; }
}

public sealed class TmdbCastMember
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("profile_path")]
    public string? ProfilePath { get; set; }

    [JsonPropertyName("roles")]
    public List<TmdbCastRole>? Roles { get; set; }

    /// <summary>The part in a film, which has one here instead of the list above.</summary>
    [JsonPropertyName("character")]
    public string? Character { get; set; }

    [JsonPropertyName("total_episode_count")]
    public int Episodes { get; set; }

    [JsonPropertyName("order")]
    public int Order { get; set; }
}

public sealed class TmdbCastRole
{
    [JsonPropertyName("character")]
    public string? Character { get; set; }
}
