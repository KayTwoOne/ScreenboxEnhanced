using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Screenbox.Core.Contexts;
using Screenbox.Core.Enums;
using Screenbox.Core.Helpers;
using Screenbox.Core.Models;
using Screenbox.Core.Services;

namespace Screenbox.Core.Coordinators;

/// <inheritdoc cref="IMetadataScrapeCoordinator"/>
public sealed class MetadataScrapeCoordinator : IMetadataScrapeCoordinator
{
    // AniList documents 90 requests/minute plus a separate, stricter short-burst limiter; Jikan
    // documents 60 requests/minute. 60/min is the stricter of the two named limits (1 request/sec
    // average); this delay is deliberately more conservative than that floor - 1.5s between folders
    // is 40/min - to leave headroom under AniList's burst limiter as well, since a fresh-cache scan
    // issues one request per folder back-to-back. This is intentionally a plain fixed delay, not a
    // backoff/retry policy - see the phase-5 plan's "out of scope" section.
    private static readonly TimeSpan DefaultInterFolderDelay = TimeSpan.FromMilliseconds(1500);

    private readonly IMetadataProviderFactory _providerFactory;
    private readonly LibrarySettingsContext _librarySettings;
    private readonly IDatabaseService _databaseService;
    private readonly IArtworkService _artworkService;
    private readonly LibraryContext _libraryContext;
    private readonly ILogger<MetadataScrapeCoordinator> _logger;
    private readonly TimeSpan _interFolderDelay;
    private readonly Func<TimeSpan, CancellationToken, Task> _delay;

    public MetadataScrapeCoordinator(
        IMetadataProviderFactory providerFactory,
        LibrarySettingsContext librarySettings,
        IDatabaseService databaseService,
        IArtworkService artworkService,
        LibraryContext libraryContext,
        ILogger<MetadataScrapeCoordinator> logger,
        TimeSpan? interFolderDelay = null,
        Func<TimeSpan, CancellationToken, Task>? delay = null)
    {
        _providerFactory = providerFactory;
        _librarySettings = librarySettings;
        _databaseService = databaseService;
        _artworkService = artworkService;
        _libraryContext = libraryContext;
        _logger = logger;
        _interFolderDelay = interFolderDelay ?? DefaultInterFolderDelay;
        // Tests pass their own so they can observe and control the throttle without a wall clock.
        _delay = delay ?? Task.Delay;
    }

