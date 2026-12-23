using System.Threading.Tasks;

namespace Screenbox.Core.Coordinators;

/// <summary>
/// Downloads and installs a newer version when the user asks for it. <see cref="Contexts.UpdateContext"/> says how that is going.
/// None of these throw.
/// </summary>
public interface IUpdateCoordinator
{
    /// <summary>
    /// Finds a download that was finished before, deletes what is left of older ones, and says so when the app has been
    /// updated since it last ran. Then asks for a newer version, if that is due.
    /// </summary>
    Task StartAsync();

    /// <summary>Asks GitHub for the newest version.</summary>
    Task CheckAsync();

    /// <summary>Downloads the newer version and checks it.</summary>
    Task DownloadAsync();

    /// <summary>Stops the download and throws away what has arrived.</summary>
    void CancelDownload();

    /// <summary>Saves the place in the video, then has Windows install the downloaded version, which closes the app.</summary>
    Task InstallAsync();
}
