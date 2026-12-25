using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Screenbox.Core.Contexts;
using Screenbox.Core.Enums;
using Screenbox.Core.Helpers;
using Screenbox.Core.Messages;
using Screenbox.Core.MediaSources;
using Screenbox.Core.Models;
using Screenbox.Core.Playback;
using Screenbox.Core.Services;
using Windows.ApplicationModel.ExtendedExecution;
using Windows.Media.Core;
using Windows.Storage;
using Windows.Storage.Streams;
using AudioTrack = Screenbox.Core.Playback.AudioTrack;

namespace Screenbox.Core.ViewModels;

/// <summary>Marks a stretch of the playing video and saves it as a copy, as an MP4 that starts on the mark, or as a GIF.</summary>
public sealed partial class ClipViewModel : ObservableRecipient
{
    // Files the writers can copy without re-encoding: Matroska, and MP4.
    private static readonly string[] ClipFileTypes = [".mkv", ".webm", ".mp4", ".m4v"];
    private static readonly string[] Mp4FileTypes = [".mp4", ".m4v"];

    private static readonly TimeSpan GifRunUp = TimeSpan.FromSeconds(5);

    private const int ReadBufferSize = 128 * 1024;

    private readonly PlayerContext _playerContext;
    private readonly PlayQueueContext _playQueue;
    private readonly IFilesService _filesService;
    private readonly UpdateContext _updates;
    private StorageFile? _source;
    private ISingleSelectMediaTrackList<AudioTrack>? _audioTracks;
    private ISubtitleTrackList? _subtitleTracks;
    private CancellationTokenSource? _saving;

