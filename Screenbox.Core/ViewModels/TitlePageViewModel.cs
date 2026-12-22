using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using Screenbox.Core.Contexts;
using Screenbox.Core.Enums;
using Screenbox.Core.Helpers;
using Screenbox.Core.Models;
using Screenbox.Core.Services;

namespace Screenbox.Core.ViewModels;

/// <summary>What a folder's page is about.</summary>
public enum TitlePageKind
{
    /// <summary>A folder like any other.</summary>
    None,

    /// <summary>A show, holding its seasons.</summary>
    Show,

    /// <summary>One season, or a show kept in a single folder, holding episodes.</summary>
    Season,

    /// <summary>One film, with a folder to itself.</summary>
    Film
}

/// <summary>How far a cast has come.</summary>
public enum CastState
{
    Loading,
    Loaded,
    Failed
}

/// <summary>
/// What a folder page adds for a show, a season or a film that was matched online: its logo, artwork and summary, and the
/// cast of a season or a film. A folder without a match, or with online metadata off, has <see cref="TitlePageKind.None"/>.
/// </summary>
public sealed partial class TitlePageViewModel : ObservableObject
{
    /// <summary>How many people a film's page shows before the rest are asked for.</summary>
    public const int FirstPeople = 12;

    [ObservableProperty]
    public partial TitlePageKind Kind { get; set; }

    /// <summary>Gets whether <see cref="Kind"/> has been worked out, so the page knows what to leave out.</summary>
    [ObservableProperty]
    public partial bool IsKindKnown { get; set; }

    /// <summary>Gets whether <see cref="Details"/> may still come.</summary>
    [ObservableProperty]
    public partial bool IsLoadingDetails { get; set; }

    /// <summary>Gets the show's details, or null while they load and when they could not be.</summary>
    [ObservableProperty]
    public partial TitleDetails? Details { get; set; }

    [ObservableProperty]
    public partial CastState CastState { get; set; }

    /// <summary>Gets whether the page has a Cast tab: until the cast turns out to list nobody.</summary>
    [ObservableProperty]
    public partial bool HasCast { get; set; }

    /// <summary>Gets the language shown, or none for a cast without voices.</summary>
    [ObservableProperty]
    public partial VoiceLanguage Voice { get; set; }

    /// <summary>Gets whether there are voices in both languages to choose from.</summary>
    [ObservableProperty]
    public partial bool HasVoiceChoice { get; set; }

    /// <summary>Gets how many people are listed in the language shown.</summary>
    [ObservableProperty]
    public partial int ShownCount { get; set; }

    /// <summary>Gets how many parts the language shown leaves out.</summary>
    [ObservableProperty]
    public partial int MissingParts { get; set; }

    /// <summary>Gets the parts by size, without the sizes nobody has.</summary>
    public ObservableCollection<CastGroup> Groups { get; } = [];

    /// <summary>Gets the film the folder holds, or null.</summary>
    [ObservableProperty]
    public partial MediaViewModel? Film { get; set; }

    /// <summary>Gets a film's cast in the language shown, biggest parts first: the first few, or everyone.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<CastEntry> People { get; set; } = [];

    /// <summary>Gets whether <see cref="People"/> is everyone.</summary>
    [ObservableProperty]
    public partial bool ShowsEveryone { get; set; }

    /// <summary>Gets the show's name.</summary>
    public string Name { get; private set; } = string.Empty;

    /// <summary>Gets the season the folder is named for, or null.</summary>
    public int? Season { get; private set; }

    /// <summary>Gets whether a season's folder has a name of its own but no number, or a show's page has a part's details, so the logo alone would name the wrong thing.</summary>
    public bool HasOwnName { get; private set; }

    /// <summary>Gets how many seasons of the show are here, without its specials.</summary>
    [ObservableProperty]
    public partial int SeasonCount { get; set; }

    /// <summary>Gets how many episodes the season has here.</summary>
    [ObservableProperty]
    public partial int EpisodeCount { get; set; }

    /// <summary>Gets how many people the season has, whichever language is shown.</summary>
    [ObservableProperty]
    public partial int CastCount { get; set; }

    private readonly ITitleDetailsService _titleDetails;
    private readonly IShowTrackDefaultsStore _trackDefaults;
    private readonly LibraryContext _libraryContext;
    private readonly LibrarySettingsContext _librarySettings;
    private readonly ILogger<TitlePageViewModel> _logger;
    private readonly CancellationTokenSource _loading = new();
    private bool _hasLoaded;
    private TitleMatch? _match;
    private string _folderPath = string.Empty;
    private IReadOnlyList<CastCredit> _cast = [];

