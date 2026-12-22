using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Screenbox.Core.Enums;
using Screenbox.Core.Helpers;
using Screenbox.Core.Models;
using Screenbox.Core.Models.Serialization;

namespace Screenbox.Core.Services;

/// <summary>
/// <see cref="IMetadataProvider"/> backed by TMDB's film and series searches. Requires an API
/// key the user supplies from their own TMDB account - never hardcoded or committed. When the key
/// is null or empty, <see cref="SearchAsync"/> returns an empty result immediately and issues no
/// HTTP request, since a request without a key is destined to fail with 401.
/// </summary>
public sealed partial class TmdbMetadataProvider : ITitleDetailsProvider
{
    private const string Endpoint = "https://api.themoviedb.org/3/";

    /// <summary>Starts a film's id, as TMDB numbers films and series separately and both have a 603.</summary>
    public const string FilmIdPrefix = "movie/";

    private const string PosterBaseUrl = "https://image.tmdb.org/t/p/w500";

    private static readonly TimeSpan DefaultRequestTimeout = TimeSpan.FromSeconds(15);

    private readonly HttpClient _client;
    private readonly string? _apiKey;
    private readonly ILogger<TmdbMetadataProvider> _logger;
    private readonly TimeSpan _requestTimeout;
    private readonly string? _language;

    /// <inheritdoc />
    public string Name => "tmdb";

    public TmdbMetadataProvider(
        HttpClient client,
        string? apiKey,
        ILogger<TmdbMetadataProvider>? logger = null,
        TimeSpan? requestTimeout = null,
        string? language = null)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
        _apiKey = apiKey;
        _logger = logger ?? NullLogger<TmdbMetadataProvider>.Instance;
        _requestTimeout = requestTimeout ?? DefaultRequestTimeout;
        _language = language;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<MetadataMatch>> SearchAsync(string query, CancellationToken ct, int? year = null)
    {
        // A request without a key is destined for a 401 - don't send it.
        if (string.IsNullOrEmpty(_apiKey))
        {
            return Array.Empty<MetadataMatch>();
        }

        Task<IReadOnlyList<MetadataMatch>> series = SearchAsync("search/tv", query, null, ct);
        IReadOnlyList<MetadataMatch> films = await SearchAsync("search/movie", query, year, ct).ConfigureAwait(false);

        // The year in a file name is sometimes another country's, so a search that finds nothing is asked again without it.
        if (films.Count == 0 && year is not null)
        {
            films = await SearchAsync("search/movie", query, null, ct).ConfigureAwait(false);
        }

        // TMDB ranks each list but does not compare them, so they take turns.
        return films.Select((match, rank) => (match, rank))
            .Concat((await series.ConfigureAwait(false)).Select((match, rank) => (match, rank)))
            .OrderBy(entry => entry.rank)
            .Select(entry => entry.match)
            .ToList();
    }

    /// <summary>Asks TMDB whether it accepts the key.</summary>
    public async Task<TmdbKeyState> CheckKeyAsync(CancellationToken ct)
    {
        if (string.IsNullOrEmpty(_apiKey)) return TmdbKeyState.Refused;

        using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(_requestTimeout);
        try
        {
            using HttpResponseMessage response = await _client
                .GetAsync($"{Endpoint}configuration?api_key={Uri.EscapeDataString(_apiKey)}", timeoutCts.Token)
                .ConfigureAwait(false);
            return response.IsSuccessStatusCode ? TmdbKeyState.Works
                : response.StatusCode == HttpStatusCode.Unauthorized ? TmdbKeyState.Refused
                : TmdbKeyState.NoAnswer;
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            // Type only: the message can hold the address, which has the key in it.
            _logger.LogWarning("Could not check the TMDB key ({ExceptionType}).", e.GetType().Name);
            return TmdbKeyState.NoAnswer;
        }
    }

    private async Task<IReadOnlyList<MetadataMatch>> SearchAsync(string path, string query, int? year, CancellationToken ct)
    {
        using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(_requestTimeout);

        try
        {
            // _apiKey ?? string.Empty: a null key must not itself divert control flow here via an
            // exception - the guard above is what must stop the request. Without that guard, this
            // still builds a URL and sends it, so a deleted guard shows up as a real (unwanted)
            // HTTP call rather than an incidentally-empty result from a thrown exception.
            string url = $"{Endpoint}{path}?query={Uri.EscapeDataString(query)}&api_key={Uri.EscapeDataString(_apiKey ?? string.Empty)}";
            if (_language is { Length: > 0 }) url += $"&language={Uri.EscapeDataString(_language)}";
            if (year is not null) url += string.Create(CultureInfo.InvariantCulture, $"&year={year}");

            using HttpResponseMessage response = await _client
                .GetAsync(url, timeoutCts.Token)
                .ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "TMDB search for '{Query}' failed with status code {StatusCode}.",
                    query, (int)response.StatusCode);
                return Array.Empty<MetadataMatch>();
            }

            string responseBody = await response.Content.ReadAsStringAsync(timeoutCts.Token).ConfigureAwait(false);

            TmdbSearchResponse? envelope;
            try
            {
                envelope = JsonSerializer.Deserialize(responseBody, MetadataJsonContext.Default.TmdbSearchResponse);
            }
            catch (JsonException e)
            {
                _logger.LogWarning(e, "TMDB search for '{Query}' returned a malformed response body.", query);
                return Array.Empty<MetadataMatch>();
            }

            List<TmdbResult>? results = envelope?.Results;
            if (results is null || results.Count == 0)
            {
                return Array.Empty<MetadataMatch>();
            }

            List<MetadataMatch> matches = new(results.Count);
            bool isFilm = path == "search/movie";
            foreach (TmdbResult item in results)
            {
                string? title = isFilm ? item.Title : item.Name;
                if (string.IsNullOrWhiteSpace(title))
                {
                    continue;
                }

                matches.Add(new MetadataMatch(
                    (isFilm ? FilmIdPrefix : string.Empty) + item.Id.ToString(CultureInfo.InvariantCulture),
                    title,
                    item.Overview,
                    ParseYear(isFilm ? item.ReleaseDate : item.FirstAirDate),
                    item.PosterPath is { Length: > 0 } poster ? PosterBaseUrl + poster : null,
                    Format: isFilm ? MediaFormat.Film : MediaFormat.TvSeries,
                    OtherTitle: isFilm ? item.OriginalTitle : item.OriginalName,
                    Genres: MediaGenres.FromTmdb(item.GenreIds)));
            }

            return matches;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // The caller cancelled - propagate rather than swallowing it.
            throw;
        }
        catch (OperationCanceledException e)
        {
            // Our own request timeout tripped, not the caller's token - treat as a failed search.
            _logger.LogWarning(e, "TMDB search for '{Query}' timed out.", query);
            return Array.Empty<MetadataMatch>();
        }
        catch (Exception e)
        {
            _logger.LogError(e, "TMDB search for '{Query}' failed unexpectedly.", query);
            return Array.Empty<MetadataMatch>();
        }
    }

    /// <summary>
    /// Parses TMDB's <c>first_air_date</c> or <c>release_date</c> ("YYYY-MM-DD", possibly an empty string) into a
    /// nullable year. Never trusts the field to be a well-formed date - an empty string or a
    /// too-short value both yield null rather than throwing.
    /// </summary>
    private static int? ParseYear(string? date)
    {
        if (string.IsNullOrEmpty(date) || date.Length < 4)
        {
            return null;
        }

        return int.TryParse(
            date.AsSpan(0, 4),
            NumberStyles.Integer,
            CultureInfo.InvariantCulture,
            out int year)
            ? year
            : null;
    }
}
