using System.Text.Json.Serialization;

namespace Screenbox.Core.Models.Serialization;

/// <summary>The one part of a GitHub release the update check reads.</summary>
public sealed class GitHubRelease
{
    [JsonPropertyName("tag_name")]
    public string? TagName { get; set; }
}