    /// <summary>
    /// Scrapes one folder, or one film that shares its folder, for <see cref="ScrapeLibraryAsync"/> and reports whether
    /// it reached a provider over the network (as opposed to stopping at the disabled gate, a specials folder, a pin or an empty query), which is
    /// what decides whether the inter-folder throttle applies. It always searches again rather than trusting the
    /// scrape cache, and it is the single place a fresh match's poster is downloaded and stored (via
    /// <see cref="IArtworkService.SetScrapedPosterAsync"/>).
    /// <para>
    /// A specials folder (e.g. "Extras", "NCOP &amp; NCED") is not part of any series and is not scraped at all. A bare
    /// season folder (e.g. "Season 1") is searched under its parent folder's name, but keeps its own name and may
    /// receive a poster, nothing more. A season folder gets the match of its own season when the source has one.
    /// </para>
    /// <para>
    /// A scrape never writes the folder's title. <c>custom_title</c> is user data; the scraped
    /// synopsis and year are cache data and stay in <c>folder_scrape_cache</c>. The provider's title
    /// is not persisted at all, as that table has no title column. The poster is the only thing a
    /// scrape ever applies to a folder.
    /// </para>
    /// </summary>
    private async Task<bool> ScrapeFolderAsync(MetadataTarget target, Action onFindingPoster, CancellationToken ct)
    {
        (string folderPath, string folderName, bool isFilm) = target;

        // The whole feature is opt-in. Nothing below this line may run - not the cache read, and
        // certainly not a provider - until the user has turned the master toggle on. This is the
        // single gate every path through this method passes through first.
        if (!_librarySettings.MetadataEnabled)
        {
            return false;
        }

        // A specials folder (Extras, NCOP & NCED, ...) is not a series, so there is nothing to look
        // up for it. It must be turned away here, before anything else: before the parent-name
        // fallback in ResolveQuery (which would hand it the parent series' result), and before the
        // cache read (so a row left by an older build cannot resurface as a match). Nothing is
        // recorded either - not even a no-match - because nothing about the folder was checked.
        if (SeriesNameNormalizer.IsNonSeriesFolder(folderName))
        {
            return false;
        }

        (string query, int? year) = isFilm ? SeriesNameNormalizer.ToQuery(folderName) : ResolveQuery(folderPath, folderName);

        FolderScrapeCacheDto? cached = await _databaseService.LoadScrapeCacheAsync(folderPath);

        // The user chose this folder's match in Find match: no scan, not even a refresh, may change it.
        if ((await _databaseService.LoadFolderMetadataAsync(folderPath))?.ProviderPin is { Length: > 0 } pin)
        {
            return await FillGenresAsync(pin, query, year, ct);
        }

        if (string.IsNullOrEmpty(query))
        {
            // A bare season folder whose parent yielded nothing searchable either (e.g. a season
            // folder sitting directly under a library root).
            await SaveNoMatchAsync(folderPath);
            return false;
        }

        (MetadataMatch? accepted, IMetadataProvider? provider) = await FindBestMatchAsync(query, year, isFilm, ct);
        string? providerName = provider?.Name;

        // Reaching FindBestMatchAsync means at least one provider request was made, whether or not
        // it produced an accepted match.
        if (accepted is null)
        {
            // A refresh that comes back empty-handed proves nothing about an earlier match: a
            // provider reports a network failure, a rate limit and "no such title" alike as an empty
            // result. So it must not turn a cached match into a no-match.
            if (cached is not { Provider.Length: > 0, ProviderId.Length: > 0 })
            {
                await SaveNoMatchAsync(folderPath);
            }

            return true;
        }

        // The source of the earlier match may only have failed to answer, and a title that is the name and more is a weaker one.
        if (accepted.Confidence < MetadataMatchScorer.AcceptThreshold && cached is { Provider.Length: > 0, ProviderId.Length: > 0 } && cached.Provider != providerName)
        {
            return true;
        }

        if (!isFilm && provider is ITitleDetailsProvider details && MediaNames.SeasonOf(folderName) is { } season)
        {
            // A search finds the show. Its seasons have posters, years and summaries of their own.
            await _delay(_interFolderDelay, ct);
            if (await details.FindSeasonAsync(accepted.ProviderId, season, ct) is { } own)
            {
                accepted = own with
                {
                    PosterUrl = own.PosterUrl ?? accepted.PosterUrl,
                    Synopsis = string.IsNullOrWhiteSpace(own.Synopsis) ? accepted.Synopsis : own.Synopsis,
                    Genres = own.Genres is { Count: > 0 } ? own.Genres : accepted.Genres
                };
            }
        }

        await _databaseService.SaveScrapeCacheAsync(new FolderScrapeCacheDto
        {
            Path = folderPath,
            Provider = providerName,
            ProviderId = accepted.ProviderId,
            Synopsis = accepted.Synopsis,
            Year = accepted.Year,
            // ScrapedPoster holds a local Artwork file name, never a remote URL. Downloading and
            // storing the image is a later step (via IArtworkService) - leaving this null here
            // means "matched, artwork not yet fetched" rather than mis-recording a remote URL into
            // a column documented as a local file name.
            ScrapedPoster = null,
            LastScraped = DateTimeOffset.UtcNow
        });

        await _databaseService.SaveGenresAsync(providerName!, accepted.ProviderId, accepted.Genres ?? []);

        // Deliberately NO title write. folder_metadata.custom_title is durable user data - it is what
        // the Edit folder dialog writes, and nothing distinguishes a scraped value from a typed one -
        // so copying a provider's title into it would turn a lookup into a permanent rename the user
        // never asked for (and the provider's title is often oddly styled or simply the wrong show).
        // The folder names in a library are already the names the user chose.
        //
        // The only folder_metadata write a scrape causes is the poster, and that goes through
        // IArtworkService, which refuses to replace the owner's own poster.
        if (accepted.PosterUrl is { Length: > 0 } posterUrl)
        {
            // Guarded internally by IArtworkService: a folder whose poster is the owner's own is never
            // displaced, so this can never route around that check no matter how many callers end up
            // going through this method.
            onFindingPoster();
            await _artworkService.SetScrapedPosterAsync(folderPath, posterUrl, ct);
        }

        return true;
    }

