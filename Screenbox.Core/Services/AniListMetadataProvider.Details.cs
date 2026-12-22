using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Screenbox.Core.Enums;
using Screenbox.Core.Helpers;
using Screenbox.Core.Models;
using Screenbox.Core.Models.Serialization;

namespace Screenbox.Core.Services;

public sealed partial class AniListMetadataProvider
{
    // Each request sees two seasons to either side, so this reaches about nine either way.
    private const int MaxChainRequests = 5;

    // 25 characters a request, and the biggest cast seen is 100.
    private const int MaxCastPages = 12;

    // By the id of every entry in it. A chain takes several requests out of the 30 AniList allows a minute, and each
    // season of a show needs the same one.
    private readonly ConcurrentDictionary<int, IReadOnlyList<AniListMedia>> _chains = new();

    private const string ChainFields =
        "id format title { romaji english } startDate { year month day } endDate { year } description coverImage { extraLarge large } bannerImage genres";

    /// <inheritdoc/>
    public async Task<MetadataMatch?> FindSeasonAsync(string id, int season, CancellationToken ct) =>
        await LoadChainAsync(id, ct).ConfigureAwait(false) is { } chain && FindSeasonFrom(chain, id, season) is { } entry ? ToMatch(entry) : null;

    /// <inheritdoc/>
    public async Task<TitleDetails?> GetTitleAsync(string id, CancellationToken ct, string? name = null)
    {
        if (await LoadChainAsync(id, ct).ConfigureAwait(false) is not { } chain) return null;

        // A film of the show speaks for itself.
        if (chain.FirstOrDefault(entry => entry.Format == "MOVIE" && entry.Id.ToString(CultureInfo.InvariantCulture) == id) is { } film)
        {
            return new TitleDetails(StripHtml(film.Description), film.StartDate?.Year, null, MediaGenres.FromNames(film.Genres),
                ArtUrls: Banners(film), IsFilm: true);
        }

        // The first season speaks for the show: later ones describe what has happened since.
        if ((FindSeason(chain, 1) ?? chain.FirstOrDefault()) is not { } show) return null;

        // A part with a name of its own, such as "Kestrel Road: Dusk" for a folder called "Dusk", speaks for itself too.
        if (name is { Length: > 0 } && !IsNamed(show) && chain.FirstOrDefault(entry => entry.Id.ToString(CultureInfo.InvariantCulture) == id) is { } part && IsNamed(part))
        {
            return new TitleDetails(StripHtml(part.Description), part.StartDate?.Year, part.EndDate?.Year, MediaGenres.FromNames(part.Genres),
                ArtUrls: string.IsNullOrWhiteSpace(part.BannerImage) ? Banners(show) : Banners(part));
        }

        AniListMedia[] seasons = Enumerable.Range(1, chain.Count).Select(number => FindSeason(chain, number)).TakeWhile(season => season is not null).ToArray()!;
        int? last = chain.Where(IsSeason).Max(entry => entry.EndDate?.Year ?? entry.StartDate?.Year);
        return new TitleDetails(StripHtml(show.Description), show.StartDate?.Year, last, MediaGenres.FromNames(show.Genres),
            ArtUrls: Banners([show, .. seasons]));

        bool IsNamed(AniListMedia entry) =>
            MetadataMatchScorer.IsShortFor(name, entry.Title?.English) || MetadataMatchScorer.IsShortFor(name, entry.Title?.Romaji);

        // A season without a banner has the show's, so the others keep their places.
        static List<string> Banners(params AniListMedia[] entries) =>
            entries.Select(entry => string.IsNullOrWhiteSpace(entry.BannerImage) ? entries[0].BannerImage : entry.BannerImage)
                .Where(url => !string.IsNullOrWhiteSpace(url)).ToList()!;
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<CastCredit>?> GetCastAsync(string id, int? season, CancellationToken ct)
    {
        if (!int.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out int entry)) return [];
        if (season is not null)
        {
            if (await LoadChainAsync(id, ct).ConfigureAwait(false) is not { } chain) return null;
            // A scan saves the season's own entry, and counting from that again would go one too far.
            if ((FindSeason(chain, season.Value) is { } own && own.Id.ToString(CultureInfo.InvariantCulture) == id ? own : FindSeasonFrom(chain, id, season.Value)) is not { } found) return [];
            entry = found.Id;
        }

        List<CastCredit> cast = [];
        for (int page = 1; page <= MaxCastPages; page++)
        {
            const string Voice = "roleNotes voiceActor { id name { full } image { large medium } }";
            string query = $$"""
                query { Page(perPage: 1) { media(id: {{entry}}, type: ANIME) { id
                  characters(page: {{page}}, perPage: 25, sort: [ROLE, RELEVANCE, ID]) { pageInfo { hasNextPage } edges { role
                    node { id name { full } }
                    ja: voiceActorRoles(language: JAPANESE) { {{Voice}} }
                    en: voiceActorRoles(language: ENGLISH) { {{Voice}} } } } } } }
                """;

            // Part of a cast would pass for all of it, so one failed page fails the lot.
            if (await SendAsync(query, "id " + entry, ct).ConfigureAwait(false) is not { } answer) return null;
            if (answer is not [{ Characters: { } characters }, ..]) break;
            foreach (AniListCharacterEdge edge in characters.Edges ?? [])
            {
                Add(edge, edge.Japanese, VoiceLanguage.Japanese);
                Add(edge, edge.English, VoiceLanguage.English);
            }

            if (characters.PageInfo is not { HasNextPage: true }) break;
        }

        return cast;

        void Add(AniListCharacterEdge edge, List<AniListVoice>? voices, VoiceLanguage language)
        {
            foreach (AniListVoice voice in voices ?? [])
            {
                if (voice.VoiceActor?.Name?.Full is not { Length: > 0 } name) continue;
                CastRole role = edge.Role switch { "MAIN" => CastRole.Main, "SUPPORTING" => CastRole.Supporting, _ => CastRole.Smaller };
                var credit = new CastCredit(edge.Node?.Id ?? 0, role, language, name, edge.Node?.Name?.Full, PickPhotoUrl(voice.VoiceActor.Image),
                    string.IsNullOrWhiteSpace(voice.RoleNotes) ? null : voice.RoleNotes.Trim());

                // A person who took over part of the way through can be listed twice for the same part.
                if (!cast.Contains(credit)) cast.Add(credit);
            }
        }
    }

