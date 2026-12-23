#nullable enable

using System;

namespace Screenbox.Core.Models;

/// <summary>What a version's GitHub release says about it, in Markdown.</summary>
public sealed record ReleaseNotes(Version Version, DateTimeOffset? Published, string Markdown);