    public TitlePageViewModel(ITitleDetailsService titleDetails, IShowTrackDefaultsStore trackDefaults, LibraryContext libraryContext,
        LibrarySettingsContext librarySettings, ILogger<TitlePageViewModel> logger)
    {
        _titleDetails = titleDetails;
        _trackDefaults = trackDefaults;
        _libraryContext = libraryContext;
        _librarySettings = librarySettings;
        _logger = logger;
    }

    /// <summary>
    /// Works out what a folder is from the library and its match, without the network. Never throws: a page must open.
    /// </summary>
    /// <param name="folderPath">The folder, or null for a page that is not about one.</param>
    public async Task FindAsync(string? folderPath)
    {
        if (string.IsNullOrEmpty(folderPath))
        {
            IsKindKnown = true;
            return;
        }

        if (_libraryContext.IsLoadingVideos && !_loading.IsCancellationRequested)
        {
            // The list may be empty or partial, so the folder is looked at again once it is whole.
            _folderPath = folderPath;
            _libraryContext.PropertyChanged -= LibraryContext_OnPropertyChanged;
            _libraryContext.PropertyChanged += LibraryContext_OnPropertyChanged;
        }

        try
        {
            string prefix = Path.TrimEndingDirectorySeparator(folderPath) + Path.DirectorySeparatorChar;
            string folderName = Path.GetFileName(prefix.TrimEnd(Path.DirectorySeparatorChar));
            List<MediaViewModel> videos = _libraryContext.Videos.Videos
                .Where(video => video.Location.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).ToList();
            List<string> folders = videos.Select(video => video.Location[prefix.Length..].Split(Path.DirectorySeparatorChar))
                .Where(parts => parts.Length > 1).Select(parts => parts[0]).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            List<string> seasons = folders.Where(folder => IsSeasonOf(folderName, folder)).Select(folder => prefix + folder).ToList();
            int episodes = videos.Count(video => video.Location.IndexOf(Path.DirectorySeparatorChar, prefix.Length) < 0 && video.Described?.Kind == MediaNameKind.Episode);
            List<string> parts = seasons.Count > 0 || episodes > 0 ? [] : FindParts(folderName, prefix, videos);

            // Not from part of the list: the rest can hold a second film, or episodes.
            MediaViewModel? film = seasons.Count > 0 || _libraryContext.IsLoadingVideos ? null : FindFilm(prefix, videos);
            TitlePageKind kind = seasons.Count + parts.Count > 0 ? TitlePageKind.Show
                : episodes > 0 ? TitlePageKind.Season
                : film is not null ? TitlePageKind.Film : TitlePageKind.None;
            if (kind == TitlePageKind.None) return;

            TitleMatch? match = await _titleDetails.FindMatchAsync(folderPath, kind == TitlePageKind.Film);

            // A show whose own folder was never scanned is still known by its seasons.
            for (int i = 0; match is null && i < seasons.Count; i++) match = await _titleDetails.FindMatchAsync(seasons[i]);

            // Folders named for parts, not seasons, say which of a franchise's shows is meant. The folder's name alone does not.
            TitleMatch? part = null;
            for (int i = 0; match is not { IsPinned: true } && part is null && i < parts.Count; i++) part = await _titleDetails.FindMatchAsync(parts[i]);
            match = part ?? match;
            if (match is null) return;

            _match = match;
            _folderPath = folderPath;
            Season = kind == TitlePageKind.Season ? MediaNames.SeasonOf(folderName) : null;
            SeasonCount = seasons.Select(path => MediaNames.SeasonOf(Path.GetFileName(path))).Where(number => number > 0).Distinct().Count()
                + folders.Count(folder => MediaNames.SeasonOf(folder) is null && folder.Contains("final season", StringComparison.OrdinalIgnoreCase));
            EpisodeCount = episodes;
            Name = videos.Select(video => video.Described).FirstOrDefault(name => name is { Kind: MediaNameKind.Episode, Series.Length: > 0 })?.Series ?? match.Query;
            HasOwnName = part is not null || (kind == TitlePageKind.Season && Season is null && TrackDefaults.NameKey(folderName) != TrackDefaults.NameKey(Name));
            if (!_hasLoaded)
            {
                HasCast = kind != TitlePageKind.Show;
                IsLoadingDetails = true;
            }

            Film = kind == TitlePageKind.Film ? film : null;
            Kind = kind;
        }
        catch (Exception e)
        {
            // Type only: the message can hold the folder's path.
            _logger.LogError("Could not tell whether a folder is a show ({ExceptionType}).", e.GetType().Name);
        }
        finally
        {
            IsKindKnown = true;
        }
    }

