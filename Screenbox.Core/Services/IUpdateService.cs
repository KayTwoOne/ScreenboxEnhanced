using System;
using System.Threading;
using System.Threading.Tasks;
using Screenbox.Core.Enums;
using Screenbox.Core.Models;

namespace Screenbox.Core.Services;

/// <summary>Asks GitHub for the newest version's number and for release notes. It never downloads or installs an update.</summary>
public interface IUpdateService
{
    /// <summary>Gets this app's version, without the revision.</summary>
    Version CurrentVersion { get; }

    /// <summary>Gets the newer version the last check found, or null.</summary>
    Version? NewerVersion { get; }

    /// <summary>Asks now. Never throws for a failed request.</summary>
    Task<UpdateState> CheckAsync(CancellationToken ct);

    /// <summary>
    /// Asks when the user has switched daily checks on and a day has passed since the last. Returns a version the user has
    /// not been told about yet, or null.
    /// </summary>
    Task<Version?> CheckDailyAsync(CancellationToken ct);

    /// <summary>
    /// Gets this version's release notes, or the newest release's when this version was never released, as with a test
    /// build. They are kept for a day, and longer while GitHub does not answer. Null when there is no answer and no copy.
    /// </summary>
    Task<ReleaseNotes?> GetReleaseNotesAsync(CancellationToken ct);
}
