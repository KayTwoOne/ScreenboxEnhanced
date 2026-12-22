using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using System.Threading;
using System.Threading.Tasks;
using Screenbox.Core.Contexts;
using Screenbox.Core.Coordinators;
using Screenbox.Core.Enums;
using Screenbox.Core.Helpers;
using Screenbox.Core.Models;
using Screenbox.Core.Models.Serialization;

namespace Screenbox.Core.Services;

/// <inheritdoc cref="ITitleDetailsService"/>
public sealed class TitleDetailsService : ITitleDetailsService
{
    private static readonly TimeSpan FreshFor = TimeSpan.FromDays(30);

    // A running show gains its logo late, and a failed search for one looks the same as there being none.
    private static readonly TimeSpan FreshWithoutLogo = TimeSpan.FromDays(1);

    private readonly IMetadataProviderFactory _providerFactory;
    private readonly LibrarySettingsContext _librarySettings;
    private readonly IDatabaseService _databaseService;
    private readonly ITitleDetailsStore _store;

    public TitleDetailsService(IMetadataProviderFactory providerFactory, LibrarySettingsContext librarySettings,
        IDatabaseService databaseService, ITitleDetailsStore store)
    {
        _providerFactory = providerFactory;
        _librarySettings = librarySettings;
        _databaseService = databaseService;
        _store = store;
    }

    /// <inheritdoc/>
    public async Task<TitleMatch?> FindMatchAsync(string folderPath)
    {
        string name = Path.GetFileName(Path.TrimEndingDirectorySeparator(folderPath));
        if (!_librarySettings.MetadataEnabled || SeriesNameNormalizer.IsNonSeriesFolder(name)) return null;

        int? season = MediaNames.SeasonOf(name);
        string query = MetadataScrapeCoordinator.ResolveQuery(folderPath, name).Title;
        TitleMatch? match = await ReadMatchAsync(folderPath, season, query);
        if (match is null && season is not null && Path.GetDirectoryName(folderPath) is { Length: > 0 } parent)
        {
            // The show's own match, for a season that has not been scanned. A pin there names the show, not this season.
            match = await ReadMatchAsync(parent, season, query);
            if (match is not null) match = match with { Season = season };
        }

        return match is not null && FindProvider(match.Provider) is not null ? match : null;
    }

    private async Task<TitleMatch?> ReadMatchAsync(string folderPath, int? season, string query)
    {
        if ((await _databaseService.LoadFolderMetadataAsync(folderPath))?.ProviderPin is { Length: > 0 } pin && pin.IndexOf(':') is > 0 and int colon)
        {
            // AniList has an entry for each season, so a chosen one is exactly this folder's. TMDB's is the whole show.
            string provider = pin[..colon];
            return Create(provider, pin[(colon + 1)..], provider == "tmdb" ? season : null);
        }

        return await _databaseService.LoadScrapeCacheAsync(folderPath) is { Provider: { Length: > 0 } source, ProviderId: { Length: > 0 } id }
            ? Create(source, id, season)
            : null;

        TitleMatch? Create(string provider, string id, int? number) =>
            id.StartsWith(TmdbMetadataProvider.FilmIdPrefix, StringComparison.Ordinal) ? null
            : new TitleMatch(provider, provider == "tmdb" ? TmdbMetadataProvider.GetShowId(id) : id, number, query);
    }

    /// <inheritdoc/>
    public Task<TitleDetails?> GetTitleAsync(TitleMatch match, CancellationToken ct)
    {
        TmdbMetadataProvider? tmdb = match.Provider == "tmdb" ? null : FindProvider("tmdb") as TmdbMetadataProvider;
        return GetAsync($"title:{match.Provider}:{match.Id}{(tmdb is null ? "" : ":tmdb")}", MetadataJsonContext.Default.TitleDetails,
            title => title.LogoUrl is null ? FreshWithoutLogo : FreshFor, FetchAsync, ct);

        async Task<TitleDetails?> FetchAsync()
        {
            if (FindProvider(match.Provider) is not { } provider || await provider.GetTitleAsync(match.Id, ct) is not { } title) return null;
            if (tmdb is null || await FindOnTmdbAsync(tmdb, match.Query, title.FirstYear, ct) is not { } pictures) return title;
            return title with { LogoUrl = pictures.LogoUrl, ArtUrl = pictures.ArtUrl ?? title.ArtUrl };
        }
    }

    /// <summary>Finds an AniList show at TMDB, which has logos. Only an animated one: many have a live-action namesake.</summary>
    private static async Task<TitleDetails?> FindOnTmdbAsync(TmdbMetadataProvider tmdb, string query, int? year, CancellationToken ct)
    {
        if (query.Length == 0) return null;
        MetadataMatch? best = (await tmdb.SearchAsync(query, ct))
            .Where(match => match.Format == MediaFormat.TvSeries && match.Genres?.Contains(MediaGenre.Animation) == true)
            .Where(match => MetadataMatchScorer.ScoreTitles(query, match) >= MetadataMatchScorer.AcceptThreshold)
            .OrderByDescending(match => match.Year is not null && match.Year == year)
            .ThenByDescending(match => MetadataMatchScorer.ScoreTitles(query, match))
            .FirstOrDefault();
        return best is null ? null : await tmdb.GetTitleAsync(best.ProviderId, ct);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<CastCredit>?> GetCastAsync(TitleMatch match, CancellationToken ct) =>
        await GetAsync($"cast:{match.Provider}:{match.Id}:{match.Season}", MetadataJsonContext.Default.ListCastCredit,
            // A season that has not started yet has no cast, and gets one.
            cast => cast.Count == 0 ? FreshWithoutLogo : FreshFor,
            async () => FindProvider(match.Provider) is { } provider && await provider.GetCastAsync(match.Id, match.Season, ct) is { } cast ? [.. cast] : null, ct);

    private async Task<T?> GetAsync<T>(string key, JsonTypeInfo<T> type, Func<T, TimeSpan> getLifetime, Func<Task<T?>> fetch, CancellationToken ct)
        where T : class
    {
        if (!_librarySettings.MetadataEnabled) return null;

        T? saved = null;
        if (await _store.LoadTitleDetailsAsync(key) is { } entry)
        {
            try
            {
                saved = JsonSerializer.Deserialize(entry.Json, type);
            }
            catch (JsonException)
            {
                // Written by another version of the app. Asked for again below.
            }

            if (saved is not null && DateTimeOffset.UtcNow - entry.Fetched < getLifetime(saved)) return saved;
        }

        ct.ThrowIfCancellationRequested();
        if (await fetch() is not { } fetched) return saved;
        await _store.SaveTitleDetailsAsync(key, JsonSerializer.Serialize(fetched, type), DateTimeOffset.UtcNow);
        return fetched;
    }

    private ITitleDetailsProvider? FindProvider(string name) =>
        _providerFactory.GetEnabledProviders().OfType<ITitleDetailsProvider>().FirstOrDefault(provider => provider.Name == name);
}
