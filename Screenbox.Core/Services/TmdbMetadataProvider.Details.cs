using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Screenbox.Core.Enums;
using Screenbox.Core.Helpers;
using Screenbox.Core.Models;
using Screenbox.Core.Models.Serialization;

namespace Screenbox.Core.Services;

public sealed partial class TmdbMetadataProvider
{
    /// <summary>Separates a show's id from a season's number, as TMDB's seasons are found by number: "154/season/2".</summary>
    public const string SeasonIdPart = "/season/";

    /// <summary>Wide enough to fill the artwork's place on Home without being enlarged.</summary>
    private const int SharpArtWidth = 1920;

    // Enough for each season of a long show to have its own.
    private const int MaxArt = 10;

    private const string ImageBaseUrl = "https://image.tmdb.org/t/p/";

    /// <summary>Whether an id is a film's.</summary>
    public static bool IsFilmId(string id) => id.StartsWith(FilmIdPrefix, StringComparison.Ordinal);

    /// <summary>The show's own id, whether or not the id names a season.</summary>
    public static string GetShowId(string id) => id.Split(SeasonIdPart)[0];

    /// <inheritdoc/>
    public async Task<MetadataMatch?> FindSeasonAsync(string id, int season, CancellationToken ct)
    {
        if (GetSeriesNumber(id) is not { } show) return null;
        (TmdbSeason? found, _) = await GetAsync(string.Create(CultureInfo.InvariantCulture, $"tv/{show}/season/{season}"), string.Empty,
            MetadataJsonContext.Default.TmdbSeason, ct).ConfigureAwait(false);
        return found is null ? null : new MetadataMatch(
            string.Create(CultureInfo.InvariantCulture, $"{show}{SeasonIdPart}{season}"),
            found.Name ?? string.Empty,
            found.Overview,
            ParseYear(found.AirDate),
            found.PosterPath is { Length: > 0 } poster ? PosterBaseUrl + poster : null,
            Format: MediaFormat.TvSeries);
    }

