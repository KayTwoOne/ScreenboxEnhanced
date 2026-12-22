namespace Screenbox.Core.Models;

/// <summary>A folder's entry at a source.</summary>
/// <param name="Provider">The source's <see cref="Services.IMetadataProvider.Name"/>.</param>
/// <param name="Id">The entry's id there.</param>
/// <param name="Season">The season to look for from that entry, or null when the entry is exactly the folder's.</param>
/// <param name="Query">The show's name as a scan searches for it.</param>
/// <param name="IsPinned">Whether the user chose it for this very folder.</param>
public sealed record TitleMatch(string Provider, string Id, int? Season, string Query, bool IsPinned = false);
