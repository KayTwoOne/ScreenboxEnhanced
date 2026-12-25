using System.Reflection;
using System.Runtime.CompilerServices;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging.Abstractions;
using Screenbox.Core.Contexts;
using Screenbox.Core.Enums;
using Screenbox.Core.Helpers;
using Screenbox.Core.MediaSources;
using Screenbox.Core.Messages;
using Screenbox.Core.Models;
using Screenbox.Core.Playback;
using Screenbox.Core.Services;
using Screenbox.Core.Tests.Helpers;
using Screenbox.Core.ViewModels;
using Windows.Media.Core;
using Windows.Storage;
using AudioTrack = Screenbox.Core.Playback.AudioTrack;
using IMediaSource = Screenbox.Core.MediaSources.IMediaSource;
using VideoTrack = Screenbox.Core.Playback.VideoTrack;

namespace Screenbox.Core.Tests.ViewModels;

/// <summary>Covers the Dolby and DTS warning while the audio track changes.</summary>
public sealed partial class ClipViewModelTests
{
    private sealed partial class AudioTracks : SingleSelectTrackList<AudioTrack>
    {
        public AudioTracks()
        {
            TrackList.Add(new AudioTrack("1", "Stereo"));
            TrackList.Add(new AudioTrack("2", "Surround"));
            SelectedIndex = 0;
        }
    }

    private sealed partial class NoSubtitles : SingleSelectTrackList<SubtitleTrack>, ISubtitleTrackList
    {
        public void AddExternalSubtitle(IStorageFile file, bool select = true)
        {
            TrackList.Add(new SubtitleTrack("file", "Lantern Hours.srt"));
            SelectedIndex = Count - 1;
        }
    }

    private sealed partial class FakeItem(string path) : IPlaybackItem
    {
        public IMediaSource Source { get; } = new FileMediaSource(path);
        public TimeSpan? Duration => null;
        public ISingleSelectMediaTrackList<AudioTrack> AudioTracks { get; } = new AudioTracks();
        public ISingleSelectMediaTrackList<VideoTrack> VideoTracks => throw new NotSupportedException();
        public ISubtitleTrackList SubtitleTracks { get; } = new NoSubtitles();
        public IReadOnlyList<ChapterCue> Chapters => [];
        public Task WaitForParsedAsync(TimeSpan timeout, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<IReadOnlyList<ExpandedMediaItem>> ExpandSubItemsAsync(TimeSpan timeout, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public void Dispose() { }
    }

    /// <summary>The real service, except that the save dialog answers with <see cref="Picked"/>.</summary>
    public class PickingFilesService : DispatchProxy
    {
        private readonly FilesService _real = new(NullLogger<FilesService>.Instance);

        public string Picked { get; set; } = string.Empty;

        public Action? WhilePicking { get; set; }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod!.Name != nameof(IFilesService.PickSaveFileAsync)) return targetMethod.Invoke(_real, args);
            WhilePicking?.Invoke();
            return StorageFile.GetFileFromPathAsync(Picked);
        }
    }

    private static async Task<(ClipViewModel Clip, FakeItem Item)> StartAsync(TestDirectoryFixture fixture, string? saveOver = null, bool endsWhilePicking = false, PlayQueueContext? queue = null)
    {
        string path = Path.Combine(fixture.DirectoryPath, "Kestrel Road.mkv");
        await File.WriteAllBytesAsync(path, new MatroskaTestFile()
            .AddTrack(1, "V_MPEG4/ISO/AVC", type: 1)
            .AddTrack(2, "A_AAC", type: 2)
            .AddTrack(3, "A_AC3", type: 2)
            .AddCluster(0, [MatroskaTestFile.SimpleBlock(1, 0, "v0", flags: 0x80)])
            .Build());
        var item = new FakeItem(path);
        IFilesService files = DispatchProxy.Create<IFilesService, PickingFilesService>();
        var player = new TestMediaPlayer { PlaybackItem = item };
        var picking = (PickingFilesService)(object)files;
        picking.Picked = Path.Combine(fixture.DirectoryPath, saveOver ?? "none");
        if (endsWhilePicking) picking.WhilePicking = () => player.PlaybackItem = null;
        var clip = new ClipViewModel(new PlayerContext { MediaPlayer = player },
            queue ?? new PlayQueueContext(), files, new UpdateContext());

        // Nothing pumps the dispatcher queue in a test, so an await that came back to it would never finish.
        SynchronizationContext.SetSynchronizationContext(null);
        await clip.StartCommand.ExecuteAsync(null);
        return (clip, item);
    }

    private static async Task<bool> BecomesAsync(ClipViewModel clip, string? expected)
    {
        for (int i = 0; i < 100 && clip.LimitedAudio != expected; i++) await Task.Delay(50);
        return clip.LimitedAudio == expected;
    }

