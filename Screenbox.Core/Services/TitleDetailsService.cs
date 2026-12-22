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
    public async Task<TitleMatch?> FindMatchAsync(string folderPath, bool isFilm = false)
    {
        string name = Path.GetFileName(Path.TrimEndingDirectorySeparator(folderPath));
        if (!_librarySettings.MetadataEnabled || SeriesNameNormalizer.IsNonSeriesFolder(name)) return null;

        int? season = MediaNames.SeasonOf(name);
        string query = MetadataScrapeCoordinator.ResolveQuery(folderPath, name).Title;
        TitleMatch? match = await ReadMatchAsync(folderPath, season, query, isFilm);
        if (match is null && !isFilm && season is not null && Path.GetDirectoryName(folderPath) is { Length: > 0 } parent)
        {
            // The show's own match, for a season that has not been scanned. A pin there names the show, not this season.
            match = await ReadMatchAsync(parent, season, query);
            if (match is not null) match = match with { Season = season };
        }

        return match is not null && FindProvider(match.Provider) is not null ? match : null;
    }

    private async Task<TitleMatch?> ReadMatchAsync(string folderPath, int? season, string query, bool acceptsFilm = false)
    {
        if ((await _databaseService.LoadFolderMetadataAsync(folderPath))?.ProviderPin is { Length: > 0 } pin && pin.IndexOf(':') is > 0 and int colon)
        {
            // AniList has an entry for each season, so a chosen one is exactly this folder's. TMDB's is the whole show.
            string provider = pin[..colon];
            return Create(provider, pin[(colon + 1)..], provider == "tmdb" ? season : null) is { } chosen ? chosen with { IsPinned = true } : null;
        }

        return await _databaseService.LoadScrapeCacheAsync(folderPath) is { Provider: { Length: > 0 } source, ProviderId: { Length: > 0 } id }
            ? Create(source, id, season)
            : null;

        TitleMatch? Create(string provider, string id, int? number) =>
            !acceptsFilm && TmdbMetadataProvider.IsFilmId(id) ? null
            : new TitleMatch(provider, provider == "tmdb" ? TmdbMetadataProvider.GetShowId(id) : id, number, query);
    }

    /// <inheritdoc/>
    public async Task<(string? Summary, string? ArtUrl, string? LogoUrl)> GetVideoIntroAsync(string filePath, bool isEpisode, CancellationToken ct)
    {
        if (!_librarySettings.MetadataEnabled || Path.GetDirectoryName(filePath) is not { Length: > 0 } folder) return default;

        TitleMatch? match = null;
        if (!isEpisode)
        {
            // Films that share a folder are matched one by one, and a film with a folder to itself by that folder.
            match = await ReadMatchAsync(filePath, null, SeriesNameNormalizer.ToQuery(Path.GetFileNameWithoutExtension(filePath)).Title, acceptsFilm: true);
            if (match is null)
            {
                // A scan leaves a row for each film that shares its folder, even one it found nothing for. Such a folder's
                // match is another film's.
                string folderName = Path.GetFileName(folder);
                if (FilmFolders.IsGenericName(folderName) || await _databaseService.LoadScrapeCacheAsync(filePath) is not null) return default;
                match = await ReadMatchAsync(folder, null, MetadataScrapeCoordinator.ResolveQuery(folder, folderName).Title, acceptsFilm: true);
            }
        }

        match ??= await FindMatchAsync(folder);
        if (match is null || await GetTitleAsync(match, ct) is not { } title || (isEpisode && title.IsFilm)) return default;
        return (title.Synopsis, title.GetArtUrl(MediaNames.SeasonOf(Path.GetFileName(folder))), title.LogoUrl);
    }

    /// <inheritdoc/>
    public Task<TitleDetails?> GetTitleAsync(TitleMatch match, CancellationToken ct)
    {
        TmdbMetadataProvider? tmdb = match.Provider == "tmdb" ? null : FindProvider("tmdb") as TmdbMetadataProvider;
        // The name decides what is found, so it is part of the key.
        return GetAsync($"title:{match.Provider}:{match.Id}{(tmdb is null ? "" : ":tmdb")}:{string.Join(' ', MetadataMatchScorer.Words(match.Query))}", MetadataJsonContext.Default.TitleDetails,
            title => title.ArtUrls is null ? TimeSpan.Zero : title.LogoUrl is null ? FreshWithoutLogo : FreshFor, FetchAsync, ct);

        async Task<TitleDetails?> FetchAsync(TitleDetails? saved)
        {
            if (FindProvider(match.Provider) is not { } provider || await provider.GetTitleAsync(match.Id, ct, match.Query) is not { } title) return null;
            if (tmdb is null || await FindOnTmdbAsync(tmdb, match.Query, title, ct) is not { } pictures) return title;
            return title with { LogoUrl = pictures.LogoUrl, ArtUrls = pictures.ArtUrls is { Count: > 0 } art ? art : title.ArtUrls };
        }
    }

    /// <summary>
    /// Finds an AniList show or film at TMDB, which has logos and larger pictures. Only an animated one: many have a
    /// live-action namesake.
    /// </summary>
    private static async Task<TitleDetails?> FindOnTmdbAsync(TmdbMetadataProvider tmdb, string query, TitleDetails title, CancellationToken ct)
    {
        if (query.Length == 0) return null;
        MetadataMatch? best = (await tmdb.SearchAsync(query, ct))
            .Where(match => match.Format == (title.IsFilm ? MediaFormat.Film : MediaFormat.TvSeries) && match.Genres?.Contains(MediaGenre.Animation) == true)
            .Where(match => MetadataMatchScorer.ScoreTitles(query, match) >= MetadataMatchScorer.AcceptThreshold
                || (match.Year is not null && match.Year == title.FirstYear && MetadataMatchScorer.IsShortFor(query, match)))
            .OrderByDescending(match => match.Year is not null && match.Year == title.FirstYear)
            .ThenByDescending(match => MetadataMatchScorer.ScoreTitles(query, match))
            .FirstOrDefault();
        return best is null ? null : await tmdb.GetTitleAsync(best.ProviderId, ct);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<CastCredit>?> GetCastAsync(TitleMatch match, CancellationToken ct)
    {
        // TMDB lists an animated film's voices without saying which language they are in. AniList does say.
        ITitleDetailsProvider? aniList = match.Provider == "tmdb" && TmdbMetadataProvider.IsFilmId(match.Id) ? FindProvider("anilist") : null;
        TitleDetails? film = aniList is null ? null : await GetTitleAsync(match, ct);
        if (film?.Genres.Contains(MediaGenre.Animation) != true) aniList = null;

        return await GetAsync($"cast:{match.Provider}:{match.Id}:{match.Season}{(aniList is null ? "" : ":" + string.Join(' ', MetadataMatchScorer.Words(match.Query)))}",
            MetadataJsonContext.Default.ListCastCredit,
            // A season that has not started yet has no cast, and gets one. A failed search for voices looks like there being none.
            cast => cast.Count == 0 || (aniList is not null && cast[0].Voice == VoiceLanguage.None) ? FreshWithoutLogo : FreshFor, FetchAsync, ct);

        async Task<List<CastCredit>?> FetchAsync(List<CastCredit>? saved)
        {
            if (aniList is not null && await FindFilmAsync(aniList, match.Query, film?.FirstYear, ct) is { } id
                && await aniList.GetCastAsync(id, null, ct) is { Count: > 0 } voices)
            {
                return [.. voices];
            }

            // AniList may only be out of reach. The voices it gave before are better than a list without languages.
            if (aniList is not null && saved is [{ Voice: not VoiceLanguage.None }, ..]) return null;

            return FindProvider(match.Provider) is { } provider && await provider.GetCastAsync(match.Id, match.Season, ct) is { } cast ? [.. cast] : null;
        }
    }

    /// <summary>
    /// Finds a film's id at another source. Stricter than a scan, as nobody sees which film was chosen: the name has to be
    /// close and the year within one, since a film can open abroad the year after. The same year comes first, as a series can
    /// have a film every year.
    /// </summary>
    private static async Task<string?> FindFilmAsync(ITitleDetailsProvider provider, string query, int? year, CancellationToken ct) =>
        (await provider.SearchAsync(query, ct))
            .Where(match => match.Format == MediaFormat.Film && Math.Abs((match.Year - year) ?? int.MaxValue) <= 1)
            .Where(match => MetadataMatchScorer.ScoreTitles(query, match) >= 0.8
                || (MetadataMatchScorer.Words(query).Length > 1 && MetadataMatchScorer.IsShortFor(query, match)))
            .OrderByDescending(match => match.Year == year)
            .ThenByDescending(match => MetadataMatchScorer.ScoreTitles(query, match))
            .FirstOrDefault()?.ProviderId;

    private async Task<T?> GetAsync<T>(string key, JsonTypeInfo<T> type, Func<T, TimeSpan> getLifetime, Func<T?, Task<T?>> fetch, CancellationToken ct)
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
        if (await fetch(saved) is not { } fetched) return saved;
        await _store.SaveTitleDetailsAsync(key, JsonSerializer.Serialize(fetched, type), DateTimeOffset.UtcNow);
        return fetched;
    }

    private ITitleDetailsProvider? FindProvider(string name) =>
        _providerFactory.GetEnabledProviders().OfType<ITitleDetailsProvider>().FirstOrDefault(provider => provider.Name == name);
}
