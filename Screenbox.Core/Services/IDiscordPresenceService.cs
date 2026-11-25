using Screenbox.Core.Enums;

namespace Screenbox.Core.Services;

/// <summary>
/// Shows what is playing on Discord, through the full-trust helper. While it is off nothing runs: no helper, no
/// subscription and no timer.
/// </summary>
public interface IDiscordPresenceService
{
    /// <summary>Gets where the activity stands. <see cref="Messages.DiscordStatusChangedMessage"/> reports each change.</summary>
    DiscordStatus Status { get; }

    /// <summary>
    /// Starts the helper and follows playback, or stops both. Stopping clears the activity and tells the helper to quit
    /// at once. Starting again after the helper failed tries again.
    /// </summary>
    void SetEnabled(bool enabled);

    /// <summary>Sends the activity again after Show artwork or Show the episode title changed. Does nothing while off.</summary>
    void Refresh();
}
