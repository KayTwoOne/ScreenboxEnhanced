using System;
using System.Buffers;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using Screenbox.Core.Common;
using Screenbox.Core.Models;

namespace Screenbox.Core.Helpers;

/// <summary>The words Discord shows that come from the app's strings. The view layer supplies them.</summary>
/// <param name="Film">The second line for a film.</param>
/// <param name="Extra">The second line for an opening, ending, trailer or other extra.</param>
/// <param name="Playing">The small image's text while playing.</param>
/// <param name="Paused">The small image's text while paused.</param>
/// <param name="PausedAt">Turns a position such as 11:20 into the second line while paused.</param>
/// <param name="Music">The second line while music plays.</param>
/// <param name="Browsing">The first line while nothing is playing.</param>
public sealed record DiscordActivityLabels(
    string Film, string Extra, string Playing, string Paused, Func<string, string> PausedAt, string Music, string Browsing);

/// <summary>Where a file sits, and what the user has said about its folders.</summary>
/// <param name="FileName">The file's name, with its extension.</param>
/// <param name="Folders">The folders above the file, nearest first, up to but not including the library folder.</param>
/// <param name="IsInLibrary">True when the file is inside a library folder.</param>
/// <param name="CustomTitle">The series folder's custom title, if it has one.</param>
/// <param name="PosterUrl">The web address of the poster, when it came from the web.</param>
/// <param name="IsMusic">True for music, which is described by its file name alone.</param>
/// <param name="TitleTag">A song's title tag, used only when its file name is a dash name.</param>
public sealed record DiscordMediaSource(
    string FileName, IReadOnlyList<string> Folders, bool IsInLibrary, string? CustomTitle, string? PosterUrl, bool IsMusic = false,
    string? TitleTag = null);

/// <summary>What is playing.</summary>
/// <param name="IsPlaying">True while playing, false while paused.</param>
/// <param name="Position">Where playback is.</param>
/// <param name="Length">How long the file is, or zero while that is not known.</param>
public readonly record struct DiscordPlayback(bool IsPlaying, TimeSpan Position, TimeSpan Length);

/// <summary>One activity, as Discord shows it.</summary>
/// <param name="Details">The first line.</param>
/// <param name="State">The second line, if any.</param>
/// <param name="Start">When playback started, in Unix milliseconds, while playing.</param>
/// <param name="End">When playback will end, in Unix milliseconds, while playing and the length is known.</param>
/// <param name="LargeImage">The poster's web address, or the Discord application's own image key.</param>
/// <param name="LargeText">The large image's text.</param>
/// <param name="SmallImage">The play or pause image key, or none while browsing.</param>
/// <param name="SmallText">The small image's text.</param>
/// <param name="Type">Discord's activity type: 3 Watching, 2 Listening, 0 Playing.</param>
public sealed record DiscordActivity(
    string Details, string? State, long? Start, long? End, string LargeImage, string? LargeText, string? SmallImage, string? SmallText,
    int Type = DiscordActivityBuilder.WatchingType);

/// <summary>
/// Decides what Discord shows for a file. Pure logic with no I/O, so every rule can be checked without Discord.
/// </summary>
public static partial class DiscordActivityBuilder
{
    /// <summary>The most characters Discord takes in any text.</summary>
    public const int MaxTextLength = 128;

    /// <summary>The Discord application's own image, shown when no poster has a web address.</summary>
    public const string FallbackImage = "screenbox";

    // Discord refuses an image address longer than this.
    private const int MaxImageLength = 256;

    // Discord refuses a text shorter than 2 characters. A blank Braille cell pads one without showing.
    private const char Padding = '⠀';

    /// <summary>Discord's Watching activity type.</summary>
    public const int WatchingType = 3;

    /// <summary>Discord's Listening activity type.</summary>
    public const int ListeningType = 2;

    /// <summary>Discord's general activity type, shown as Playing, used while browsing.</summary>
    public const int PlayingType = 0;

