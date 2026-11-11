using CommunityToolkit.Mvvm.Messaging.Messages;
using Screenbox.Core.ViewModels;

namespace Screenbox.Core.Messages;

/// <summary>
/// Sent just before a Resume button plays an item, so that item starts at its saved position whatever the
/// restore setting says, instead of offering the position in a notification.
/// </summary>
public sealed class ResumeRequestMessage : ValueChangedMessage<MediaViewModel>
{
    public ResumeRequestMessage(MediaViewModel value) : base(value)
    {
    }
}