    [Test]
    public async Task LimitedAudio_FollowsAChangeOfAudioTrack()
    {
        using var fixture = new TestDirectoryFixture();
        (ClipViewModel clip, FakeItem item) = await StartAsync(fixture);
        await Assert.That(clip.LimitedAudio).IsNull();

        // AAC plays everywhere, but surround sound still needs converting to stereo, so the choice is always there.
        await Assert.That(clip.HasAudio).IsTrue();

        item.AudioTracks.SelectedIndex = 1;
        await Assert.That(await BecomesAsync(clip, "Dolby")).IsTrue();

        item.AudioTracks.SelectedIndex = 0;
        await Assert.That(await BecomesAsync(clip, null)).IsTrue();
    }

    [Test]
    public async Task LimitedAudio_DropsAReadForATrackNoLongerPlaying()
    {
        using var fixture = new TestDirectoryFixture();
        (ClipViewModel clip, FakeItem item) = await StartAsync(fixture);
        item.AudioTracks.SelectedIndex = 1;
        item.AudioTracks.SelectedIndex = 0;
        await Task.Delay(500);

        // The first read may finish before the second change, so only what is left showing counts.
        await Assert.That(clip.LimitedAudio).IsNull();
    }

    [Test]
    public async Task SeparateSubtitles_AreMentionedOnlyWhileChosenAndClipping()
    {
        using var fixture = new TestDirectoryFixture();
        (ClipViewModel clip, FakeItem item) = await StartAsync(fixture);
        await Assert.That(clip.HasSeparateSubtitles).IsFalse();

        item.SubtitleTracks.AddExternalSubtitle(null!);
        await Assert.That(clip.HasSeparateSubtitles).IsTrue();

        item.SubtitleTracks.SelectedIndex = -1;
        await Assert.That(clip.HasSeparateSubtitles).IsFalse();

        item.SubtitleTracks.SelectedIndex = 0;
        clip.CancelCommand.Execute(null);
        await Assert.That(clip.HasSeparateSubtitles).IsFalse();
    }

    [Test]
    public async Task MarkOut_BeforeMarkIn_DropsMarkIn()
    {
        using var fixture = new TestDirectoryFixture();
        (ClipViewModel clip, _) = await StartAsync(fixture);

        clip.MarkIn = TimeSpan.Zero;
        clip.SetMarkOutCommand.Execute(null);
        await Assert.That(clip.MarkIn).IsEqualTo(TimeSpan.Zero);

        clip.MarkIn = TimeSpan.FromSeconds(5);
        clip.SetMarkOutCommand.Execute(null);
        await Assert.That(clip.MarkIn).IsNull();
        await Assert.That(clip.MarkOut).IsEqualTo(TimeSpan.Zero);
        await Assert.That(clip.CanSave).IsFalse();
    }

    [Test]
    public async Task LimitedAudio_IsLeftAloneAfterClippingIsCancelled()
    {
        using var fixture = new TestDirectoryFixture();
        (ClipViewModel clip, FakeItem item) = await StartAsync(fixture);

        clip.CancelCommand.Execute(null);
        item.AudioTracks.SelectedIndex = 1;
        await Task.Delay(500);

        await Assert.That(clip.IsClipping).IsFalse();
        await Assert.That(clip.LimitedAudio).IsNull();
    }

    [Test]
    public async Task Save_OverTheVideoBeingClipped_LeavesItAlone()
    {
        using var fixture = new TestDirectoryFixture();
        (ClipViewModel clip, _) = await StartAsync(fixture, saveOver: "Kestrel Road.mkv");
        string source = Path.Combine(fixture.DirectoryPath, "Kestrel Road.mkv");
        byte[] before = await File.ReadAllBytesAsync(source);

        clip.MarkIn = TimeSpan.Zero;
        clip.MarkOut = TimeSpan.FromSeconds(5);
        await clip.SaveCommand.ExecuteAsync(null);

        await Assert.That(await File.ReadAllBytesAsync(source)).IsEquivalentTo(before);

        // Still clipping, so another name can be chosen.
        await Assert.That(clip.CanSave).IsTrue();
    }

    [Test]
    public async Task Save_OverAnotherFile_KeepsItUntilTheClipIsWritten()
    {
        using var fixture = new TestDirectoryFixture();
        (ClipViewModel clip, _) = await StartAsync(fixture, saveOver: "Lantern Hours.mkv");
        string target = Path.Combine(fixture.DirectoryPath, "Lantern Hours.mkv");
        await File.WriteAllTextAsync(target, "another video");

        clip.MarkIn = TimeSpan.Zero;
        clip.MarkOut = TimeSpan.FromSeconds(5);

        // The video stops being readable, so the save fails part way.
        string source = Path.Combine(fixture.DirectoryPath, "Kestrel Road.mkv");
        byte[] video = await File.ReadAllBytesAsync(source);
        await File.WriteAllTextAsync(source, "not a video");
        await clip.SaveCommand.ExecuteAsync(null);
        await Assert.That(clip.Problem).IsEqualTo(ClipOutcome.NotSupported);
        await Assert.That(await File.ReadAllTextAsync(target)).IsEqualTo("another video");

        await File.WriteAllBytesAsync(source, video);
        clip.Problem = null;
        await clip.SaveCommand.ExecuteAsync(null);
        await Assert.That(clip.IsClipping).IsFalse();
        await Assert.That((await File.ReadAllBytesAsync(target))[..4]).IsEquivalentTo(new byte[] { 0x1A, 0x45, 0xDF, 0xA3 });
    }