    [GeneratedRegex(@"^\s*Season\s*(\d{1,2})\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BareSeasonFolderRegex();

    // Bracketed tags, and parentheses holding only a year or a release note. "(feat. ...)" and the like stay.
    [GeneratedRegex(@"\[[^\]]*\]|\{[^}]*\}|\(\s*(?:\d{4}|official(?:\s+music)?\s+(?:audio|video)|lyrics?(?:\s+video)?|audio|visuali[sz]er|hd|hq)\s*\)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TrackTagRegex();

    // Formats in capitals only, so a title word such as "Web" stays; bitrates, bit depths and sample rates in any case.
    [GeneratedRegex(@"\b(?:FLAC|MP3|AAC|ALAC|OPUS|OGG|WAV|WEB|CD|V0|Hi-Res)\b|(?i:\b\d{2,4}\s?kbps\b|\b\d{2}[\s-]?bit\b|\b\d{2,3}(?:\.\d)?\s?khz\b)", RegexOptions.CultureInvariant)]
    private static partial Regex TrackFormatRegex();

    // Parentheses or brackets left empty once the formats inside them are gone.
    [GeneratedRegex(@"\(\s*\)|\[\s*\]", RegexOptions.CultureInvariant)]
    private static partial Regex EmptyBracketsRegex();

    // Three or more words joined by dashes with no spaces: a download's address rather than a title. "Ada-Vale" is not one.
    [GeneratedRegex(@"^[\p{L}\p{N}']+(?:-[\p{L}\p{N}']+){2,}$", RegexOptions.CultureInvariant)]
    private static partial Regex DashSlugRegex();

    // Effects added to a recording. Remix and acoustic are other recordings, so they are not here.
    private const string Effects = @"slowed(?:\s*(?:\+|&|and)?\s*reverb(?:ed)?)?|reverb(?:ed)?|sped\s+up|speed\s+up|nightcore|bass\s*boosted|8d(?:\s+audio)?";

    // An effect in brackets anywhere, or a run of them at the end after a space or a dash. "Speed Up" alone stays.
    [GeneratedRegex(@"[(\[]\s*(?:" + Effects + @")\s*[)\]]|(?:\s*-\s*|\s+)(?:" + Effects + @")(?:\s+(?:" + Effects + @"))*\s*$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TrackEffectRegex();

    // A track number: zero-padded ("03 "), dotted or dashed ("3. ", "3 - "), or disc-track ("1-07 "). "99 Luftballons" keeps its number.
    [GeneratedRegex(@"^\s*(?:\d{1,2}-\d{1,3}\s+|0\d{1,2}\s*(?:[.\-]\s*)?|\d{1,3}\s*(?:\.|\s-)\s*)", RegexOptions.CultureInvariant)]
    private static partial Regex TrackNumberRegex();

    /// <summary>Builds the activity for a file.</summary>
    /// <param name="source">The file and its folders.</param>
    /// <param name="playback">Whether it is playing, and where.</param>
    /// <param name="showArtwork">Whether the poster's web address may be sent.</param>
    /// <param name="showEpisodeTitle">Whether the episode's own title may be sent.</param>
    /// <param name="labels">The app's words.</param>
    /// <param name="now">The time now, which the timestamps count from.</param>
    public static DiscordActivity Build(
        DiscordMediaSource source, DiscordPlayback playback, bool showArtwork, bool showEpisodeTitle,
        DiscordActivityLabels labels, DateTimeOffset now)
    {
        Description description = Describe(source);

        string? state = playback.IsPlaying
            ? description.Kind switch
            {
                MediaKind.Film => labels.Film,
                MediaKind.Extra => labels.Extra,
                _ => showEpisodeTitle ? description.EpisodeTitle : null
            }
            : labels.PausedAt(Humanizer.ToDuration(playback.Position));

        (long? start, long? end) = Timestamps(playback, now);
        string largeImage = showArtwork && IsUsableImage(source.PosterUrl) ? source.PosterUrl! : FallbackImage;

        return new DiscordActivity(
            FitText(description.Details) ?? new string(Padding, 2),
            FitText(state),
            start,
            end,
            largeImage,
            FitText(description.Series),
            playback.IsPlaying ? "play" : "pause",
            FitText(playback.IsPlaying ? labels.Playing : labels.Paused) ?? string.Empty);
    }

    /// <summary>Builds the Listening activity for a music file, named by its cleaned file name.</summary>
    public static DiscordActivity BuildMusic(string fileName, DiscordPlayback playback, DiscordActivityLabels labels, DateTimeOffset now,
        string? titleTag = null)
    {
        (long? start, long? end) = Timestamps(playback, now);
        return new DiscordActivity(
            FitText(CleanTrackName(fileName, titleTag)) ?? new string(Padding, 2),
            FitText(playback.IsPlaying ? labels.Music : labels.PausedAt(Humanizer.ToDuration(playback.Position))),
            start,
            end,
            FallbackImage,
            null,
            playback.IsPlaying ? "play" : "pause",
            FitText(playback.IsPlaying ? labels.Playing : labels.Paused),
            ListeningType);
    }

    /// <summary>Builds the resting activity shown while nothing is playing or paused.</summary>
    /// <param name="labels">The app's words.</param>
    /// <param name="since">When browsing began, which Discord counts the time from.</param>
    public static DiscordActivity BuildBrowsing(DiscordActivityLabels labels, DateTimeOffset since) => new(
        FitText(labels.Browsing) ?? new string(Padding, 2),
        null,
        since.ToUnixTimeSeconds() * 1000,
        null,
        FallbackImage,
        null,
        null,
        null,
        PlayingType);

    /// <summary>
    /// A music file's name without its track number, bracketed tags, release notes such as (Official Audio), years,
    /// formats, bitrates or effects such as (Slowed + Reverb). An artist written in the name stays. A dash name such as
    /// <c>glass-weather-northfold</c> gives way to the title tag, or else becomes words. Falls back to the plain name if
    /// nothing is left.
    /// </summary>
    /// <param name="fileName">The file's name.</param>
    /// <param name="titleTag">The song's title tag, used only for a dash name.</param>
    public static string CleanTrackName(string fileName, string? titleTag = null)
    {
        string name = System.IO.Path.GetFileNameWithoutExtension(fileName).Replace('_', ' ');
        if (DashSlugRegex().IsMatch(name))
        {
            // A tag that repeats the dash name says nothing new.
            string tag = titleTag?.Trim() ?? string.Empty;
            if (tag.Length > 0 && !string.Equals(tag, name, StringComparison.OrdinalIgnoreCase)) return CleanName(tag);

            name = string.Join(' ', name.Split('-').Select(word => char.ToUpperInvariant(word[0]) + word[1..]));
        }

        return CleanName(name);
    }

    private static string CleanName(string name)
    {
        string clean = TrackNumberRegex().Replace(name, string.Empty);
        clean = TrackTagRegex().Replace(clean, " ");
        clean = TrackEffectRegex().Replace(clean, " ");
        clean = TrackFormatRegex().Replace(clean, " ");
        clean = EmptyBracketsRegex().Replace(clean, " ");
        clean = string.Join(' ', clean.Split(' ', StringSplitOptions.RemoveEmptyEntries)).Trim(' ', '-', '–');
        return clean.Length > 0 ? clean : name.Trim();
    }

    /// <summary>Writes the activity as Discord's activity object, on one line.</summary>
    public static string ToJson(DiscordActivity activity) => Write(writer => WriteActivity(writer, activity));

    /// <summary>Writes the SET_ACTIVITY command that shows an activity, or clears it when there is none.</summary>
    /// <param name="activityJson">The activity, as <see cref="ToJson"/> wrote it, or null to clear it.</param>
    /// <param name="processId">The app's process, which Discord ties the activity to.</param>
    /// <param name="nonce">A value unique to this command.</param>
    public static string ToCommand(string? activityJson, int processId, string nonce) => Write(writer =>
    {
        writer.WriteStartObject();
        writer.WriteString("cmd", "SET_ACTIVITY");
        writer.WriteStartObject("args");
        writer.WriteNumber("pid", processId);
        if (activityJson is not null)
        {
            writer.WritePropertyName("activity");
            writer.WriteRawValue(activityJson, skipInputValidation: true);
        }

        writer.WriteEndObject();
        writer.WriteString("nonce", nonce);
        writer.WriteEndObject();
    });

    /// <summary>
    /// Finds the folder that names the series: the nearest one that is not a season or extras folder, so a file in
    /// <c>Show\Season 1\Extras</c> belongs to <c>Show</c>.
    /// </summary>
    /// <param name="folders">The folders above the file, nearest first.</param>
    /// <returns>The folder's index, or -1 when every folder is a season or extras folder.</returns>
    public static int FindSeriesFolder(IReadOnlyList<string> folders)
    {
        for (int i = 0; i < folders.Count; i++)
        {
            if (!HomeHeroChooser.IsSeasonOrSpecialsFolder(folders[i])) return i;
        }

        return -1;
    }

    private static Description Describe(DiscordMediaSource source)
    {
        IReadOnlyList<string> folders = source.Folders;
        EpisodeInfo episode = EpisodeInfoParser.Parse(source.FileName, folders.Count > 0 ? folders[0] : null);
        int seriesIndex = FindSeriesFolder(folders);

        // "Attack on Titan Season 2" names the series "Attack on Titan". A custom title is the user's own word, kept whole.
        string? folderSeries = seriesIndex < 0 ? null
            : source.IsInLibrary ? NonEmpty(source.CustomTitle) ?? NonEmpty(SeriesNameNormalizer.Normalize(folders[seriesIndex]))
            : NonEmpty(SeriesNameNormalizer.Normalize(folders[seriesIndex]));
        string clean = EpisodeInfoParser.CleanTitle(source.FileName);

        // An opening in Show\NCOP & NCED\Season 1 is an extra even though its own folder is a season folder.
        bool inExtrasFolder = false;
        for (int i = 0; i < (seriesIndex < 0 ? folders.Count : seriesIndex); i++)
        {
            inExtrasFolder |= SeriesNameNormalizer.IsNonSeriesFolder(folders[i]);
        }

        // An extra is never numbered as an episode of its series: "Mini - S01E01" in Extras is not episode 1.
        // An OVA numbered in a folder of its own, such as Show OVA\Show OVA - 01, is an episode of that folder.
        // A file numbered S00E02 is a numbered special of the series, wherever it sits, so it keeps its number.
        bool isNumberedSpecial = episode.Season == 0 && episode.Episode is not null;
        if (!isNumberedSpecial && (inExtrasFolder || (episode.IsSpecial && episode.Episode is null)))
        {
            string? series = source.IsInLibrary ? folderSeries : null;
            string label = series is null ? clean : WithoutSeriesName(clean, series);
            string details = series is null ? label : label.Length == 0 ? series : $"{series} - {label}";
            return new Description(MediaKind.Extra, details, series ?? label, null);
        }

        if (episode.Episode is not { } number)
        {
            // A custom title wins. A film alone in a folder directly inside a library folder takes that folder's name,
            // which the owner chose: a file title is often romaji or a release name. Deeper folders, such as
            // Show\Movies, hold several films, so those keep their file titles.
            string? ownFolder = source.IsInLibrary && folders.Count == 1 && seriesIndex == 0 ? folderSeries : null;
            string film = (source.IsInLibrary ? NonEmpty(source.CustomTitle) : null) ?? ownFolder ?? clean;
            return new Description(MediaKind.Film, film, film, null);
        }

        // A file with no name of its own, such as Show\Season 2\Episode 4.mkv, takes its season from its folder. A file
        // that names its show keeps its own numbering, which is often counted across seasons: Season 2\Show - 25.mkv.
        string? fileSeries = NonEmpty(EpisodeInfoParser.ParseShowName(source.FileName));
        int? seasonNumber = episode.Season;
        if (seasonNumber is null && fileSeries is null && folders.Count > 0
            && BareSeasonFolderRegex().Match(folders[0]) is { Success: true } seasonFolder)
        {
            seasonNumber = int.Parse(seasonFolder.Groups[1].Value, CultureInfo.InvariantCulture);
        }

        string figure = seasonNumber is { } season
            ? $"S{season.ToString("00", CultureInfo.InvariantCulture)}E{number.ToString("00", CultureInfo.InvariantCulture)}"
            : $"E{number.ToString("00", CultureInfo.InvariantCulture)}";

        // Outside the library the file names the series, and the folder only when the file does not: "Episode 4.mkv".
        string? name = source.IsInLibrary ? folderSeries ?? fileSeries : fileSeries ?? folderSeries;
        return new Description(MediaKind.Episode, name is null ? figure : $"{name} - {figure}", name, episode.Title);
    }

    /// <summary>
    /// Drops the series' own name from the front of an extra's title, so "Show - NCED 01" under Show reads "NCED 01".
    /// Only a name the series contains is dropped: "Show Mini - S01E01" keeps "Show Mini", which is a show of its own.
    /// </summary>
    private static string WithoutSeriesName(string title, string series)
    {
        int separator = title.IndexOf(" - ", StringComparison.Ordinal);
        string first = separator < 0 ? title : title[..separator];
        string key = Key(SeriesNameNormalizer.Normalize(first));
        if (key.Length == 0 || !Key(series).Contains(key, StringComparison.Ordinal)) return title;
        return separator < 0 ? string.Empty : title[(separator + 3)..];
    }

    // Letters and digits only, lower case, so "Dandadan" and "Dan Da Dan" are the same name.
    private static string Key(string name)
    {
        StringBuilder key = new(name.Length);
        foreach (char c in name)
        {
            if (char.IsLetterOrDigit(c)) key.Append(char.ToLowerInvariant(c));
        }

        return key.ToString();
    }

    private static bool IsUsableImage(string? url) =>
        url is { Length: > 0 and <= MaxImageLength }
        && Uri.TryCreate(url, UriKind.Absolute, out Uri? uri)
        && uri.Scheme == Uri.UriSchemeHttps;

    /// <summary>Trims a text to Discord's limit, pads one that is a single character, and drops an empty one.</summary>
    private static string? FitText(string? text)
    {
        text = text?.Trim();
        if (string.IsNullOrEmpty(text)) return null;
        if (text.Length == 1) return text + Padding;
        if (text.Length <= MaxTextLength) return text;

        // Never cut between the two halves of a character outside the Basic Multilingual Plane.
        int cut = char.IsHighSurrogate(text[MaxTextLength - 1]) ? MaxTextLength - 1 : MaxTextLength;
        return text[..cut].TrimEnd();
    }

    private static string? NonEmpty(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    /// <summary>Start and end in Unix milliseconds while playing; none while paused.</summary>
    private static (long? Start, long? End) Timestamps(DiscordPlayback playback, DateTimeOffset now)
    {
        if (!playback.IsPlaying) return (null, null);

        // Whole seconds, so the same moment described twice compares equal and is not sent again.
        long startSeconds = (now - playback.Position).ToUnixTimeSeconds();
        long? end = playback.Length > TimeSpan.Zero ? (startSeconds + (long)playback.Length.TotalSeconds) * 1000 : null;
        return (startSeconds * 1000, end);
    }

    private static void WriteActivity(Utf8JsonWriter writer, DiscordActivity activity)
    {
        writer.WriteStartObject();
        writer.WriteNumber("type", activity.Type);
        writer.WriteString("details", activity.Details);
        if (activity.State is not null) writer.WriteString("state", activity.State);
        if (activity.Start is { } start)
        {
            writer.WriteStartObject("timestamps");
            writer.WriteNumber("start", start);
            if (activity.End is { } end) writer.WriteNumber("end", end);
            writer.WriteEndObject();
        }

        writer.WriteStartObject("assets");
        writer.WriteString("large_image", activity.LargeImage);
        if (activity.LargeText is not null) writer.WriteString("large_text", activity.LargeText);
        if (activity.SmallImage is not null) writer.WriteString("small_image", activity.SmallImage);
        if (activity.SmallText is not null) writer.WriteString("small_text", activity.SmallText);
        writer.WriteEndObject();
        writer.WriteEndObject();
    }

    private static string Write(Action<Utf8JsonWriter> write)
    {
        ArrayBufferWriter<byte> buffer = new();

        // Only control characters and quotes are escaped, so Japanese titles stay readable in the helper's log.
        using (Utf8JsonWriter writer = new(buffer, new JsonWriterOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
        {
            write(writer);
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    private enum MediaKind
    {
        Episode,
        Film,
        Extra
    }

    private readonly record struct Description(MediaKind Kind, string Details, string? Series, string? EpisodeTitle);
}
