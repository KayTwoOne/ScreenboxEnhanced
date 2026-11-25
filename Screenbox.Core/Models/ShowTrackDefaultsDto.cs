namespace Screenbox.Core.Models;

/// <summary>A track the user chose: its name and language as the file gave them, or subtitles turned off.</summary>
/// <param name="Label">The track's name as the track menu shows it.</param>
/// <param name="Language">The language's display name, or empty when the file gives none.</param>
/// <param name="LanguageTag">The BCP-47 tag, or empty when the file gives none.</param>
/// <param name="IsOff">True for subtitles turned off.</param>
public sealed record TrackPreference(string Label, string Language, string LanguageTag, bool IsOff = false);

/// <summary>The audio and subtitle tracks a show starts with. Either may be unset.</summary>
/// <param name="ShowPath">The show's folder: the one above its seasons.</param>
/// <param name="ShowName">The show's name, which finds the same show in a folder elsewhere.</param>
/// <param name="Audio">The audio default, or null.</param>
/// <param name="Subtitle">The subtitle default, or null.</param>
public sealed record ShowTrackDefaultsDto(string ShowPath, string ShowName, TrackPreference? Audio, TrackPreference? Subtitle);
