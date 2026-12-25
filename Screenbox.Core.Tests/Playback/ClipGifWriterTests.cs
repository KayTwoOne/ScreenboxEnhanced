using Screenbox.Core.Playback;

namespace Screenbox.Core.Tests.Playback;

public sealed class ClipGifWriterTests
{
    [Test]
    public async Task Sampler_TakesTheFrameOnScreenAtEachStep_BetweenTheMarks()
    {
        ClipGifWriter.FrameSampler sampler = new(TimeSpan.FromMilliseconds(100), TimeSpan.FromMilliseconds(400), CancellationToken.None);

        // Ten 50 ms frames from an arbitrary clock, each naming its number.
        for (byte i = 0; i < 10; i++) sampler.Add([i], 7_000_000 + i * 50_000);
        sampler.Finish();

        // Shown at 100, 180, 260, 340 and 420 ms.
        await Assert.That(sampler.Frames.Select(f => f[0]).ToArray()).IsEquivalentTo(new byte[] { 2, 3, 5, 6, 8 });
    }

    [Test]
    public async Task Sampler_OpensOnTheMarkedFrame_WhenItsTimeIsAFewMillisecondsLate()
    {
        ClipGifWriter.FrameSampler sampler = new(TimeSpan.FromMilliseconds(80), TimeSpan.FromMilliseconds(80), CancellationToken.None);
        sampler.Add([1], 0);
        sampler.Add([2], 83_000);
        sampler.Finish();

        await Assert.That(sampler.Frames.Select(f => f[0]).ToArray()).IsEquivalentTo(new byte[] { 2 });
    }

    [Test]
    public async Task Sampler_HoldsASlowVideosFrames_ToTheEnd()
    {
        ClipGifWriter.FrameSampler sampler = new(TimeSpan.Zero, TimeSpan.FromMilliseconds(320), CancellationToken.None);
        sampler.Add([1], 0);
        sampler.Add([2], 200_000);
        sampler.Finish();

        await Assert.That(sampler.Frames.Select(f => f[0]).ToArray()).IsEquivalentTo(new byte[] { 1, 1, 1, 2 });
    }

    [Test]
    [Arguments(1920d, 1080d, 480u, 270u)]
    [Arguments(1080d, 1920d, 270u, 480u)]
    [Arguments(320d, 240d, 320u, 240u)]
    [Arguments(1920d, 800d, 480u, 200u)]
    public async Task FitSize_KeepsTheShape_AndNeverEnlarges(double width, double height, uint expectedWidth, uint expectedHeight)
    {
        await Assert.That(ClipGifWriter.FitSize(width, height)).IsEqualTo((expectedWidth, expectedHeight));
    }
}