    /// <summary>
    /// Looks up the genres of a match pinned before they were kept, and nothing else about it. Reports whether it reached
    /// the provider.
    /// </summary>
    private async Task<bool> FillGenresAsync(string pin, string query, int? year, CancellationToken ct)
    {
        int colon = pin.IndexOf(':');
        if (colon < 0) return false;
        (string providerName, string id) = (pin[..colon], pin[(colon + 1)..]);
        if (await _databaseService.HasGenresAsync(providerName, id)) return false;
        if (_providerFactory.GetEnabledProviders().FirstOrDefault(p => p.Name == providerName) is not { } provider) return false;

        // shortcut: the other sources are searched by the folder's name, which may not find the match, until each can look up an id.
        if (provider is not AniListMetadataProvider && query.Length == 0) return false;
        MetadataMatch? match = provider is AniListMetadataProvider aniList
            ? await aniList.FindByIdAsync(id, ct)
            : (await provider.SearchAsync(query, ct, year)).FirstOrDefault(m => m.ProviderId == id);
        if (match is not null) await _databaseService.SaveGenresAsync(providerName, id, match.Genres ?? []);
        return true;
    }

    /// <inheritdoc/>
    public async Task ScrapeLibraryAsync(IProgress<MetadataScanProgress>? progress, CancellationToken ct)
    {
        if (!_librarySettings.MetadataEnabled) return;

        IReadOnlyList<MetadataTarget> targets = await ChooseTargetsAsync();
        for (int i = 0; i < targets.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            MetadataTarget target = targets[i];
            var current = new MetadataScanProgress(i + 1, targets.Count, GetTitle(target));
            progress?.Report(current);
            bool hitNetwork = false;

            try
            {
                // This is the scan the user starts from Settings, so it re-searches every eligible
                // folder and downloads its poster again rather than trusting the cache - the
                // cache stores no poster URL, so without this nothing already scraped (at whatever
                // resolution it was scraped at) could ever be upgraded.
                hitNetwork = await ScrapeFolderAsync(target, () => progress?.Report(current with { IsFindingPoster = true }), ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception e)
            {
                // One folder's failure (a locked path, an unexpected fault that somehow still
                // escaped a provider's own guarantee to swallow its errors) must not abort the
                // whole-library scan.
                _logger.LogError(e, "Failed to scrape metadata for '{Path}'.", target.Path);
            }

            bool isLastFolder = i == targets.Count - 1;
            if (hitNetwork && !isLastFolder)
            {
                // Only a folder that actually made a provider request costs the throttle - one that
                // was turned away (a specials folder, an empty query) must not wait. The token is
                // honoured here so a cancelled scan stops promptly instead of sitting out the rest
                // of the delay.
                await _delay(_interFolderDelay, ct);
            }
        }
    }

    /// <summary>What to call a target while it is checked: the owner's title for it, else its name without release tags.</summary>
    private string GetTitle(MetadataTarget target)
    {
        if (_libraryContext.FolderTitles.TryGetValue(target.Path, out string? title)) return title;
        string query = SeriesNameNormalizer.ToQuery(target.Name).Title;
        return query.Length > 0 ? query : target.Name;
    }

    /// <summary>Whether all that is known about a folder is its place in the owner's order, which is no reason to look it up.</summary>
    private static bool IsPlaceOnly(FolderMetadataDto folder) =>
        folder is { SortOrder: not null, CustomTitle: null, PosterFile: null, PosterUrl: null, ProviderPin: null };

    private async Task<IReadOnlyList<MetadataTarget>> ChooseTargetsAsync()
    {
        List<FolderMetadataDto> known = await _databaseService.ListFolderMetadataAsync();
        // All of them: a hidden film still makes its folder one that several share.
        ILookup<MediaNameKind?, string> videos = _libraryContext.Videos.All.ToLookup(video => video.Described?.Kind, video => video.Location);
        HashSet<string> roots = new(
            _libraryContext.VideosStorageLibrary?.Folders.Select(folder => folder.Path) ?? [], StringComparer.OrdinalIgnoreCase);
        return FilmFolders.ChooseTargets(
                known.Where(folder => !IsPlaceOnly(folder)).Select(folder => folder.Path), videos[MediaNameKind.Film], videos[MediaNameKind.Episode], roots)
            .Where(target => !_libraryContext.Hidden.Contains(target.Path) && !_libraryContext.Videos.HidesAllIn(target.Path))
            .ToList();
    }

    /// <summary>
    /// Tries each enabled provider in order and stops at the first one that produces an ACCEPTED
    /// match - not merely the first one that returns anything. Within a given provider's results,
    /// the candidate with the highest score is the one considered; it is only "accepted" when that
    /// score clears <see cref="MetadataMatchScorer.AcceptThreshold"/>. A provider that answers with
    /// only weak candidates (none of which clear the threshold) is treated exactly like a provider
    /// that answered with nothing at all - the search falls through to the next enabled provider
    /// rather than stopping. This is what makes a fallback provider (e.g. Jikan behind AniList)
    /// actually useful: a handful of poor primary-provider candidates must not permanently block a
    /// later provider from being consulted. A no-match is only reported once every enabled provider
    /// has been tried and none produced an accepted candidate.
    /// <para>
    /// TMDB is asked first for a film, as the other two only know anime. A film whose year is out by more than one is
    /// another film of the same name, so it is never accepted. A series' folder may give a later season's year, so
    /// there the year only decides between equal titles.
    /// </para>
    /// <para>
    /// A title that is the query and more is only taken when no provider has a closer one, and never for a single word,
    /// which begins too many.
    /// </para>
    /// </summary>
    private async Task<(MetadataMatch? Match, IMetadataProvider? Provider)> FindBestMatchAsync(
        string query, int? year, bool isFilm, CancellationToken ct)
    {
        // Providers are only ever asked for here, after the caller has already confirmed the
        // feature is enabled - this is the call that (lazily, on first use) creates the shared
        // HttpClient behind whichever providers are enabled.
        IEnumerable<IMetadataProvider> providers = _providerFactory.GetEnabledProviders();
        if (isFilm) providers = providers.OrderByDescending(provider => provider is { Name: "tmdb" });

        bool canBeShort = MetadataMatchScorer.Words(query).Length > 1;
        (MetadataMatch? Match, IMetadataProvider? Provider) longer = default;
        foreach (IMetadataProvider provider in providers)
        {
            ct.ThrowIfCancellationRequested();

            List<MetadataMatch> found = (await provider.SearchAsync(query, ct, year))
                // A film can share its name with the show whose episodes these are.
                .Where(match => isFilm || match.Format != MediaFormat.Film)
                .Where(match => !isFilm || year is null || match.Year is null || Math.Abs(match.Year.Value - year.Value) <= 1)
                .Select(match => match with { Confidence = MetadataMatchScorer.ScoreTitles(query, match) })
                // The sorts are stable, so equal candidates keep the provider's own order.
                .OrderByDescending(match => !isFilm || match.Format is MediaFormat.Unknown or MediaFormat.Film)
                .ThenByDescending(match => year is not null && match.Year == year)
                // Nobody has a film that is only announced, which often shares its name with the one it remakes.
                .ThenByDescending(match => !isFilm || match.Year is not null)
                .ToList();

            if (found.OrderByDescending(match => match.Confidence).FirstOrDefault() is { Confidence: >= MetadataMatchScorer.AcceptThreshold } best)
            {
                return (best, provider);
            }

            // Every candidate from this provider scored below the threshold - the same as an empty
            // result set. Move on to the next enabled provider instead of stopping here.
            if (canBeShort && longer.Match is null && found.FirstOrDefault(match => MetadataMatchScorer.IsShortFor(query, match)) is { } named)
            {
                // Not the best score, which here only means the shortest subtitle.
                longer = (named, provider);
            }
        }

        return longer;
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<FoundMatch>> FindMatchesAsync(string query, CancellationToken ct)
    {
        const int MaxResults = 8;
        if (!_librarySettings.MetadataEnabled || string.IsNullOrWhiteSpace(query)) return [];

        // All at once, so the user waits for the slowest source rather than every source in turn.
        IReadOnlyList<IMetadataProvider> providers = _providerFactory.GetEnabledProviders();
        (string title, int? year) = SeriesNameNormalizer.ToQuery(query);
        if (year is null) title = query.Trim();
        IReadOnlyList<MetadataMatch>[] results = await Task.WhenAll(providers.Select(p => p.SearchAsync(title, ct, year)));

        // Each source's best first, then each one's second, so the last source is never crowded out.
        return results
            .SelectMany((matches, provider) => matches.Select((match, rank) => (rank, provider, match)))
            .OrderBy(entry => entry.rank).ThenBy(entry => entry.provider)
            .Take(MaxResults)
            .Select(entry => new FoundMatch(entry.match, providers[entry.provider].Name))
            .ToList();
    }

    /// <inheritdoc/>
    public async Task PinMatchAsync(string folderPath, FoundMatch found, CancellationToken ct)
    {
        await _databaseService.SetFolderProviderPinAsync(folderPath, found.Key);
        await _databaseService.SaveScrapeCacheAsync(new FolderScrapeCacheDto
        {
            Path = folderPath,
            Provider = found.Provider,
            ProviderId = found.Match.ProviderId,
            Synopsis = found.Match.Synopsis,
            Year = found.Match.Year,
            LastScraped = DateTimeOffset.UtcNow
        });
        await _databaseService.SaveGenresAsync(found.Provider, found.Match.ProviderId, found.Match.Genres ?? []);

        if (found.Match.PosterUrl is { Length: > 0 } posterUrl)
        {
            await _artworkService.SetScrapedPosterAsync(folderPath, posterUrl, ct);
        }
    }

    /// <inheritdoc/>
    public Task UnpinAsync(string folderPath) => _databaseService.SetFolderProviderPinAsync(folderPath, null);

    /// <inheritdoc/>
    public async Task<TmdbKeyState> CheckTmdbKeyAsync(CancellationToken ct) =>
        _librarySettings.MetadataEnabled && _providerFactory.GetEnabledProviders().OfType<TmdbMetadataProvider>().FirstOrDefault() is { } tmdb
            ? await tmdb.CheckKeyAsync(ct)
            : TmdbKeyState.NoAnswer;

    /// <summary>
    /// What a scan searches for a folder: its name without tags, and the year it gives, or its parent's for a bare season
    /// folder.
    /// </summary>
    internal static (string Title, int? Year) ResolveQuery(string folderPath, string folderName)
    {
        (string Title, int? Year) query = SeriesNameNormalizer.ToQuery(folderName);
        if (!string.IsNullOrEmpty(query.Title))
        {
            return query;
        }

        // A bare season folder ("Season 1", "2nd Season") normalizes to empty - fall back to the
        // parent folder's name, which is the actual series (e.g. "Jujutsu Kaisen\Season 1"). This
        // fallback is for SEARCHING only: the season folder keeps its own name, and receives the
        // series result as a poster at most. A specials folder never gets here - the caller has
        // already turned it away, because it is not part of any series.
        string parentDirectory = Path.GetDirectoryName(TrimTrailingSeparators(folderPath)) ?? string.Empty;
        string parentName = GetLastSegment(parentDirectory);

        return string.IsNullOrEmpty(parentName) ? (string.Empty, null) : SeriesNameNormalizer.ToQuery(parentName);
    }

    private static string GetLastSegment(string path)
    {
        string trimmed = TrimTrailingSeparators(path);
        return string.IsNullOrEmpty(trimmed) ? string.Empty : Path.GetFileName(trimmed);
    }

    private static string TrimTrailingSeparators(string path) =>
        path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

    private Task SaveNoMatchAsync(string folderPath) =>
        _databaseService.SaveScrapeCacheAsync(new FolderScrapeCacheDto
        {
            Path = folderPath,
            LastScraped = DateTimeOffset.UtcNow
        });
}
