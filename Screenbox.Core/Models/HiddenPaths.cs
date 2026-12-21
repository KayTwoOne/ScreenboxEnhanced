using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Screenbox.Core.Models;

/// <summary>The files and folders the user has hidden from the video library. Hiding a folder hides everything below it.</summary>
public sealed class HiddenPaths
{
    public static readonly HiddenPaths None = new([]);

    private readonly HashSet<string> _paths;

    public HiddenPaths(IEnumerable<string> paths) => _paths = new(paths.Select(Trim), StringComparer.OrdinalIgnoreCase);

    public IReadOnlyCollection<string> Paths => _paths;

    /// <summary>Whether a path, or a folder it is in, is hidden.</summary>
    public bool Contains(string? path)
    {
        if (_paths.Count == 0) return false;
        for (string? current = path; !string.IsNullOrEmpty(current); current = Path.GetDirectoryName(current))
        {
            if (_paths.Contains(Trim(current))) return true;
        }

        return false;
    }

    /// <summary>
    /// Whether a path is to be left out of what is listed around <paramref name="origin"/>. Someone who has opened a
    /// hidden file or folder anyway sees all of it.
    /// </summary>
    public bool Hides(string? path, string? origin) => Contains(path) && !Contains(origin);

    /// <summary>Gets these paths with one added or taken out.</summary>
    public HiddenPaths With(string path, bool isHidden) =>
        new(isHidden ? _paths.Append(path) : _paths.Except([Trim(path)], StringComparer.OrdinalIgnoreCase));

    internal static string Trim(string path) => path.TrimEnd('\\');
}
