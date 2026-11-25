using System;

namespace Screenbox.Core.Helpers;

/// <summary>
/// Holds Discord updates to one every 4 seconds, which keeps under Discord's limit of 5 in 20 seconds. Only the latest
/// state waits, so a burst of changes goes out as one update, and a state Discord already shows is not sent again.
/// Pure logic: the caller passes the time and owns the timer.
/// </summary>
public sealed class DiscordUpdateThrottle
{
    /// <summary>The shortest time between two updates.</summary>
    public static readonly TimeSpan Interval = TimeSpan.FromSeconds(4);

    private string? _sent;
    private string? _pending;
    private DateTimeOffset _sentAt = DateTimeOffset.MinValue;

    /// <summary>Gets when the waiting state may be sent, or null when nothing is waiting.</summary>
    public DateTimeOffset? PendingDue => _pending is null ? null : _sentAt + Interval;

    /// <summary>Offers the latest state, replacing any state still waiting.</summary>
    /// <param name="state">The state, compared as text.</param>
    /// <param name="now">The time now.</param>
    /// <returns>When the state may be sent, which is <paramref name="now"/> or later, or null when Discord already shows it.</returns>
    public DateTimeOffset? Offer(string state, DateTimeOffset now)
    {
        if (state == _sent)
        {
            _pending = null;
            return null;
        }

        _pending = state;
        DateTimeOffset due = _sentAt + Interval;
        return due > now ? due : now;
    }

    /// <summary>Takes the state to send now.</summary>
    /// <param name="now">The time now.</param>
    /// <returns>The waiting state, or null when nothing is waiting or it is too soon.</returns>
    public string? TakeDue(DateTimeOffset now)
    {
        if (_pending is null || now < _sentAt + Interval)
        {
            return null;
        }

        _sent = _pending;
        _pending = null;
        _sentAt = now;
        return _sent;
    }

    /// <summary>Forgets everything, for when Discord no longer shows anything from this app.</summary>
    public void Reset()
    {
        _sent = null;
        _pending = null;
        _sentAt = DateTimeOffset.MinValue;
    }
}
