using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Screenbox.Core.Models;

namespace Screenbox.Core.Services;

/// <summary>
/// A metadata source that can also look up one season, a show's details and its cast by id. Like a search, nothing
/// throws but cancellation. Here null means "no answer", so a failure is never kept as if the show had no cast.
/// </summary>
public interface ITitleDetailsProvider : IMetadataProvider
{
    /// <summary>Finds one season of a show, given the id of any of its entries. Null when there is none, or no answer.</summary>
    Task<MetadataMatch?> FindSeasonAsync(string id, int season, CancellationToken ct);

    /// <summary>
    /// Gets a show's details, or those of the entry itself when <paramref name="name"/>, what the folder is called, is that
    /// entry's and not the show's. Null when there was no answer.
    /// </summary>
    Task<TitleDetails?> GetTitleAsync(string id, CancellationToken ct, string? name = null);

    /// <summary>
    /// Gets everyone in a season, biggest parts first, or in the entry <paramref name="id"/> names when
    /// <paramref name="season"/> is null. Empty when the source lists nobody or has no such season, null when there was
    /// no answer.
    /// </summary>
    Task<IReadOnlyList<CastCredit>?> GetCastAsync(string id, int? season, CancellationToken ct);
}
