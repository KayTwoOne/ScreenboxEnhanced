using System.Collections.Generic;
using System.Threading.Tasks;

namespace Screenbox.Core.Services;

/// <summary>Durable storage for what the user has hidden from the video library.</summary>
public interface IHiddenPathsStore
{
    /// <summary>Every hidden file and folder.</summary>
    Task<List<string>> ListHiddenPathsAsync();

    /// <summary>Saves that a file or folder is hidden, or that it no longer is.</summary>
    Task SetPathHiddenAsync(string path, bool isHidden);
}
