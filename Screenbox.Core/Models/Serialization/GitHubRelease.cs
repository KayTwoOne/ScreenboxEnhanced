using System;
using System.Text.Json.Serialization;

namespace Screenbox.Core.Models.Serialization;

/// <summary>The parts of a GitHub release the app reads.</summary>
public sealed class GitHubRelease
{
    [JsonPropertyName("tag_name")]
    public string? TagName { get; set; }

    [JsonPropertyName("body")]
    public string? Body { get; set; }

    [JsonPropertyName("published_at")]
    public DateTimeOffset? PublishedAt { get; set; }
}
