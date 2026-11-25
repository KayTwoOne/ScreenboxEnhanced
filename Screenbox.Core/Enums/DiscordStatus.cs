namespace Screenbox.Core.Enums;

/// <summary>Where the Discord activity stands, as Settings reports it.</summary>
public enum DiscordStatus
{
    /// <summary>Off, or starting and not yet known.</summary>
    None = 0,

    /// <summary>The helper is talking to Discord on this PC.</summary>
    Connected = 1,

    /// <summary>The helper is running, and no Discord answers. It keeps trying.</summary>
    DiscordNotRunning = 2,

    /// <summary>The helper could not be started, or stopped on its own.</summary>
    HelperFailed = 3
}
