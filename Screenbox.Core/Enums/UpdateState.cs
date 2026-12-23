namespace Screenbox.Core.Enums;

/// <summary>What is known about a newer version of the app.</summary>
public enum UpdateState
{
    /// <summary>Not asked yet.</summary>
    Unknown,

    /// <summary>This is the newest version.</summary>
    UpToDate,

    /// <summary>There is a newer version.</summary>
    Available,

    /// <summary>GitHub gave no usable answer.</summary>
    NoAnswer,

    /// <summary>Waiting for GitHub's answer.</summary>
    Checking,

    /// <summary>The newer version is arriving.</summary>
    Downloading,

    /// <summary>The connection was lost during the download.</summary>
    DownloadInterrupted,

    /// <summary>What arrived is not the file GitHub lists.</summary>
    DownloadDamaged,

    /// <summary>The download did not fit on the disk.</summary>
    DownloadTooLarge,

    /// <summary>The newer version has been downloaded and checked.</summary>
    Ready,

    /// <summary>Ready, but a clip is still being saved.</summary>
    WaitingForClip,

    /// <summary>Windows is installing the newer version, and is about to close the app.</summary>
    Installing,

    /// <summary>Windows could not install the newer version.</summary>
    InstallFailed
}
