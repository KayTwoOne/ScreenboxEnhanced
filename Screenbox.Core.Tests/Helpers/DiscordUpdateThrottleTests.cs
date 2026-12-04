using Screenbox.Core.Helpers;

namespace Screenbox.Core.Tests.Helpers;

public sealed class DiscordUpdateThrottleTests
{
    private static readonly DateTimeOffset Start = new(2026, 11, 25, 12, 0, 0, TimeSpan.Zero);

    [Test]
    public async Task FirstState_GoesOutAtOnce()
    {
        DiscordUpdateThrottle throttle = new();

        await Assert.That(throttle.Offer("playing", Start)).IsEqualTo(Start);
        await Assert.That(throttle.TakeDue(Start)).IsEqualTo("playing");
    }

    [Test]
    public async Task Burst_CoalescesIntoOneUpdateFourSecondsAfterTheLast()
    {
        DiscordUpdateThrottle throttle = new();
        throttle.Offer("a", Start);
        throttle.TakeDue(Start);

        DateTimeOffset? due = null;
        for (int i = 1; i <= 3; i++)
        {
            due = throttle.Offer("seek " + i, Start.AddSeconds(i));
        }

        await Assert.That(due).IsEqualTo(Start.AddSeconds(4));
        await Assert.That(throttle.TakeDue(Start.AddSeconds(3.9))).IsNull();
        await Assert.That(throttle.PendingDue).IsEqualTo(Start.AddSeconds(4));
        await Assert.That(throttle.TakeDue(Start.AddSeconds(4))).IsEqualTo("seek 3");
        await Assert.That(throttle.TakeDue(Start.AddSeconds(8))).IsNull();
    }

    [Test]
    public async Task LatestState_WinsOverEveryEarlierOne()
    {
        DiscordUpdateThrottle throttle = new();
        throttle.Offer("a", Start);
        throttle.TakeDue(Start);

        throttle.Offer("paused", Start.AddSeconds(1));
        throttle.Offer("playing", Start.AddSeconds(2));

        await Assert.That(throttle.TakeDue(Start.AddSeconds(4))).IsEqualTo("playing");
    }

    [Test]
    public async Task UnchangedState_IsNeverSent()
    {
        DiscordUpdateThrottle throttle = new();
        throttle.Offer("a", Start);
        throttle.TakeDue(Start);

        await Assert.That(throttle.Offer("a", Start.AddSeconds(10))).IsNull();
        await Assert.That(throttle.TakeDue(Start.AddSeconds(10))).IsNull();
    }

    [Test]
    public async Task ChangeThatReturnsToWhatDiscordShows_SendsNothing()
    {
        DiscordUpdateThrottle throttle = new();
        throttle.Offer("a", Start);
        throttle.TakeDue(Start);

        throttle.Offer("b", Start.AddSeconds(1));
        throttle.Offer("a", Start.AddSeconds(2));

        await Assert.That(throttle.TakeDue(Start.AddSeconds(4))).IsNull();
    }
}
