using System;
using System.Threading;
using System.Threading.Tasks;
using Screenbox.Core.Enums;
using Screenbox.Core.Models;

namespace Screenbox.Core.Services;

/// <summary>Asks GitHub for the newest version's number and for release notes. It downloads an update only when told to, and never installs one.</summary>
public interface IUpdateService
{
    /// <summary>Gets this app's version, without the revision.</summary>
    Version CurrentVersion { get; }

    /// <summary>Gets the newer version the last check found, or null.</summary>
    Version? NewerVersion { get; }

    /// <summary>Gets the newer version's package, or null when there is none that this app can install by itself.</summary>
    UpdatePackage? NewerPackage { get; }

    /// <summary>Asks now. Never throws for a failed request.</summary>
    Task<UpdateState> CheckAsync(CancellationToken ct);

    /// <summary>
    /// Asks when the user has switched daily checks on and a day has passed since the last. Returns a version the user has
    /// not been told about yet, or null.
    /// </summary>
    Task<Version?> CheckDailyAsync(CancellationToken ct);

    /// <summary>
    /// Gets a version's release notes, or the newest release's when that version was never released, as with a test build. They are kept for a day, and longer while GitHub does not answer. Null when there is no answer and no copy.
    /// </summary>
    /// <param name="ct">Cancels the request.</param>
    /// <param name="version">The version, or null for this app's.</param>
    Task<ReleaseNotes?> GetReleaseNotesAsync(CancellationToken ct, Version? version = null);

    /// <summary>
    /// Downloads a package to <paramref name="path"/>, where it appears only once it is whole and is the file GitHub lists.
    /// Throws nothing but <see cref="OperationCanceledException"/>.
    /// </summary>
    /// <returns>
    /// <see cref="UpdateState.Ready"/>, <see cref="UpdateState.DownloadInterrupted"/>, <see cref="UpdateState.DownloadDamaged"/>
    /// or <see cref="UpdateState.DownloadTooLarge"/>.
    /// </returns>
    Task<UpdateState> DownloadAsync(UpdatePackage package, string path, IProgress<long> progress, CancellationToken ct);
}
