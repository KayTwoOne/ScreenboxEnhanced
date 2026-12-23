using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging;
using Screenbox.Core.Contexts;
using Screenbox.Core.Enums;
using Screenbox.Core.Messages;
using Screenbox.Core.Models;
using Screenbox.Core.Services;
using Windows.ApplicationModel.ExtendedExecution;
using Windows.Management.Deployment;
using Windows.Storage;

namespace Screenbox.Core.Coordinators;

/// <inheritdoc cref="IUpdateCoordinator"/>
public sealed class UpdateCoordinator : IUpdateCoordinator
{
    private readonly IUpdateService _updateService;
    private readonly UpdateContext _context;
    private readonly GeneralSettingsContext _settings;
    private readonly PlayerContext _playerContext;
    private readonly ILogger<UpdateCoordinator> _logger;
    private readonly IMessenger _messenger;
    private readonly Func<string, Task> _install;
    private readonly string? _folder;
    private CancellationTokenSource? _downloading;

    // The downloaded package, once it has been checked.
    private string? _readyPath;

    private string Folder => _folder ?? Path.Combine(ApplicationData.Current.LocalCacheFolder.Path, "updates");

    public UpdateCoordinator(IUpdateService updateService, UpdateContext context, GeneralSettingsContext settings,
        PlayerContext playerContext, ILogger<UpdateCoordinator> logger)
        : this(updateService, context, settings, playerContext, logger, WeakReferenceMessenger.Default, InstallPackageAsync, null)
    {
    }

    internal UpdateCoordinator(IUpdateService updateService, UpdateContext context, GeneralSettingsContext settings,
        PlayerContext playerContext, ILogger<UpdateCoordinator> logger, IMessenger messenger, Func<string, Task> install, string? folder)
    {
        _updateService = updateService;
        _context = context;
        _settings = settings;
        _playerContext = playerContext;
        _logger = logger;
        _messenger = messenger;
        _install = install;
        _folder = folder;
    }

    /// <inheritdoc/>
    public async Task StartAsync()
    {
        try
        {
            ShowNewer(_updateService.NewerVersion is null ? UpdateState.Unknown : UpdateState.Available);
            Version current = _updateService.CurrentVersion;
            Version? last = UpdateService.ParseVersion(_settings.LastRunVersion);
            _settings.LastRunVersion = current.ToString();
            if (last is not null && last < current) Notify(NotificationKind.UpdateInstalled, current, NotificationLevel.Success);

            if (await Task.Run(FindReady) is { } ready)
            {
                _readyPath = ready.Path;
                _context.NewerVersion = ready.Version;
                _context.State = UpdateState.Ready;
            }

            if (await _updateService.CheckDailyAsync(CancellationToken.None) is { } version && !IsBusy
                && !(_context.State is UpdateState.Ready && version <= _context.NewerVersion))
            {
                ShowNewer(UpdateState.Available);
                if (!_context.IsOnScreen())
                {
                    Notify(NotificationKind.UpdateAvailable, version, action: _updateService.NewerPackage is null ? null : DownloadAsync);
                }
            }
            else if (_context.State is UpdateState.Available)
            {
                // Told already, but its file may have been added or the release withdrawn since.
                ShowNewer(_updateService.NewerVersion is null ? UpdateState.Unknown : UpdateState.Available);
            }
        }
        catch (Exception e)
        {
            _logger.LogError(e, "Failed to look for an update.");
        }
    }

    /// <inheritdoc/>
    public async Task CheckAsync()
    {
        if (IsBusy) return;
        _context.State = UpdateState.Checking;
        ShowNewer(await _updateService.CheckAsync(CancellationToken.None));
    }

    /// <inheritdoc/>
    public async Task DownloadAsync()
    {
        if (IsBusy || _updateService.NewerPackage is not { } package) return;
        using CancellationTokenSource downloading = new();
        _downloading = downloading;
        _context.NewerVersion = package.Version;
        _context.Megabytes = ToMegabytes(package.Size);
        _context.DownloadedMegabytes = 0;
        _context.State = UpdateState.Downloading;
        using ExtendedExecutionSession? session = await KeepRunningAsync();
        try
        {
            string path = Path.Combine(Folder, package.FileName);
            var progress = new Progress<long>(bytes => _context.DownloadedMegabytes = ToMegabytes(bytes));
            UpdateState state = await _updateService.DownloadAsync(package, path, progress, downloading.Token);
            _readyPath = state is UpdateState.Ready ? path : null;
            _context.State = state;
            if (_context.IsOnScreen()) return;
            if (state is UpdateState.Ready) Notify(NotificationKind.UpdateReady, package.Version, action: InstallAsync);
            else Notify(NotificationKind.UpdateFailed, package.Version, NotificationLevel.Error);
        }
        catch (Exception) when (downloading.IsCancellationRequested)
        {
            _context.State = UpdateState.Available;
        }
        finally
        {
            _downloading = null;
        }
    }

