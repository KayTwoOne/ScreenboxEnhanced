using System.Threading.Tasks;

namespace Screenbox.Core.Services;

/// <summary>Hides files and folders from the video library and shows them again. The files are never touched.</summary>
public interface IHiddenPathsService
{
    /// <summary>Reads what is hidden into the library context. Only the first successful call does anything.</summary>
    Task LoadAsync();

    /// <summary>Hides a file or folder, or shows it again, everywhere at once. Says so in a notification if that fails.</summary>
    /// <returns>Whether it was saved.</returns>
    Task<bool> SetHiddenAsync(string path, bool isHidden);
}