    /// <inheritdoc/>
    public async Task<TitleDetails?> GetTitleAsync(string id, CancellationToken ct, string? name = null)
    {
        // A film answers with the same summary, genres and pictures.
        bool isFilm = IsFilmId(id);
        if (GetSeriesNumber(isFilm ? id[FilmIdPrefix.Length..] : id) is not { } number) return null;
        (TmdbSeries? series, _) = await GetAsync(string.Create(CultureInfo.InvariantCulture, $"{(isFilm ? "movie" : "tv")}/{number}"),
            "&append_to_response=images&include_image_language=en,null", MetadataJsonContext.Default.TmdbSeries, ct).ConfigureAwait(false);
        if (series is null) return null;

        // The app cannot draw TMDB's few vector logos this way. A picture without a language has no words on it.
        string? logo = series.Images?.Logos?
            .Where(image => image.Language == "en" && image.Path?.EndsWith(".png", StringComparison.OrdinalIgnoreCase) == true)
            .MaxBy(image => image.Score)?.Path;
        List<string> art = (series.Images?.Backdrops ?? [])
            .Where(image => image.Path is { Length: > 0 } && string.IsNullOrEmpty(image.Language) && image.Width >= 1280)
            .OrderByDescending(image => image.Width >= SharpArtWidth).ThenByDescending(image => image.Score)
            .Select(image => image.Path!).Take(MaxArt).ToList();
        if (art.Count == 0 && series.BackdropPath is { Length: > 0 } main) art.Add(main);
        return new TitleDetails(series.Overview, ParseYear(isFilm ? series.ReleaseDate : series.FirstAirDate), ParseYear(series.LastAirDate),
            MediaGenres.FromTmdb(series.Genres?.Select(genre => genre.Id)),
            // The next sizes down, 500 px wide and 720 px tall, are too small for a page on a large or a sharp screen.
            logo is null ? null : ImageBaseUrl + "original" + logo,
            art.Select(path => ImageBaseUrl + "original" + path).ToList(),
            isFilm);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<CastCredit>?> GetCastAsync(string id, int? season, CancellationToken ct)
    {
        bool isFilm = IsFilmId(id);
        if (GetSeriesNumber(isFilm ? id[FilmIdPrefix.Length..] : id) is not { } show) return [];
        string path = isFilm ? string.Create(CultureInfo.InvariantCulture, $"movie/{show}/credits")
            : season is null ? string.Create(CultureInfo.InvariantCulture, $"tv/{show}/aggregate_credits")
            : string.Create(CultureInfo.InvariantCulture, $"tv/{show}/season/{season}/aggregate_credits");
        (TmdbCredits? credits, bool isMissing) = await GetAsync(path, string.Empty, MetadataJsonContext.Default.TmdbCredits, ct).ConfigureAwait(false);
        if (credits is null) return isMissing ? [] : null;

        // TMDB does not say who the guests are. Someone in fewer than half as many episodes as the most frequent face is one.
        List<TmdbCastMember> cast = (credits.Cast ?? []).Where(member => member.Name is { Length: > 0 }).ToList();
        int most = cast.Count > 0 ? cast.Max(member => member.Episodes) : 0;
        return cast
            .Select(member => (Member: member, IsGuest: member.Episodes * 2 < most))
            .OrderBy(entry => entry.IsGuest).ThenBy(entry => entry.Member.Order)
            .Select(entry => new CastCredit(
                entry.Member.Id,
                entry.IsGuest ? CastRole.Guest : CastRole.Main,
                VoiceLanguage.None,
                entry.Member.Name!,
                string.Join(", ", (entry.Member.Roles ?? []).Select(role => role.Character).Append(entry.Member.Character).Select(TrimVoice)
                    .Where(name => name.Length > 0).Distinct()) is { Length: > 0 } parts ? parts : null,
                entry.Member.ProfilePath is { Length: > 0 } photo ? ImageBaseUrl + "w185" + photo : null,
                Episodes: entry.Member.Episodes))
            .ToList();
    }

    /// <summary>A part without TMDB's "(voice)", which every part of an animated film ends in.</summary>
    private static string TrimVoice(string? part)
    {
        const string suffix = "(voice)";
        string name = part?.Trim() ?? string.Empty;
        return name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase) ? name[..^suffix.Length].TrimEnd() : name;
    }

    private static int? GetSeriesNumber(string id) =>
        int.TryParse(GetShowId(id), NumberStyles.None, CultureInfo.InvariantCulture, out int number) ? number : null;

    /// <summary>Asks for one thing by its address. Missing means TMDB has no such thing, rather than no answer.</summary>
    private async Task<(T? Value, bool IsMissing)> GetAsync<T>(string path, string extra, JsonTypeInfo<T> type, CancellationToken ct) where T : class
    {
        if (string.IsNullOrEmpty(_apiKey)) return default;
        using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(_requestTimeout);
        try
        {
            string url = $"{Endpoint}{path}?api_key={Uri.EscapeDataString(_apiKey)}{extra}";
            if (_language is { Length: > 0 }) url += $"&language={Uri.EscapeDataString(_language)}";
            using HttpResponseMessage response = await _client.GetAsync(url, timeoutCts.Token).ConfigureAwait(false);
            if (response.IsSuccessStatusCode)
            {
                return (JsonSerializer.Deserialize(await response.Content.ReadAsStringAsync(timeoutCts.Token).ConfigureAwait(false), type), false);
            }

            _logger.LogWarning("TMDB lookup of {Path} failed with status code {StatusCode}.", path, (int)response.StatusCode);
            return (null, response.StatusCode == HttpStatusCode.NotFound);
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            // Type only: the message can hold the address, which has the key in it.
            _logger.LogWarning("TMDB lookup of {Path} failed ({ExceptionType}).", path, e.GetType().Name);
            return default;
        }
    }
}
