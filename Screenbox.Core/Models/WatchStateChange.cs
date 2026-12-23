#nullable enable

namespace Screenbox.Core.Models;

/// <summary>One item's watch state before and after it was marked, so that it can be put back.</summary>
public sealed record WatchStateChange(WatchStateDto Before, WatchStateDto After);
