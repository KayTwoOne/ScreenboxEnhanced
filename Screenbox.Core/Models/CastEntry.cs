namespace Screenbox.Core.Models;

/// <summary>One row of a cast: a person and the part they play.</summary>
/// <param name="Credit">The person and part.</param>
/// <param name="Initials">Up to two letters, shown until there is a photo.</param>
public sealed record CastEntry(CastCredit Credit, string Initials);