    private async void LibraryContext_OnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(LibraryContext.IsLoadingVideos) || _libraryContext.IsLoadingVideos) return;
        _libraryContext.PropertyChanged -= LibraryContext_OnPropertyChanged;

        // The whole list is set just after this is raised.
        await Task.Yield();
        if (_loading.IsCancellationRequested) return;

        // Neither throws.
        await FindAsync(_folderPath);
        await LoadAsync();
    }

    /// <summary>
    /// Whether a folder is a season of the show its parent is named for: "Season 2" or "Kestrel Road S02" in "Kestrel
    /// Road". A folder that gathers different shows also holds folders named for seasons, and is not a show.
    /// </summary>
    private static bool IsSeasonOf(string show, string folder)
    {
        if (MediaNames.SeasonOf(folder) is null) return false;
        string name = TrackDefaults.NameKey(folder);
        string showName = TrackDefaults.NameKey(show);
        return name.Length == 0 || (showName.Length > 0 && name.StartsWith(showName, StringComparison.Ordinal));
    }

    /// <summary>
    /// The folders of a show whose parts have names instead of numbers, such as "Dusk" in "Kestrel Road". Their files carry
    /// the show's name, which sets them apart from the shows in a folder that only gathers them.
    /// </summary>
    private static List<string> FindParts(string show, string prefix, IEnumerable<MediaViewModel> videos)
    {
        string[] showName = MetadataMatchScorer.Words(TrackDefaults.CleanShowName(show));
        if (showName.Length == 0) return [];
        List<string> parts = videos
            .Where(video => video.Described?.Kind == MediaNameKind.Episode)
            .Select(video => video.Location[prefix.Length..].Split(Path.DirectorySeparatorChar))
            .Where(path => path.Length == 2 && !SeriesNameNormalizer.IsNonSeriesFolder(path[0])
                && MetadataMatchScorer.Words(path[1]).Take(showName.Length).SequenceEqual(showName))
            .Select(path => prefix + path[0]).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        // One word begins the names of many shows, so a folder called that with several others in it may only gather them.
        return showName.Length == 1 && parts.Count > 1 ? [] : parts;
    }

    /// <summary>
    /// The one film in a folder, or null. Two copies or discs of a film are one, and Extras beside it do not matter, but a
    /// folder with episodes further in gathers other things too.
    /// </summary>
    private static MediaViewModel? FindFilm(string prefix, List<MediaViewModel> videos)
    {
        if (videos.Any(video => video.Described?.Kind == MediaNameKind.Episode
            && !SeriesNameNormalizer.IsNonSeriesFolder(video.Location[prefix.Length..].Split(Path.DirectorySeparatorChar)[0]))) return null;
        List<MediaViewModel> films = videos
            .Where(video => video.Described?.Kind == MediaNameKind.Film && video.Location.IndexOf(Path.DirectorySeparatorChar, prefix.Length) < 0).ToList();
        return FilmFolders.FindShared(films.Select(film => film.Location)).Count > 0 ? null
            : films.OrderBy(film => Path.GetFileNameWithoutExtension(film.Location).EndsWith("sample", StringComparison.OrdinalIgnoreCase))
                .ThenBy(film => film.Location, StringComparer.OrdinalIgnoreCase).FirstOrDefault();
    }

    /// <summary>Loads what <see cref="Kind"/> calls for. Never throws.</summary>
    public async Task LoadAsync()
    {
        if (_match is not { } match || _hasLoaded || _loading.IsCancellationRequested) return;
        _hasLoaded = true;
        await Task.WhenAll(LoadDetailsAsync(match, _loading.Token), HasCast ? LoadCastAsync() : Task.CompletedTask);
    }

    /// <summary>Stops loading, as the page has been left.</summary>
    public void Stop()
    {
        _loading.Cancel();
        _libraryContext.PropertyChanged -= LibraryContext_OnPropertyChanged;
    }

    private async Task LoadDetailsAsync(TitleMatch match, CancellationToken ct)
    {
        try
        {
            TitleDetails? details = await _titleDetails.GetTitleAsync(match, ct);

            // A saved copy comes back even when the page has been left, and would start its pictures loading.
            ct.ThrowIfCancellationRequested();
            Details = details;
        }
        catch (OperationCanceledException)
        {
            // The page was left.
        }
        catch (Exception e)
        {
            _logger.LogError("Could not load a show's details ({ExceptionType}).", e.GetType().Name);
        }
        finally
        {
            IsLoadingDetails = false;
        }
    }

    /// <summary>Loads the cast, or tries again.</summary>
    [RelayCommand]
    private async Task LoadCastAsync()
    {
        if (_match is not { } match) return;
        CastState = CastState.Loading;
        try
        {
            if (await _titleDetails.GetCastAsync(match, _loading.Token) is not { } cast)
            {
                CastState = CastState.Failed;
                return;
            }

            VoiceLanguage preferred = await GetPreferredVoiceAsync();
            ShowCast(cast, preferred);
        }
        catch (OperationCanceledException)
        {
            // The page was left.
        }
        catch (Exception e)
        {
            _logger.LogError("Could not load a cast ({ExceptionType}).", e.GetType().Name);
            CastState = CastState.Failed;
        }
    }

    /// <summary>The language the show's audio is set to, or Japanese, which every voiced cast has.</summary>
    private async Task<VoiceLanguage> GetPreferredVoiceAsync()
    {
        HashSet<string> roots = new(_libraryContext.VideosStorageLibrary?.Folders.Select(folder => folder.Path) ?? [], StringComparer.OrdinalIgnoreCase);

        // Any name does for the file: only the folders above it are read.
        return ShowFolders.Locate(Path.Combine(_folderPath, "episode"), roots, MediaNames.MaxFolderDepth) is { } show
            && TrackDefaults.Find(show, await _trackDefaults.ListShowTrackDefaultsAsync(), TrackKind.Audio) is { } audio
            && audio.Preference.LanguageTag.StartsWith("en", StringComparison.OrdinalIgnoreCase)
                ? VoiceLanguage.English
                : VoiceLanguage.Japanese;
    }

    private void ShowCast(IReadOnlyList<CastCredit> cast, VoiceLanguage preferred)
    {
        _cast = cast;
        List<VoiceLanguage> voices = cast.Select(credit => credit.Voice).Distinct().ToList();
        HasVoiceChoice = voices.Count > 1;
        CastCount = voices.Count == 0 ? 0 : voices.Max(voice => cast.Count(credit => credit.Voice == voice));
        Groups.Clear();
        foreach (CastRole role in Enum.GetValues<CastRole>())
        {
            if (cast.Any(credit => credit.Role == role)) Groups.Add(new CastGroup(role, _librarySettings.IsCastGroupCollapsed(role)));
        }

        Voice = voices.Contains(preferred) ? preferred : voices.FirstOrDefault();
        ShowVoice();
        HasCast = cast.Count > 0;
        CastState = CastState.Loaded;
    }

    /// <summary>Lists the voices in another language. The parts keep their order.</summary>
    [RelayCommand]
    private void ChooseVoice(VoiceLanguage voice)
    {
        if (voice == Voice) return;
        Voice = voice;
        ShowVoice();
    }

    private void ShowVoice()
    {
        ILookup<CastRole, CastCredit> shown = _cast.Where(credit => credit.Voice == Voice).ToLookup(credit => credit.Role);
        foreach (CastGroup group in Groups)
        {
            group.Entries = shown[group.Role].Select(credit => new CastEntry(credit, GetInitials(credit.Name))).ToList();
        }

        ShowPeople();
        ShownCount = shown.Sum(group => group.Count());
        MissingParts = _cast.Select(credit => credit.Part).Distinct().Count() - shown.SelectMany(group => group).Select(credit => credit.Part).Distinct().Count();
    }

    private void ShowPeople()
    {
        if (Kind != TitlePageKind.Film) return;
        IEnumerable<CastEntry> everyone = Groups.SelectMany(group => group.Entries);
        // A list, not [..]: ItemsRepeater cannot read the type a collection expression makes in a trimmed build.
        People = (ShowsEveryone ? everyone : everyone.Take(FirstPeople)).ToList();
    }

    /// <summary>Shows everyone in a film, or only the biggest parts again.</summary>
    [RelayCommand]
    private void ToggleEveryone()
    {
        ShowsEveryone = !ShowsEveryone;
        ShowPeople();
    }

    /// <summary>Opens or closes a group here and on every other cast.</summary>
    public void ToggleGroup(CastGroup group)
    {
        group.IsCollapsed = !group.IsCollapsed;
        _librarySettings.SetCastGroupCollapsed(group.Role, group.IsCollapsed);
    }

    /// <summary>The first letters of the first and last names, whole characters even where one takes two code units.</summary>
    internal static string GetInitials(string name)
    {
        string[] words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return string.Empty;
        string first = StringInfo.GetNextTextElement(words[0]);
        return (words.Length == 1 ? first : first + StringInfo.GetNextTextElement(words[^1])).ToUpper(CultureInfo.CurrentCulture);
    }
}
