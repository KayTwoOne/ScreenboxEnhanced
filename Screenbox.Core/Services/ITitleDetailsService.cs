using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Screenbox.Core.Models;

namespace Screenbox.Core.Services;

/// <summary>
/// Looks up what a show's and a season's pages say about them. Nothing is asked for while online metadata is off. An
/// answer is kept, and an old one is used when there is no connection.
/// </summary>
public interface ITitleDetailsService
{
    /// <summary>
    /// Finds which show, and which season of it, a folder is. Null when it has no match, its source is switched off or
    /// cannot say more, or online metadata is off.
    /// </summary>
    /// <param name="folderPath">The folder.</param>
    /// <param name="isFilm">Whether it holds one film, as a film is the wrong match for a show.</param>
    Task<TitleMatch?> FindMatchAsync(string folderPath, bool isFilm = false);

    /// <summary>Gets the show's details, or null when they could not be loaded.</summary>
    Task<TitleDetails?> GetTitleAsync(TitleMatch match, CancellationToken ct);

    /// <summary>
    /// Gets the summary of a video, and the addresses of a wide picture without words and of its logo: its film's, or those
    /// of the show its folder belongs to. Each is null when there is none, and all when it has no match or online metadata
    /// is off.
    /// </summary>
    /// <param name="filePath">The video.</param>
    /// <param name="isEpisode">Whether its name gives an episode, in which case a film is the wrong match.</param>
    Task<(string? Summary, string? ArtUrl, string? LogoUrl)> GetVideoIntroAsync(string filePath, bool isEpisode, CancellationToken ct);

    /// <summary>Gets everyone in the season or film, empty when the source lists nobody, or null when they could not be loaded.</summary>
    Task<IReadOnlyList<CastCredit>?> GetCastAsync(TitleMatch match, CancellationToken ct);
}
