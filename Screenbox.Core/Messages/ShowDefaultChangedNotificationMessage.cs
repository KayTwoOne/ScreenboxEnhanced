namespace Screenbox.Core.Messages;

/// <summary>A track became, or stopped being, a show's default.</summary>
/// <param name="TrackLabel">The track's name as the menu shows it.</param>
/// <param name="ShowName">The show's name.</param>
/// <param name="Cleared">True when the default was taken off.</param>
public sealed record ShowDefaultChangedNotificationMessage(string TrackLabel, string ShowName, bool Cleared);
