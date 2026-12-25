using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Windows.Media.MediaProperties;
using Windows.Media.Transcoding;
using Windows.Storage;

namespace Screenbox.Core.Playback;

/// <summary>
/// Re-encodes a clip's picture as H.264 with Windows' own encoder, for clips that start between keyframes. Copying those
/// frames as they are only works with an edit list, which Windows' players ignore.
/// </summary>
internal static class ClipVideoEncoder
{
    /// <summary>
    /// Writes <paramref name="length"/> of the video in <paramref name="inputPath"/> from <paramref name="start"/> on to
    /// <paramref name="outputPath"/>, without sound.
    /// </summary>
    /// <remarks>HDR video comes out as SDR: Windows converts it, as its H.264 has eight bits a colour.</remarks>
    /// <returns>False when Windows can't, which is mostly for want of a decoder for the video.</returns>
    public static async Task<bool> TryEncodeAsync(string inputPath, string outputPath, TimeSpan start, TimeSpan length, CancellationToken cancellationToken)
    {
        try
        {
            StorageFile input = await StorageFile.GetFileFromPathAsync(inputPath);
            await File.WriteAllBytesAsync(outputPath, [], cancellationToken);
            StorageFile output = await StorageFile.GetFileFromPathAsync(outputPath);
            VideoEncodingProperties? source = (await MediaEncodingProfile.CreateFromFileAsync(input)).Video;
            if (source is null || source.Width < 2 || source.Height < 2) return false;

            MediaEncodingProfile profile = MediaEncodingProfile.CreateMp4(VideoEncodingQuality.HD1080p);
            profile.Audio = null;
            VideoEncodingProperties video = profile.Video;
            video.Width = source.Width & ~1u;
            video.Height = source.Height & ~1u;
            video.FrameRate.Numerator = source.FrameRate.Numerator;
            video.FrameRate.Denominator = source.FrameRate.Denominator;
            video.PixelAspectRatio.Numerator = source.PixelAspectRatio.Numerator;
            video.PixelAspectRatio.Denominator = source.PixelAspectRatio.Denominator;
            video.ProfileId = H264ProfileIds.High;
            video.Bitrate = Bitrate(source);

            // Windows leaves out a last frame that is not shown for its whole time, so the end moves to the end of that frame.
            double fps = FrameRate(source);
            TimeSpan whole = TimeSpan.FromSeconds(Math.Ceiling(length.TotalSeconds * fps - 0.05) / fps);
            MediaTranscoder transcoder = new() { AlwaysReencode = true, TrimStartTime = start, TrimStopTime = start + whole };
            PrepareTranscodeResult prepared = await transcoder.PrepareFileTranscodeAsync(input, output, profile);
            if (!prepared.CanTranscode) return false;
            await prepared.TranscodeAsync().AsTask(cancellationToken);
            return true;
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            return false;
        }
    }

    // A little more than the source spends, and never less than a tenth of a bit a pixel, which is where faults start to show.
    private static uint Bitrate(VideoEncodingProperties source) =>
        (uint)Math.Clamp(Math.Max(source.Bitrate * 1.25, source.Width * (double)source.Height * FrameRate(source) * 0.1), 1_000_000, 100_000_000);

    private static double FrameRate(VideoEncodingProperties source) =>
        source.FrameRate is { Numerator: > 0, Denominator: > 0 } rate ? (double)rate.Numerator / rate.Denominator : 30;
}