    public ClipViewModel(PlayerContext playerContext, PlayQueueContext playQueue, IFilesService filesService, UpdateContext updates)
    {
        _playerContext = playerContext;
        _playQueue = playQueue;
        _filesService = filesService;
        _updates = updates;
        _playQueue.PropertyChanged += PlayQueueOnPropertyChanged;
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanMark), nameof(CanSave))]
    public partial bool IsClipping { get; set; }

    /// <summary>Where the clip starts: when the frame on screen as Mark in was pressed appeared.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSave), nameof(HasMarkIn))]
    public partial TimeSpan? MarkIn { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSave))]
    public partial TimeSpan? MarkOut { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanMark), nameof(CanSave))]
    public partial bool IsSaving { get; set; }

    partial void OnIsSavingChanged(bool value) => _playerContext.IsSavingClip = value;

    /// <summary>Why this file cannot be clipped, or null.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanMark), nameof(CanSave))]
    public partial ClipOutcome? Problem { get; set; }

    /// <summary>"Dolby" or "DTS" when the playing audio is silent in many other apps, or null.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLimitedAudio))]
    public partial string? LimitedAudio { get; set; }

    /// <summary>Whether to re-encode the audio as stereo AAC so the clip plays everywhere. Kept for the session.</summary>
    [ObservableProperty] public partial bool ConvertAudio { get; set; }

    public bool HasLimitedAudio => LimitedAudio is not null;

    /// <summary>Whether the clip has an audio track, which can always be converted for sharing.</summary>
    [ObservableProperty] public partial bool HasAudio { get; set; }

    /// <summary>Whether the chosen subtitles come from a file of their own, which the clip cannot include.</summary>
    [ObservableProperty] public partial bool HasSeparateSubtitles { get; set; }

    /// <summary>The name of the file being saved.</summary>
    [ObservableProperty] public partial string SavingName { get; set; } = string.Empty;

    public static int MaxGifSeconds => (int)ClipGifWriter.MaxLength.TotalSeconds;

    /// <summary>What the save dialog calls a GIF, set by the view.</summary>
    public string GifTypeName { get; set; } = "GIF";

    /// <summary>What the save dialog calls a copy in the video's own Matroska format, given its name, set by the view.</summary>
    public Func<string, string> MatroskaTypeName { get; set; } = type => type;

    // For the view: x:Bind does not pass on a nullable value that becomes null.
    public bool HasMarkIn => MarkIn is not null;

    public bool CanMark => IsClipping && Problem is null && !IsSaving;

    public bool CanSave => CanMark && MarkIn is { } start && MarkOut is { } end && end > start;

    private IMediaPlayer? MediaPlayer => _playerContext.MediaPlayer;

    /// <summary>Starts clipping with Mark in at the playhead.</summary>
    [RelayCommand]
    private async Task StartAsync()
    {
        if (IsClipping) return;
        IsClipping = true;
        StorageFile? source = await ResolveSourceAsync();

        // Cancelled, or the video changed, while the file was being found.
        if (!IsClipping) return;
        _source = source;
        if (source is null)
        {
            Problem = ClipOutcome.NotSupported;
            return;
        }

        WatchAudioTracks(MediaPlayer?.PlaybackItem?.AudioTracks);
        WatchSubtitleTracks(MediaPlayer?.PlaybackItem?.SubtitleTracks);
        try
        {
            await UpdateLimitedAudioAsync();
        }
        catch (Exception)
        {
            // A damaged file, or one that has gone. Marking reads the same file and says so.
        }

        // Cancelled, or the video changed, while the file was being read. Marking now would start clipping again.
        if (!ReferenceEquals(source, _source)) return;
        await SetMarkInAsync();
    }

    /// <summary>Follows the audio tracks of the video being clipped, or of none when <paramref name="tracks"/> is null.</summary>
    private void WatchAudioTracks(ISingleSelectMediaTrackList<AudioTrack>? tracks)
    {
        if (_audioTracks is not null) _audioTracks.SelectedIndexChanged -= AudioTracksOnSelectedIndexChanged;
        _audioTracks = tracks;
        if (_audioTracks is not null) _audioTracks.SelectedIndexChanged += AudioTracksOnSelectedIndexChanged;
    }

    /// <summary>Follows the subtitle tracks of the video being clipped, or of none when <paramref name="tracks"/> is null.</summary>
    private void WatchSubtitleTracks(ISubtitleTrackList? tracks)
    {
        if (_subtitleTracks is not null) _subtitleTracks.SelectedIndexChanged -= SubtitleTracksOnSelectedIndexChanged;
        _subtitleTracks = tracks;
        if (_subtitleTracks is not null) _subtitleTracks.SelectedIndexChanged += SubtitleTracksOnSelectedIndexChanged;
        UpdateSeparateSubtitles();
    }

    private void SubtitleTracksOnSelectedIndexChanged(ISingleSelectMediaTrackList sender, object? args) => UpdateSeparateSubtitles();

    private void UpdateSeparateSubtitles() =>
        HasSeparateSubtitles = _subtitleTracks is { SelectedIndex: >= 0 and var index } tracks && index < tracks.Count
            && tracks[index].EmbeddedInfo is null;

    private async void AudioTracksOnSelectedIndexChanged(ISingleSelectMediaTrackList sender, object? args)
    {
        try
        {
            await UpdateLimitedAudioAsync();
        }
        catch (Exception)
        {
            // async void: an exception escaping here ends the process. Saving reads the same file and reports it.
        }
    }

    private async Task UpdateLimitedAudioAsync()
    {
        if (_source is not { } file) return;
        int? selected = _audioTracks?.SelectedIndex;
        var (audioOf, _, audioPosition) = SelectedTracks();
        var (hasAudio, limited) = await Task.Run(async () =>
        {
            using Stream stream = await OpenAsync(file);
            if (IsMp4(file)) return (audioPosition is not null, ClipTracks.LimitedAudioName(audioPosition is { } p ? Mp4ClipWriter.AudioCodec(stream, p) : null));
            MatroskaHeader? header = MatroskaSubtitleReader.ReadHeader(stream);
            ulong? number = header is null ? null : audioOf(header);
            return (number is not null, ClipTracks.LimitedAudioName(header?.Tracks.FirstOrDefault(t => t.Number == number)?.CodecId));
        });

        // Another video or track may have been chosen while this one was read.
        if (!ReferenceEquals(file, _source) || _audioTracks?.SelectedIndex != selected) return;
        HasAudio = hasAudio;
        LimitedAudio = limited;
    }

    /// <summary>Moves Mark in to the playhead, or starts clipping.</summary>
    [RelayCommand]
    private async Task SetMarkInAsync()
    {
        if (!IsClipping)
        {
            await StartAsync();
            return;
        }

        if (!CanMark || _source is not { } source || MediaPlayer is not { } player) return;
        TimeSpan at = player.ExactPosition;
        TimeSpan? start = null;
        try
        {
            start = await Task.Run(async () =>
            {
                using Stream stream = await OpenAsync(source);
                return IsMp4(source) ? Mp4ClipWriter.FindFrame(stream, at) : MatroskaClipWriter.FindFrame(stream, at);
            });
        }
        catch (Exception)
        {
            // A damaged file can still play. An exception leaving a command ends the process, so it counts as one that can't be cut.
        }

        if (!ReferenceEquals(source, _source)) return;
        if (start is null)
        {
            Problem = ClipOutcome.CannotCut;
            return;
        }

        MarkIn = start;
        if (MarkOut <= start) MarkOut = null;
    }

    [RelayCommand]
    private void SetMarkOut()
    {
        if (!CanMark || MediaPlayer is not { } player) return;
        MarkOut = player.ExactPosition;

        // The newer mark wins, as in SetMarkInAsync.
        if (MarkIn > MarkOut) MarkIn = null;
    }

    /// <summary>Asks where to save the clip, then copies the marked stretch there.</summary>
    [RelayCommand]
    private async Task SaveAsync()
    {
        if (!CanSave || _source is not { } source || MarkIn is not { } start || MarkOut is not { } end) return;

        // The update is about to close the app.
        if (_updates.State is UpdateState.Installing) return;

        string type = source.FileType.ToLowerInvariant();
        bool fromMp4 = IsMp4(source);
        bool convert = ConvertAudio && HasAudio;
        string name = SafeFileName($"{_playQueue.CurrentItem?.Media.Name ?? source.DisplayName}, {(int)start.TotalMinutes}m{start.Seconds:00}s");

        // Read before the dialog opens: the video goes on playing behind it, and the next one has other tracks.
        var (audio, subtitle, audioPosition) = SelectedTracks();
        StorageFile? target = null;

        // From here on an update waits, or it could close the app under the dialog.
        _playerContext.IsSavingClip = true;
        try
        {
            // The first type is the default. MP4 starts on the mark and shows up in chats, so it leads whenever it can hold the clip.
            Dictionary<string, IList<string>> types = [];
            if (fromMp4)
            {
                types[type.TrimStart('.').ToUpperInvariant()] = [type];
            }
            else if (convert)
            {
                types["MP4"] = [".mp4"];
            }
            else
            {
                bool mp4First = await CanBecomeMp4Async(source, audio);
                if (mp4First) types["MP4"] = [".mp4"];
                types[MatroskaTypeName(type.TrimStart('.').ToUpperInvariant())] = [type];
                if (!mp4First) types["MP4"] = [".mp4"];
            }

            types[GifTypeName] = [".gif"];
            target = await _filesService.PickSaveFileAsync(name, types);
        }
        finally
        {
            if (target is null) _playerContext.IsSavingClip = false;
        }

        if (target is null) return;

        // The video being played is never replaced: that would lose everything outside the marks.
        if (string.Equals(source.Path, target.Path, StringComparison.OrdinalIgnoreCase) || source.IsEqual(target))
        {
            _playerContext.IsSavingClip = false;
            Messenger.Send(new NotificationMessage(NotificationLevel.Error, NotificationKind.ClipOverSource));
            return;
        }

        bool toMp4 = IsMp4(target), toGif = string.Equals(target.FileType, ".gif", StringComparison.OrdinalIgnoreCase);
        using CancellationTokenSource saving = new();
        _saving = saving;
        SavingName = target.Name;
        IsSaving = true;
        ClipOutcome outcome;
        TimeSpan savedFrom = start;

        // The picker makes an empty file for a new name. Anything else was the user's already, so a failed save must leave it alone.
        bool isNew = false;
        try
        {
            isNew = (await target.GetBasicPropertiesAsync()).Size == 0;

            // The marks are shown to a tenth of a second, so one that reads as the longest is allowed.
            if (toGif && end - start >= ClipGifWriter.MaxLength + TimeSpan.FromSeconds(0.1))
            {
                if (isNew) await TryDeleteAsync(target);
                IsSaving = false;
                Messenger.Send(new NotificationMessage(NotificationLevel.Error, NotificationKind.ClipTooLongForGif,
                    numericValue: ClipGifWriter.MaxLength.TotalSeconds));
                return;
            }

            using ExtendedExecutionSession? session = await ExtendedExecution.KeepRunningAsync();
            outcome = await Task.Run(async () =>
            {
                using Stream input = await OpenAsync(source);
                if (isNew)
                {
                    using Stream output = await target.OpenStreamForWriteAsync();
                    return await WriteAsync(input, output);
                }

                // Replacing a file: it only changes once the whole clip is written.
                using StorageStreamTransaction replacement = await target.OpenTransactedWriteAsync();
                Stream replacing = replacement.Stream.AsStream(ReadBufferSize);
                ClipOutcome written = await WriteAsync(input, replacing);
                if (written is not ClipOutcome.Saved) return written;
                await replacing.FlushAsync(saving.Token);
                await replacement.CommitAsync();
                return written;
            }, saving.Token);
        }
        catch (OperationCanceledException)
        {
            if (isNew) await TryDeleteAsync(target);
            IsSaving = false;
            return;
        }
        catch (Exception e)
        {
            if (isNew) await TryDeleteAsync(target);
            IsSaving = false;
            Messenger.Send(new NotificationMessage(NotificationLevel.Error, NotificationKind.ClipSaveFailed, message: e.Message));
            return;
        }
        finally
        {
            _saving = null;
        }

        IsSaving = false;
        if (outcome is not ClipOutcome.Saved && isNew) await TryDeleteAsync(target);
        if (outcome is ClipOutcome.CannotConvert)
        {
            // Only this format is out; the marks stay so the clip can be saved as MKV instead.
            Messenger.Send(new NotificationMessage(NotificationLevel.Error, NotificationKind.ClipCannotConvert));
            return;
        }

        if (outcome is not ClipOutcome.Saved)
        {
            // The bar may be on another video by now, where this would be wrong.
            if (ReferenceEquals(source, _source)) Problem = outcome;
            else Messenger.Send(new NotificationMessage(NotificationLevel.Error, NotificationKind.ClipSaveFailed));
            return;
        }

        Messenger.Send(new NotificationMessage(
            NotificationLevel.Success,
            NotificationKind.ClipSaved,
            numericValue: (end - savedFrom).TotalSeconds,
            actionContent: target.Name,
            actionCommand: new RelayCommand(() => _filesService.OpenFileLocationAsync(target))));
        if (ReferenceEquals(source, _source)) Reset();

        async Task<ClipOutcome> WriteAsync(Stream input, Stream output)
        {
            output.SetLength(0);
            MatroskaHeader? header = null;
            if (!fromMp4)
            {
                header = MatroskaSubtitleReader.ReadHeader(input, saving.Token);
                if (header is null) return ClipOutcome.NotSupported;
                input.Position = 0;
            }

            // Said now, not after the picture has been re-encoded.
            if (!fromMp4 && toMp4 && !convert)
            {
                if (!MatroskaClipWriter.CanWriteMp4(input, audio)) return ClipOutcome.CannotConvert;
                input.Position = 0;
            }

            DeleteLeftovers();
            if (toGif) return await WriteGifAsync(input, output, fromMp4, start, end, header is null ? null : subtitle(header), saving.Token);

            Mp4Track? aac = null;
            if (convert)
            {
                (ClipOutcome made, aac) = await ConvertAudioAsync(input, fromMp4, start, end, header is null ? null : audio(header), audioPosition, saving.Token);
                if (aac is null) return made;
                input.Position = 0;
            }

            if (!fromMp4 && !toMp4)
            {
                savedFrom = FindKeyframe(input, fromMp4, start);
                return MatroskaClipWriter.Write(input, output, savedFrom, end, audio(header!), subtitle(header!), saving.Token);
            }

            string videoPath = TemporaryPath(".mp4");
            try
            {
                using FileStream? encoded = await EncodeVideoAsync(input, videoPath, fromMp4, start, end, saving.Token);
                Mp4Track? video = encoded is null ? null : Mp4ClipWriter.ReadVideo(encoded);
                return fromMp4
                    ? Mp4ClipWriter.Write(input, output, start, end, audioPosition, video, aac, saving.Token)
                    : MatroskaClipWriter.WriteMp4(input, output, start, end, aac is null ? audio(header!) : null, subtitle(header!), video, aac, saving.Token);
            }
            finally
            {
                File.Delete(videoPath);
            }
        }
    }

    /// <summary>Stops a save in progress, or leaves clipping.</summary>
    [RelayCommand]
    private void Cancel()
    {
        if (_saving is { } saving)
        {
            saving.Cancel();
            return;
        }

        Reset();
    }

    // Leaves a save running: it has all it needs, and the next video starting must not lose the clip.
    private void Reset()
    {
        WatchAudioTracks(null);
        WatchSubtitleTracks(null);
        _source = null;
        IsClipping = false;
        MarkIn = null;
        MarkOut = null;
        Problem = null;
        LimitedAudio = null;
        HasAudio = false;
    }

    /// <summary>
    /// The clip's audio as stereo AAC. The lossless clip is written to the temporary folder first and LibVLC re-encodes its
    /// audio from the start, so the AAC lines up with the clip exactly.
    /// </summary>
    private async Task<(ClipOutcome Outcome, Mp4Track? Audio)> ConvertAudioAsync(Stream input, bool fromMp4, TimeSpan start,
        TimeSpan end, ulong? audioTrack, int? audioPosition, CancellationToken token)
    {
        if (MediaPlayer is not VlcMediaPlayer player) throw new InvalidOperationException("The player can't convert audio.");
        string clipPath = TemporaryPath(fromMp4 ? ".mp4" : ".mkv"), aacPath = TemporaryPath(".m4a");
        try
        {
            TimeSpan? audioStart;

            // A Matroska clip starts on a keyframe, before the mark.
            TimeSpan from = fromMp4 ? start : FindKeyframe(input, fromMp4, start);
            using (FileStream clip = new(clipPath, FileMode.Create, FileAccess.ReadWrite))
            {
                ClipOutcome outcome = fromMp4
                    ? Mp4ClipWriter.Write(input, clip, start, end, audioPosition, token)
                    : MatroskaClipWriter.Write(input, clip, from, end, audioTrack, null, token);
                if (outcome is not ClipOutcome.Saved) return (outcome, null);

                clip.Position = 0;
                audioStart = fromMp4
                    ? Mp4ClipWriter.AudioStart(clip)
                    : audioTrack is { } number && MatroskaSubtitleReader.ReadTrack(clip, number, token)?.Blocks is [var first, ..]
                        ? TimeSpan.FromTicks(first.StartNs / 100)
                        : null;
            }

            if (audioStart is null) throw new InvalidOperationException("The clip has no audio to convert.");
            if (!await ClipAudioConverter.ToAacAsync(player.LibVlc, clipPath, aacPath, token)) throw new InvalidOperationException("The audio couldn't be converted.");
            using FileStream aac = File.OpenRead(aacPath);
            return (ClipOutcome.Saved, Mp4ClipWriter.ReadAac(aac, audioStart.Value - (start - from), end - start) ?? throw new InvalidOperationException("The converted audio is empty."));
        }
        finally
        {
            File.Delete(clipPath);
            File.Delete(aacPath);
        }
    }

    /// <summary>The clip as a GIF: a lossless clip goes to the temporary folder, which LibVLC can read, and is drawn from there.</summary>
    private async Task<ClipOutcome> WriteGifAsync(Stream input, Stream output, bool fromMp4, TimeSpan start, TimeSpan end,
        ulong? subtitleTrack, CancellationToken token)
    {
        if (MediaPlayer is not VlcMediaPlayer player) throw new InvalidOperationException("The player can't make a GIF.");
        string clipPath = TemporaryPath(fromMp4 ? ".mp4" : ".mkv");
        try
        {
            // Starts a little earlier than it must: a clip leaves out a subtitle line already on screen at its start.
            TimeSpan keyframe = FindKeyframe(input, fromMp4, start > GifRunUp ? start - GifRunUp : TimeSpan.Zero);
            TimeSpan skip = start - keyframe;
            using (FileStream clip = new(clipPath, FileMode.Create, FileAccess.ReadWrite))
            {
                // LibVLC drops the last few frames of a file, so this one runs on past the mark.
                TimeSpan last = end + TimeSpan.FromSeconds(1);
                ClipOutcome outcome = fromMp4
                    ? Mp4ClipWriter.Write(input, clip, keyframe, last, null, token)
                    : MatroskaClipWriter.Write(input, clip, keyframe, last, null, subtitleTrack, token);
                if (outcome is not ClipOutcome.Saved) return outcome;

                // LibVLC times an MP4's first frame from before the edit list and the rest from after it.
                if (fromMp4) skip -= Mp4ClipWriter.EditDelay(clip);
            }

            using IRandomAccessStream gif = await ClipGifWriter.WriteAsync(player.LibVlc, clipPath, skip, end - start, token)
                ?? throw new InvalidOperationException("The video couldn't be drawn.");
            await gif.AsStreamForRead().CopyToAsync(output, token);
            return ClipOutcome.Saved;
        }
        finally
        {
            File.Delete(clipPath);
        }
    }

    /// <summary>
    /// The picture between the marks, re-encoded so the clip can start there in every player. Null when the start is a
    /// keyframe, so the frames can be copied as they are, and when Windows can't re-encode it: then they are copied with an
    /// edit list, which is exact in browsers and chat apps.
    /// </summary>
    private static async Task<FileStream?> EncodeVideoAsync(Stream input, string videoPath, bool fromMp4, TimeSpan start, TimeSpan end, CancellationToken token)
    {
        TimeSpan keyframe = FindKeyframe(input, fromMp4, start);
        if (start - keyframe < TimeSpan.FromMilliseconds(1)) return null;
        string clipPath = TemporaryPath(".mp4");
        try
        {
            TimeSpan delay;
            using (FileStream clip = new(clipPath, FileMode.Create, FileAccess.ReadWrite))
            {
                TimeSpan last = end + TimeSpan.FromSeconds(1);
                ClipOutcome outcome = fromMp4
                    ? Mp4ClipWriter.Write(input, clip, keyframe, last, null, token)
                    : MatroskaClipWriter.WriteMp4(input, clip, keyframe, last, null, null, token);
                if (outcome is not ClipOutcome.Saved) return null;
                delay = Mp4ClipWriter.EditDelay(clip);
            }

            return await ClipVideoEncoder.TryEncodeAsync(clipPath, videoPath, start - keyframe + delay, end - start, token)
                ? File.OpenRead(videoPath)
                : null;
        }
        catch (IOException)
        {
            // Most likely no room for the temporary copy. The clip's own drive may have some.
            return null;
        }
        finally
        {
            input.Position = 0;
            File.Delete(clipPath);
        }
    }

    private static TimeSpan FindKeyframe(Stream input, bool fromMp4, TimeSpan start) =>
        (fromMp4 ? Mp4ClipWriter.FindStart(input, start) : MatroskaClipWriter.FindStart(input, start)) ?? start;

    private static string TemporaryPath(string extension) =>
        Path.Combine(Directory.CreateDirectory(TemporaryFolder).FullName, Guid.NewGuid().ToString("N") + extension);

    private static string TemporaryFolder => Path.Combine(ApplicationData.Current.TemporaryFolder.Path, "clips");

    /// <summary>Deletes what a save left when the app was closed in the middle of it.</summary>
    private static void DeleteLeftovers()
    {
        try
        {
            // A day old, as another window of the app may be saving now.
            foreach (string path in Directory.EnumerateFiles(TemporaryFolder).Where(p => File.GetLastWriteTimeUtc(p) < DateTime.UtcNow.AddDays(-1))) File.Delete(path);
        }
        catch (Exception)
        {
            // Nothing there, or still in use. Tidying up must never stop a save.
        }
    }

    private static async Task<bool> CanBecomeMp4Async(StorageFile source, Func<MatroskaHeader, ulong?> audio)
    {
        try
        {
            return await Task.Run(async () =>
            {
                using Stream stream = await OpenAsync(source);
                return MatroskaClipWriter.CanWriteMp4(stream, audio);
            });
        }
        catch (Exception)
        {
            // Saving reads the same file and reports what is wrong.
            return false;
        }
    }

    private void PlayQueueOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        // The marks belong to the video they were made on.
        if (e.PropertyName == nameof(PlayQueueContext.CurrentItem) && IsClipping) Reset();
    }

    /// <summary>
    /// The audio and subtitle tracks playing now, as functions of a Matroska file's tracks, and the audio's position
    /// among the audio tracks for an MP4.
    /// </summary>
    private (Func<MatroskaHeader, ulong?> Audio, Func<MatroskaHeader, ulong?> Subtitle, int? AudioPosition) SelectedTracks()
    {
        IPlaybackItem? item = MediaPlayer?.PlaybackItem;
        int[] audioIds = item?.AudioTracks.Select(track => int.TryParse(track.Id, out int id) ? id : -1).ToArray() ?? [];
        int audioIndex = item?.AudioTracks.SelectedIndex ?? -1;
        SubtitleTrackInfo[] embedded = item?.SubtitleTracks.Select(track => track.EmbeddedInfo).OfType<SubtitleTrackInfo>().ToArray() ?? [];
        int subtitleIndex = item?.SubtitleTracks.SelectedIndex ?? -1;

        // shortcut: a subtitle added from a side file has no Matroska track, so the clip is saved without it and HasSeparateSubtitles says so.
        SubtitleTrackInfo? subtitle = subtitleIndex >= 0 && subtitleIndex < item!.SubtitleTracks.Count ? item.SubtitleTracks[subtitleIndex].EmbeddedInfo : null;
        bool hasAudio = audioIndex >= 0 && audioIndex < audioIds.Length;

        // shortcut: an MP4 clip keeps no subtitles; add tx3g copying if MP4 sources with subtitles turn up.
        return (
            header => hasAudio ? ClipTracks.Audio(audioIds, audioIds[audioIndex], header.Tracks) : null,
            header => subtitle is null ? null : MatroskaSubtitleTrackMapper.Map(embedded, subtitle, header.Tracks)?.Number,
            hasAudio ? ClipTracks.AudioPosition(audioIds, audioIds[audioIndex]) : null);
    }

    private async Task<StorageFile?> ResolveSourceAsync()
    {
        if (MediaPlayer?.PlaybackItem?.Source is not IFileMediaSource fileSource) return null;
        StorageFile? file = await _filesService.ResolveFileAsync(fileSource);
        return file is not null && ClipFileTypes.Contains(file.FileType, StringComparer.OrdinalIgnoreCase) ? file : null;
    }

    private static bool IsMp4(StorageFile file) => Mp4FileTypes.Contains(file.FileType, StringComparer.OrdinalIgnoreCase);

    private static async Task<Stream> OpenAsync(StorageFile file) =>
        (await file.OpenReadAsync()).AsStreamForRead(ReadBufferSize);

    private static async Task TryDeleteAsync(StorageFile file)
    {
        try
        {
            await file.DeleteAsync(StorageDeleteOption.PermanentDelete);
        }
        catch (Exception)
        {
            // The part-written file stays; nothing more can be done here.
        }
    }

    private static string SafeFileName(string name) =>
        string.Concat(name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
}