    /// <inheritdoc/>
    public void CancelDownload() => _downloading?.Cancel();

    /// <inheritdoc/>
    public async Task InstallAsync()
    {
        if (IsBusy || _readyPath is not { } path || _context.NewerVersion is not { } version) return;

        // Installing closes the app, and would leave half a clip behind.
        if (_playerContext.IsSavingClip)
        {
            _context.State = UpdateState.WaitingForClip;
            if (!_context.IsOnScreen()) Notify(NotificationKind.UpdateWaitsForClip, version, NotificationLevel.Warning);
            return;
        }

        _context.State = UpdateState.Installing;
        try
        {
            _playerContext.MediaPlayer?.Pause();
            await Task.WhenAll(_messenger.Send<SuspendingMessage>().Responses);
        }
        catch (Exception e)
        {
            // Windows also suspends the app before it closes it, which saves the same things.
            _logger.LogError(e, "Failed to save the playback position before an update.");
        }

        try
        {
            await _install(path);
        }
        catch (Exception e)
        {
            _logger.LogError("Windows could not install an update (0x{HResult:X8}).", e.HResult);

            // Fetched again next time, in case the file is what is wrong.
            _readyPath = null;
            TryDelete(path);
            _context.State = UpdateState.InstallFailed;
            if (!_context.IsOnScreen()) Notify(NotificationKind.UpdateFailed, version, NotificationLevel.Error);
        }
    }

    private bool IsBusy => _context.State is UpdateState.Checking or UpdateState.Downloading or UpdateState.Installing;

    private void ShowNewer(UpdateState state)
    {
        // A download that is ready stays ready, unless it is no longer the newest.
        Version? newer = _updateService.NewerVersion;
        if (_readyPath is not null && _context.NewerVersion is { } ready && (newer is null || newer <= ready))
        {
            _context.State = UpdateState.Ready;
            return;
        }

        _context.NewerVersion = newer;
        _context.Megabytes = _updateService.NewerPackage is { } package ? ToMegabytes(package.Size) : 0;
        _context.State = state;
    }

    private void Notify(NotificationKind kind, Version version, NotificationLevel level = NotificationLevel.Info, Func<Task>? action = null) =>
        _messenger.Send(new NotificationMessage(level, kind, title: version.ToString(),
            actionCommand: action is null ? null : new AsyncRelayCommand(() =>
            {
                _messenger.Send<CloseNotificationMessage>();
                return action();
            })).SetDuration(TimeSpan.FromSeconds(15)));

    private static int ToMegabytes(long bytes) => (int)Math.Round(bytes / (1024d * 1024));

    /// <summary>Gets the newest finished download, and deletes the rest.</summary>
    private (string Path, Version Version)? FindReady()
    {
        if (!Directory.Exists(Folder)) return null;
        (string Path, Version Version)? ready = null;
        foreach (string path in Directory.GetFiles(Folder))
        {
            // "Name_1.6.0.0_x64.msix". One still being downloaded ends in ".partial".
            Version? version = path.EndsWith(".msix", StringComparison.OrdinalIgnoreCase)
                ? UpdateService.ParseVersion(Path.GetFileName(path).Split('_').ElementAtOrDefault(1))
                : null;
            if (version is null || version <= _updateService.CurrentVersion || version < _updateService.NewerVersion || version <= ready?.Version)
            {
                TryDelete(path);
                continue;
            }

            if (ready is { } older) TryDelete(older.Path);
            ready = (path, version);
        }

        return ready;
    }

    private void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Still in use, so it goes at the next start.
            _logger.LogWarning("Could not delete a downloaded update ({ExceptionType}).", e.GetType().Name);
        }
    }

    /// <summary>Asks Windows not to pause the app while it is minimised, which would break the connection.</summary>
    private async Task<ExtendedExecutionSession?> KeepRunningAsync()
    {
        try
        {
            var session = new ExtendedExecutionSession { Reason = ExtendedExecutionReason.Unspecified };
            session.Revoked += (_, _) => { };
            await session.RequestExtensionAsync();
            return session;
        }
        catch (Exception e)
        {
            _logger.LogWarning("Windows may pause the download ({ExceptionType}).", e.GetType().Name);
            return null;
        }
    }

    private static async Task InstallPackageAsync(string path)
    {
        DeploymentResult result = await new PackageManager().AddPackageAsync(new Uri(path), null, DeploymentOptions.ForceApplicationShutdown);
        if (result.ExtendedErrorCode is { } error) throw error;
    }
}
