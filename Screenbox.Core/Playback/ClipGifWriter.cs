using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using LibVLCSharp.Shared;
using Windows.Foundation;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace Screenbox.Core.Playback;

/// <summary>
/// Turns a saved clip into a looping GIF: LibVLC decodes it as fast as it can, with the subtitles drawn on, and hands over
/// the scaled frames; Windows writes them.
/// </summary>
internal static class ClipGifWriter
{
    /// <summary>The longest clip that can become a GIF. They grow by about a megabyte a second.</summary>
    public static readonly TimeSpan MaxLength = TimeSpan.FromSeconds(15);

    private const int LongestSide = 480;

    // GIF times frames in hundredths of a second, so 12.5 frames a second is exact.
    private const ushort FrameHundredths = 8;
    private const long FrameMicroseconds = FrameHundredths * 10_000;

    /// <summary>The size of a GIF of a picture shown at this size: at most 480 on its longer side, and never enlarged.</summary>
    internal static (uint Width, uint Height) FitSize(double width, double height)
    {
        double scale = Math.Min(1, LongestSide / Math.Max(width, height));

        // Even sizes: some of LibVLC's converters work on pairs of pixels.
        static uint Even(double length) => Math.Max(2, (uint)Math.Round(length / 2) * 2);
        return (Even(width * scale), Even(height * scale));
    }

    /// <summary>
    /// Makes a GIF of the video in <paramref name="clipPath"/>, leaving out the first <paramref name="skip"/> of it and
    /// stopping after <paramref name="length"/>.
    /// </summary>
    /// <returns>The GIF, or null when no picture could be read.</returns>
    public static async Task<IRandomAccessStream?> WriteAsync(LibVLC libVlc, string clipPath, TimeSpan skip, TimeSpan length, CancellationToken cancellationToken)
    {
        // The media that is read here is the one played: LibVLC still sends events to it for a moment after saying it has
        // been read, and ends the process if it has been released by then.
        using Media media = new(libVlc, clipPath, FromType.FromPath, ":no-sout-audio");
        await media.Parse(MediaParseOptions.ParseLocal, 10_000, CancellationToken.None).ConfigureAwait(ConfigureAwaitOptions.ForceYielding);
        (uint, uint)? size = media.Tracks.Where(t => t.TrackType is TrackType.Video).Select(t => ((uint, uint)?)ShownSize(t.Data.Video)).FirstOrDefault();
        if (size is not var (gifWidth, gifHeight)) return null;

        using CancellationTokenSource stopping = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        FrameSampler sampler = new(skip, length, stopping.Token);
        GCHandle handle = GCHandle.Alloc(sampler);
        try
        {
            media.AddOption(":sout=" + Chain(handle, gifWidth, gifHeight));
            using MediaPlayer player = new(media);
            TaskCompletionSource ended = new(TaskCreationOptions.RunContinuationsAsynchronously);
            player.EndReached += (_, _) => ended.TrySetResult();
            player.EncounteredError += (_, _) => ended.TrySetResult();
            Task finishing = FinishAsync();
            try
            {
                if (!player.Play()) return null;
                return await Task.Run(() => EncodeAsync(sampler, gifWidth, gifHeight, stopping.Token), stopping.Token);
            }
            finally
            {
                // Frees a callback waiting to hand over a frame, or stopping would wait for it for ever.
                await stopping.CancelAsync();
                ended.TrySetResult();
                await finishing;
            }

            // LibVLC says the clip has ended before its last frames are out; stopping hands those over. It must not be
            // stopped from one of its own event callbacks.
            async Task FinishAsync()
            {
                await ended.Task.ConfigureAwait(false);
                await Task.Run(player.Stop, CancellationToken.None).ConfigureAwait(false);
                sampler.Finish();
            }
        }
        finally
        {
            handle.Free();
        }
    }

    private static (uint Width, uint Height) ShownSize(LibVLCSharp.Shared.VideoTrack video)
    {
        double width = video.Width * (video is { SarNum: > 0, SarDen: > 0 } ? (double)video.SarNum / video.SarDen : 1);
        bool onItsSide = video.Orientation is VideoOrientation.LeftTop or VideoOrientation.LeftBottom or VideoOrientation.RightTop or VideoOrientation.RightBottom;
        return onItsSide ? FitSize(video.Height, width) : FitSize(width, video.Height);
    }

