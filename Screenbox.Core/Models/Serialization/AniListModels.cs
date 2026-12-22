using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Screenbox.Core.Models.Serialization;

/// <summary>Request envelope for AniList's GraphQL endpoint: a query document plus its variables.</summary>
public sealed class AniListRequest
{
    [JsonPropertyName("query")]
    public string Query { get; set; } = string.Empty;

    [JsonPropertyName("variables")]
    public AniListVariables Variables { get; set; } = new();
}

public sealed class AniListVariables
{
    [JsonPropertyName("q")]
    public string Q { get; set; } = string.Empty;
}

/// <summary>
/// Response envelope for AniList's GraphQL endpoint. AniList signals a failed query with an
/// HTTP 200 status and a populated <see cref="Errors"/> array rather than a non-2xx status, so
/// callers must check both <see cref="Errors"/> and a null <see cref="Data"/> independently of
/// the HTTP status code.
/// </summary>
public sealed class AniListResponse
{
    [JsonPropertyName("data")]
    public AniListData? Data { get; set; }

    [JsonPropertyName("errors")]
    public List<AniListError>? Errors { get; set; }
}

public sealed class AniListError
{
    [JsonPropertyName("message")]
    public string? Message { get; set; }
}

public sealed class AniListData
{
    [JsonPropertyName("Page")]
    public AniListPage? Page { get; set; }
}

public sealed class AniListPage
{
    [JsonPropertyName("media")]
    public List<AniListMedia>? Media { get; set; }
}

public sealed class AniListMedia
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("title")]
    public AniListTitle? Title { get; set; }

    [JsonPropertyName("description")]
    public string? Description { get; set; }

    [JsonPropertyName("startDate")]
    public AniListFuzzyDate? StartDate { get; set; }

    [JsonPropertyName("coverImage")]
    public AniListCoverImage? CoverImage { get; set; }

    /// <summary>ANIME or MANGA. A show's relations include the books it is taken from.</summary>
    [JsonPropertyName("type")]
    public string? Type { get; set; }

    [JsonPropertyName("format")]
    public string? Format { get; set; }

    [JsonPropertyName("episodes")]
    public int? Episodes { get; set; }

    [JsonPropertyName("genres")]
    public List<string?>? Genres { get; set; }

    [JsonPropertyName("endDate")]
    public AniListFuzzyDate? EndDate { get; set; }

    [JsonPropertyName("bannerImage")]
    public string? BannerImage { get; set; }

    [JsonPropertyName("relations")]
    public AniListRelations? Relations { get; set; }

    [JsonPropertyName("characters")]
    public AniListCharacters? Characters { get; set; }
}

public sealed class AniListRelations
{
    [JsonPropertyName("edges")]
    public List<AniListRelation>? Edges { get; set; }
}

public sealed class AniListRelation
{
    [JsonPropertyName("relationType")]
    public string? RelationType { get; set; }

    [JsonPropertyName("node")]
    public AniListMedia? Node { get; set; }
}

public sealed class AniListCharacters
{
    [JsonPropertyName("pageInfo")]
    public AniListPageInfo? PageInfo { get; set; }

    [JsonPropertyName("edges")]
    public List<AniListCharacterEdge>? Edges { get; set; }
}

/// <summary>Only <see cref="HasNextPage"/> can be trusted: AniList's totals are guesses.</summary>
public sealed class AniListPageInfo
{
    [JsonPropertyName("hasNextPage")]
    public bool HasNextPage { get; set; }
}

public sealed class AniListCharacterEdge
{
    /// <summary>MAIN, SUPPORTING or BACKGROUND.</summary>
    [JsonPropertyName("role")]
    public string? Role { get; set; }

    [JsonPropertyName("node")]
    public AniListPerson? Node { get; set; }

    [JsonPropertyName("ja")]
    public List<AniListVoice>? Japanese { get; set; }

    [JsonPropertyName("en")]
    public List<AniListVoice>? English { get; set; }
}

public sealed class AniListVoice
{
    [JsonPropertyName("roleNotes")]
    public string? RoleNotes { get; set; }

    [JsonPropertyName("voiceActor")]
    public AniListPerson? VoiceActor { get; set; }
}

/// <summary>A voice actor, or a character.</summary>
public sealed class AniListPerson
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("name")]
    public AniListPersonName? Name { get; set; }

    [JsonPropertyName("image")]
    public AniListCoverImage? Image { get; set; }
}

public sealed class AniListPersonName
{
    [JsonPropertyName("full")]
    public string? Full { get; set; }
}

public sealed class AniListTitle
{
    [JsonPropertyName("romaji")]
    public string? Romaji { get; set; }

    [JsonPropertyName("english")]
    public string? English { get; set; }
}

public sealed class AniListFuzzyDate
{
    [JsonPropertyName("year")]
    public int? Year { get; set; }

    [JsonPropertyName("month")]
    public int? Month { get; set; }

    [JsonPropertyName("day")]
    public int? Day { get; set; }
}

public sealed class AniListCoverImage
{
    /// <summary>The largest cover AniList serves; preferred over <see cref="Large"/> when present.</summary>
    [JsonPropertyName("extraLarge")]
    public string? ExtraLarge { get; set; }

    /// <summary>The ~230x325 cover; the fallback for entries without an extra-large one.</summary>
    [JsonPropertyName("large")]
    public string? Large { get; set; }
}
