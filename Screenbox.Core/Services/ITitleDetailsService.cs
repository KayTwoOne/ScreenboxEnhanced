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
    Task<TitleMatch?> FindMatchAsync(string folderPath);

    /// <summary>Gets the show's details, or null when they could not be loaded.</summary>
    Task<TitleDetails?> GetTitleAsync(TitleMatch match, CancellationToken ct);

    /// <summary>Gets everyone in the season, empty when the source lists nobody, or null when they could not be loaded.</summary>
    Task<IReadOnlyList<CastCredit>?> GetCastAsync(TitleMatch match, CancellationToken ct);
}
