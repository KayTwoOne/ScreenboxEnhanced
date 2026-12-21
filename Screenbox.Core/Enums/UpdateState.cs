namespace Screenbox.Core.Enums;

/// <summary>What is known about a newer version of the app.</summary>
public enum UpdateState
{
    /// <summary>Not asked yet.</summary>
    Unknown,

    /// <summary>This is the newest version.</summary>
    UpToDate,

    /// <summary>There is a newer version.</summary>
    Available,

    /// <summary>GitHub gave no usable answer.</summary>
    NoAnswer
}
