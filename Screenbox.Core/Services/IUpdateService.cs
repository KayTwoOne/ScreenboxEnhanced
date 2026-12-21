using System;
using System.Threading;
using System.Threading.Tasks;
using Screenbox.Core.Enums;

namespace Screenbox.Core.Services;

/// <summary>Asks GitHub for the newest version's number. It never downloads or installs anything.</summary>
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
}
