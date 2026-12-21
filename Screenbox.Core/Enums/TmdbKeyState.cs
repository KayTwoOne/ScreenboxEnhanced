namespace Screenbox.Core.Enums;

/// <summary>What TMDB says about the user's key.</summary>
public enum TmdbKeyState
{
    /// <summary>It has not been asked.</summary>
    Unknown,
    Works,
    Refused,

    /// <summary>TMDB could not be reached, so the key may still be right.</summary>
    NoAnswer
}
