using System;
using System.Collections.Generic;
using Screenbox.Core.Enums;

namespace Screenbox.Core.Models;

/// <summary>What a show's page says about it besides its folder's own name.</summary>
/// <param name="Synopsis">The summary, when the source has one.</param>
/// <param name="FirstYear">The year it started.</param>
/// <param name="LastYear">The year its newest season started or ended, or null when unknown.</param>
/// <param name="Genres">Its genres.</param>
/// <param name="LogoUrl">The show's own lettering as a picture, or null.</param>
/// <param name="ArtUrls">Wide pictures without text, best first. Null in an entry saved before there were several.</param>
/// <param name="IsFilm">Whether it is a film rather than a show.</param>
public sealed record TitleDetails(
    string? Synopsis,
    int? FirstYear,
    int? LastYear,
    IReadOnlyList<MediaGenre> Genres,
    string? LogoUrl = null,
    IReadOnlyList<string>? ArtUrls = null,
    bool IsFilm = false)
{
    /// <summary>
    /// Gets the picture for a season, or for the whole show. Each season has its own while there are enough. No source
    /// says which season a picture is from, only which show.
    /// </summary>
    public string? GetArtUrl(int? season) => ArtUrls is { Count: > 0 } urls ? urls[Math.Max(season ?? 0, 0) % urls.Count] : null;
}

/// <summary>One person playing one part.</summary>
/// <param name="Part">A number shared by everyone who plays the same part, whatever the language.</param>
/// <param name="Role">How big the part is.</param>
/// <param name="Voice">The language it is voiced in, or none for a live-action cast.</param>
/// <param name="Name">The person.</param>
/// <param name="Character">The part's name, when known.</param>
/// <param name="PhotoUrl">The person's portrait, or null when there is none.</param>
/// <param name="Note">What sets this person apart from another in the same part, such as "Young".</param>
/// <param name="Episodes">How many episodes a guest is in, or 0 when unknown.</param>
public sealed record CastCredit(
    int Part,
    CastRole Role,
    VoiceLanguage Voice,
    string Name,
    string? Character,
    string? PhotoUrl,
    string? Note = null,
    int Episodes = 0);