    [Test]
    public async Task Save_WhenTheVideoEndsBehindTheDialog_KeepsItsSound()
    {
        using var fixture = new TestDirectoryFixture();
        string target = Path.Combine(fixture.DirectoryPath, "Clip.mkv");
        await File.WriteAllBytesAsync(target, []);
        (ClipViewModel clip, _) = await StartAsync(fixture, saveOver: "Clip.mkv", endsWhilePicking: true);

        clip.MarkIn = TimeSpan.Zero;
        clip.MarkOut = TimeSpan.FromSeconds(5);
        await clip.SaveCommand.ExecuteAsync(null);

        await Assert.That((await File.ReadAllBytesAsync(target)).AsSpan().IndexOf("A_AAC"u8) >= 0).IsTrue();
    }

    [Test]
    public async Task Save_CarriesOn_WhenTheNextVideoStarts()
    {
        using var fixture = new TestDirectoryFixture();
        string target = Path.Combine(fixture.DirectoryPath, "Clip.mkv");
        await File.WriteAllBytesAsync(target, []);
        PlayQueueContext queue = new();
        (ClipViewModel clip, _) = await StartAsync(fixture, saveOver: "Clip.mkv", queue: queue);
        clip.MarkIn = TimeSpan.Zero;
        clip.MarkOut = TimeSpan.FromSeconds(5);
        clip.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ClipViewModel.IsSaving) && clip.IsSaving)
                queue.CurrentItem = (QueueItemViewModel)RuntimeHelpers.GetUninitializedObject(typeof(QueueItemViewModel));
        };
        await clip.SaveCommand.ExecuteAsync(null);

        await Assert.That(clip.IsClipping).IsFalse();
        await Assert.That((await File.ReadAllBytesAsync(target))[..4]).IsEquivalentTo(new byte[] { 0x1A, 0x45, 0xDF, 0xA3 });
    }

    [Test]
    public async Task Save_AsMp4_WithSoundItCannotHold_SaysSoBeforeEncodingAnything()
    {
        using var fixture = new TestDirectoryFixture();
        string target = Path.Combine(fixture.DirectoryPath, "Clip.mp4");
        await File.WriteAllBytesAsync(target, []);
        (ClipViewModel clip, _) = await StartAsync(fixture, saveOver: "Clip.mp4");
        clip.MarkIn = TimeSpan.Zero;
        clip.MarkOut = TimeSpan.FromSeconds(5);
        object recipient = new();
        bool said = false;
        WeakReferenceMessenger.Default.Register<NotificationMessage>(recipient, (_, m) => said |= m.Kind is NotificationKind.ClipCannotConvert);
        await clip.SaveCommand.ExecuteAsync(null);
        WeakReferenceMessenger.Default.UnregisterAll(recipient);

        // The test file's AAC has no decoder settings, so no MP4 can hold it.
        await Assert.That(said).IsTrue();
        await Assert.That(File.Exists(target)).IsFalse();
        await Assert.That(clip.CanSave).IsTrue();
    }

    [Test]
    public async Task Save_AsAGifThatIsTooLong_SaysSo_AndKeepsTheMarks()
    {
        using var fixture = new TestDirectoryFixture();
        string target = Path.Combine(fixture.DirectoryPath, "Clip.gif");
        await File.WriteAllBytesAsync(target, []);
        (ClipViewModel clip, _) = await StartAsync(fixture, saveOver: "Clip.gif");

        clip.MarkIn = TimeSpan.Zero;
        clip.MarkOut = TimeSpan.FromSeconds(15.2);
        await clip.SaveCommand.ExecuteAsync(null);

        await Assert.That(File.Exists(target)).IsFalse();
        await Assert.That(clip.CanSave).IsTrue();
        await Assert.That(clip.MarkIn).IsEqualTo(TimeSpan.Zero);
    }

    [Test]
    public async Task Start_OnADamagedMp4_SaysItCannotBeCut()
    {
        using var fixture = new TestDirectoryFixture();
        string path = Path.Combine(fixture.DirectoryPath, "Kestrel Road.mp4");

        // A track header that ends too soon.
        await File.WriteAllBytesAsync(path, [0, 0, 0, 8, .. "ftyp"u8, 0, 0, 0, 24, .. "moov"u8, 0, 0, 0, 16, .. "trak"u8, 0, 0, 0, 8, .. "tkhd"u8]);
        var clip = new ClipViewModel(new PlayerContext { MediaPlayer = new TestMediaPlayer { PlaybackItem = new FakeItem(path) } },
            new PlayQueueContext(), new FilesService(NullLogger<FilesService>.Instance), new UpdateContext());
        SynchronizationContext.SetSynchronizationContext(null);

        await clip.StartCommand.ExecuteAsync(null);

        await Assert.That(clip.Problem).IsEqualTo(ClipOutcome.CannotCut);
    }
}
