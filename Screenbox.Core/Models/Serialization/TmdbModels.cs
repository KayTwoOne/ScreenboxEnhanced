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