    private static unsafe string Chain(GCHandle handle, uint width, uint height)
    {
        nint before = (nint)(delegate* unmanaged[Cdecl]<nint, byte**, nuint, void>)&OnBuffer;
        nint after = (nint)(delegate* unmanaged[Cdecl]<nint, byte*, int, int, int, nuint, long, void>)&OnFrame;
        return $"#transcode{{vcodec=RV32,width={width},height={height},acodec=none,soverlay}}:smem{{no-time-sync,video-data={GCHandle.ToIntPtr(handle)}," +
            $"video-prerender-callback={before},video-postrender-callback={after}}}";
    }

    private static async Task<IRandomAccessStream?> EncodeAsync(FrameSampler sampler, uint width, uint height, CancellationToken cancellationToken)
    {
        InMemoryRandomAccessStream gif = new();
        try
        {
            BitmapEncoder encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.GifEncoderId, gif);

            // Loop for ever: the block every browser reads, with a count of zero.
            await encoder.BitmapContainerProperties.SetPropertiesAsync(new Dictionary<string, BitmapTypedValue>
            {
                ["/appext/Application"] = new("NETSCAPE2.0"u8.ToArray(), PropertyType.UInt8Array),
                ["/appext/Data"] = new(new byte[] { 3, 1, 0, 0, 0 }, PropertyType.UInt8Array),
            });

            bool any = false;
            foreach (byte[] frame in sampler.Frames.GetConsumingEnumerable(cancellationToken))
            {
                if (frame.Length < width * height * 4) return null;
                if (any) await encoder.GoToNextFrameAsync();
                any = true;
                encoder.SetPixelData(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore, width, height, 96, 96, frame);
                await encoder.BitmapProperties.SetPropertiesAsync(new Dictionary<string, BitmapTypedValue>
                {
                    ["/grctlext/Delay"] = new(FrameHundredths, PropertyType.UInt16),
                });
            }

            if (!any) return null;
            await encoder.FlushAsync();
            gif.Seek(0);
            IRandomAccessStream made = gif;
            gif = null!;
            return made;
        }
        finally
        {
            gif?.Dispose();
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe void OnBuffer(nint data, byte** buffer, nuint size) =>
        *buffer = ((FrameSampler)GCHandle.FromIntPtr(data).Target!).Buffer((int)size);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe void OnFrame(nint data, byte* buffer, int width, int height, int bitsPerPixel, nuint size, long time) =>
        ((FrameSampler)GCHandle.FromIntPtr(data).Target!).Add(new ReadOnlySpan<byte>(buffer, (int)size), time);

    /// <summary>Picks from the clip's frames the one on screen at each of the GIF's frame times.</summary>
    internal sealed class FrameSampler(TimeSpan skip, TimeSpan length, CancellationToken cancellationToken)
    {
        // Half a frame at 60 frames a second.
        private const long Slack = 8_000;

        private readonly long _end = (long)(skip + length).TotalMicroseconds;
        private long _next = (long)skip.TotalMicroseconds;
        private long? _origin;
        private byte[] _buffer = [];
        private byte[]? _onScreen;

        // A few frames at most wait for the encoder; after that LibVLC waits too.
        public BlockingCollection<byte[]> Frames { get; } = new(8);

        /// <summary>Memory LibVLC writes the next frame into. Pinned, as LibVLC keeps the address between calls.</summary>
        public unsafe byte* Buffer(int size)
        {
            if (_buffer.Length != size) _buffer = GC.AllocateUninitializedArray<byte>(size, pinned: true);
            return (byte*)Unsafe.AsPointer(ref MemoryMarshal.GetArrayDataReference(_buffer));
        }

        /// <summary>Takes a frame shown from <paramref name="time"/>, in microseconds. The first one marks the clip's start.</summary>
        public void Add(ReadOnlySpan<byte> frame, long time)
        {
            _origin ??= time;

            // LibVLC's times waver by a few milliseconds. Without the slack a GIF could open on the frame before the mark.
            Emit(time - _origin.Value - Slack);
            if (_next < _end) _onScreen = frame.ToArray();
        }

        /// <summary>The clip has ended: its last frame stays on screen until the end mark.</summary>
        public void Finish()
        {
            Emit(long.MaxValue);
            Frames.CompleteAdding();
        }

        private void Emit(long until)
        {
            // An exception leaving here would end the process: LibVLC is the caller.
            try
            {
                for (; _onScreen is not null && _next < until && _next < _end; _next += FrameMicroseconds) Frames.Add(_onScreen, cancellationToken);
            }
            catch (Exception e) when (e is OperationCanceledException or InvalidOperationException)
            {
                _next = _end;
            }
        }
    }
}
