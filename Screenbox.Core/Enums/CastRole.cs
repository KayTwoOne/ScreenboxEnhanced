namespace Screenbox.Core.Enums;

/// <summary>How big a part is, in the order the parts are listed.</summary>
public enum CastRole
{
    Main,
    Supporting,
    Smaller,
    Guest
}

/// <summary>The language a part is voiced in.</summary>
public enum VoiceLanguage
{
    /// <summary>A person on screen, with no choice of voices.</summary>
    None,
    Japanese,
    English
}
