using Screenbox.Core.Enums;

namespace Screenbox.Core.Messages;

public sealed class CloseNotificationMessage
{
    /// <summary>Gets the only kind to close, or null to close whatever is shown.</summary>
    public NotificationKind? Kind { get; init; }
}