    // A person without a photo gets AniList's own placeholder, which says less than their initials.
    private static string? PickPhotoUrl(AniListCoverImage? image) =>
        PickCoverUrl(image) is { Length: > 0 } url && !url.EndsWith("/default.jpg", StringComparison.OrdinalIgnoreCase) ? url : null;

    private static AniListMedia? FindSeason(IReadOnlyList<AniListMedia> chain, int season) =>
        SeasonChain.Find(chain.Where(IsSeason).Select(ToEntry), season) is { } found ? chain.First(entry => entry.Id == found.Id) : null;

    private static AniListMedia? FindSeasonFrom(IReadOnlyList<AniListMedia> chain, string id, int season) =>
        SeasonChain.FindFrom(chain.Where(IsSeason).Select(ToEntry).ToList(), int.Parse(id, CultureInfo.InvariantCulture), season) is { } found
            ? chain.First(entry => entry.Id == found.Id) : null;

    private static bool IsSeason(AniListMedia entry) => entry.Format is "TV" or "TV_SHORT" or "ONA";

    private static SeasonEntry ToEntry(AniListMedia entry) => new(entry.Id,
        new[] { entry.Title?.English, entry.Title?.Romaji }.OfType<string>().ToList(),
        entry.StartDate is { Year: { } year } start ? year * 10000 + (start.Month ?? 12) * 100 + (start.Day ?? 31) : null);

    /// <summary>
    /// Everything before and after an entry, through any films between its seasons. AniList lists each season on its own
    /// and only links it to its neighbours. Null when there was no answer.
    /// </summary>
    private async Task<IReadOnlyList<AniListMedia>?> LoadChainAsync(string id, CancellationToken ct)
    {
        if (!int.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out int start)) return null;
        if (_chains.TryGetValue(start, out IReadOnlyList<AniListMedia>? loaded)) return loaded;

        Dictionary<int, AniListMedia> known = [];
        HashSet<int> followed = [];
        Queue<int> next = new([start]);
        for (int requests = 0; requests < MaxChainRequests && next.Count > 0;)
        {
            int current = next.Dequeue();
            if (followed.Contains(current)) continue;
            requests++;
            string query = $$"""
                query { Page(perPage: 1) { media(id: {{current}}, type: ANIME) { {{ChainFields}}
                  relations { edges { relationType(version: 2) node { type {{ChainFields}}
                    relations { edges { relationType(version: 2) node { type {{ChainFields}} } } } } } } } } }
                """;
            if (await SendAsync(query, "id " + current, ct).ConfigureAwait(false) is not { } answer) return null;
            if (answer is [var entry, ..]) Follow(entry);
        }

        List<AniListMedia> chain = known.Values.ToList();
        foreach (AniListMedia entry in chain) _chains[entry.Id] = chain;
        return chain;

        void Follow(AniListMedia entry)
        {
            known.TryAdd(entry.Id, entry);
            if (entry.Relations is null)
            {
                next.Enqueue(entry.Id);
                return;
            }

            followed.Add(entry.Id);
            foreach (AniListRelation relation in entry.Relations.Edges ?? [])
            {
                if (relation is { RelationType: "PREQUEL" or "SEQUEL", Node: { Type: "ANIME" } node } && !followed.Contains(node.Id)) Follow(node);
            }
        }
    }
}
