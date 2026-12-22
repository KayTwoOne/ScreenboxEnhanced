using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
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
/// <see cref="IMetadataProvider"/> backed by AniList's public GraphQL endpoint. No API key is
/// required and rates are unauthenticated. AniList reports a failed query as HTTP 200 with a
/// populated "errors" array rather than a non-2xx status, so success is determined from the
/// response body, never from the status line alone.
/// </summary>
public sealed partial class AniListMetadataProvider : ITitleDetailsProvider
{
    private const string Endpoint = "https://graphql.anilist.co";

    private static readonly TimeSpan DefaultRequestTimeout = TimeSpan.FromSeconds(15);

    private const string SearchQuery =
        """
        query ($q: String) {
          Page(perPage: 5) {
            media(search: $q, type: ANIME) {
              id
              title { romaji english }
              description
              startDate { year }
              coverImage { extraLarge large }
              format
              episodes
              genres
            }
          }
        }
        """;

    // [GeneratedRegex] rather than RegexOptions.Compiled: this project sets IsAotCompatible,
    // and Compiled silently falls back to the interpreter under NativeAOT.
    [GeneratedRegex("<[^>]*>", RegexOptions.CultureInvariant)]
    private static partial Regex HtmlTagRegex();

    private readonly HttpClient _client;
    private readonly ILogger<AniListMetadataProvider> _logger;
    private readonly TimeSpan _requestTimeout;

    /// <inheritdoc />
    public string Name => "anilist";

    public AniListMetadataProvider(
        HttpClient client,
        ILogger<AniListMetadataProvider>? logger = null,
        TimeSpan? requestTimeout = null)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
        _logger = logger ?? NullLogger<AniListMetadataProvider>.Instance;
        _requestTimeout = requestTimeout ?? DefaultRequestTimeout;
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<MetadataMatch>> SearchAsync(string query, CancellationToken ct, int? year = null) =>
        QueryAsync(SearchQuery, query, ct);

    /// <summary>
    /// Finds an entry's cover by its AniList id, for a show whose poster has no web address of its own: one scraped
    /// before addresses were kept, or one the user chose from a file. Null when the id is unknown or the request fails.
    /// </summary>
    public async Task<string?> GetPosterUrlAsync(string id, CancellationToken ct) =>
        (await FindByIdAsync(id, ct).ConfigureAwait(false))?.PosterUrl;

    /// <summary>Finds an entry's titles, cover and genres by its AniList id. Null when the id is unknown or the request fails.</summary>
    public async Task<MetadataMatch?> FindByIdAsync(string id, CancellationToken ct)
    {
        if (!int.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out int number)) return null;

        // The id is a number from the app's own cache, so it goes into the query text and the search's models are reused.
        string byId = $$"""query { Page(perPage: 1) { media(id: {{number}}, type: ANIME) { id title { romaji english } coverImage { extraLarge large } genres } } }""";
        IReadOnlyList<MetadataMatch> found = await QueryAsync(byId, "id " + id, ct).ConfigureAwait(false);
        return found.Count > 0 ? found[0] : null;
    }

    private async Task<IReadOnlyList<MetadataMatch>> QueryAsync(string graphQuery, string query, CancellationToken ct) =>
        (await SendAsync(graphQuery, query, ct).ConfigureAwait(false) ?? []).Select(ToMatch).OfType<MetadataMatch>().ToList();

    private static MetadataMatch? ToMatch(AniListMedia item)
    {
        string? title = !string.IsNullOrWhiteSpace(item.Title?.English) ? item.Title!.English : item.Title?.Romaji;
        if (string.IsNullOrWhiteSpace(title)) return null;

        return new MetadataMatch(
            item.Id.ToString(CultureInfo.InvariantCulture),
            title!,
            StripHtml(item.Description),
            item.StartDate?.Year,
            PickCoverUrl(item.CoverImage),
            Format: MediaFormats.Parse(item.Format),
            Episodes: item.Episodes,
            OtherTitle: item.Title?.Romaji,
            Genres: MediaGenres.FromNames(item.Genres));
    }

    /// <summary>Sends a query. Null when there was no usable answer, empty when nothing was found.</summary>
    private async Task<IReadOnlyList<AniListMedia>?> SendAsync(string graphQuery, string query, CancellationToken ct)
    {
        using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(_requestTimeout);

        try
        {
            AniListRequest requestBody = new()
            {
                Query = graphQuery,
                Variables = new AniListVariables { Q = query }
            };

            string requestJson = JsonSerializer.Serialize(requestBody, MetadataJsonContext.Default.AniListRequest);
            using StringContent content = new(requestJson, Encoding.UTF8, "application/json");

            HttpResponseMessage response = await _client
                .PostAsync(Endpoint, content, timeoutCts.Token)
                .ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.TooManyRequests
                && response.Headers.RetryAfter?.Delta is { } wait && wait < _requestTimeout)
            {
                response.Dispose();
                await Task.Delay(wait, timeoutCts.Token).ConfigureAwait(false);
                response = await _client.PostAsync(Endpoint, content, timeoutCts.Token).ConfigureAwait(false);
            }

            using HttpResponseMessage answered = response;

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "AniList search for '{Query}' failed with status code {StatusCode}.",
                    query, (int)response.StatusCode);
                return null;
            }

            string responseBody = await response.Content.ReadAsStringAsync(timeoutCts.Token).ConfigureAwait(false);

            AniListResponse? envelope;
            try
            {
                envelope = JsonSerializer.Deserialize(responseBody, MetadataJsonContext.Default.AniListResponse);
            }
            catch (JsonException e)
            {
                _logger.LogWarning(e, "AniList search for '{Query}' returned a malformed response body.", query);
                return null;
            }

            // The trap: AniList answers a failed GraphQL query with HTTP 200 and an "errors"
            // array, with "data" absent or null. Check for that independently of the status code.
            if (envelope?.Errors is { Count: > 0 } errors)
            {
                string messages = string.Join("; ", errors.Select(e => e.Message ?? "unknown error"));
                _logger.LogWarning("AniList search for '{Query}' returned errors: {Errors}", query, messages);
                return null;
            }

            // AniList sends an id it does not know back with no media, or a null in the list.
            return envelope?.Data?.Page is { } page ? (page.Media ?? []).Where(item => item is not null).ToList() : null;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // The caller cancelled - propagate rather than swallowing it.
            throw;
        }
        catch (OperationCanceledException e)
        {
            // Our own request timeout tripped, not the caller's token - treat as a failed search.
            _logger.LogWarning(e, "AniList search for '{Query}' timed out.", query);
            return null;
        }
        catch (Exception e)
        {
            _logger.LogError(e, "AniList search for '{Query}' failed unexpectedly.", query);
            return null;
        }
    }

    /// <summary>
    /// The best cover AniList offers: <c>extraLarge</c>, falling back to <c>large</c> (a 230x325
    /// image, soft once shown whole on a card) when an entry has none or it is blank.
    /// </summary>
    private static string? PickCoverUrl(AniListCoverImage? cover) =>
        !string.IsNullOrWhiteSpace(cover?.ExtraLarge) ? cover!.ExtraLarge : cover?.Large;

    private static string? StripHtml(string? html)
    {
        if (string.IsNullOrEmpty(html))
        {
            return html;
        }

        string withoutTags = HtmlTagRegex().Replace(html, string.Empty);
        return WebUtility.HtmlDecode(withoutTags).Trim();
    }
}
