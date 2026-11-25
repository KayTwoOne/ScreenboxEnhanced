using CommunityToolkit.Mvvm.Messaging.Messages;
using Screenbox.Core.Enums;

namespace Screenbox.Core.Messages;

/// <summary>Sent, from any thread, when the Discord activity's status changes.</summary>
public sealed class DiscordStatusChangedMessage(DiscordStatus value) : ValueChangedMessage<DiscordStatus>(value);
