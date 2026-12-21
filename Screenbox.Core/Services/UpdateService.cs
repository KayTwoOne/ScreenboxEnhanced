using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Screenbox.Core.Contexts;
using Screenbox.Core.Enums;
using Screenbox.Core.Models.Serialization;
using Windows.ApplicationModel;

namespace Screenbox.Core.Services;

/// <inheritdoc cref="IUpdateService"/>
public sealed class UpdateService : IUpdateService
{
    /// <summary>Where the newest version can be read about. Fixed here, so an answer can never send the user elsewhere.</summary>
    public static readonly Uri ReleasePage = new("https://github.com/KayTwoOne/ScreenboxEnhanced/releases/latest");

    private const string Endpoint = "https://api.github.com/repos/KayTwoOne/ScreenboxEnhanced/releases/latest";

    private readonly GeneralSettingsContext _settings;
    private readonly ILogger<UpdateService> _logger;
    private readonly TimeProvider _time;

    // Not created until something is asked, so an app that never checks has nothing that can reach the network.
    private readonly Lazy<HttpClient> _client;
    private readonly Lazy<Version> _currentVersion;

    /// <inheritdoc/>
    public Version CurrentVersion => _currentVersion.Value;

    /// <inheritdoc/>
    public Version? NewerVersion => ParseVersion(_settings.LatestVersion) is { } latest && latest > CurrentVersion ? latest : null;

    public UpdateService(GeneralSettingsContext settings, ILogger<UpdateService> logger)
        : this(settings, logger, null, null, null)
    {
    }

    internal UpdateService(GeneralSettingsContext settings, ILogger<UpdateService> logger, HttpMessageHandler? handler,
        Version? currentVersion, TimeProvider? time)
    {
        _settings = settings;
        _logger = logger;
        _time = time ?? TimeProvider.System;
        _currentVersion = new Lazy<Version>(() => currentVersion ?? GetPackageVersion());
        _client = new Lazy<HttpClient>(() =>
        {
            HttpClient client = handler is null ? new HttpClient() : new HttpClient(handler);
            client.Timeout = TimeSpan.FromSeconds(15);
            client.DefaultRequestHeaders.UserAgent.ParseAdd(MetadataProviderFactory.UserAgent);
            return client;
        });
    }

    /// <inheritdoc/>
    public async Task<UpdateState> CheckAsync(CancellationToken ct)
    {
        try
        {
            string answer = await _client.Value.GetStringAsync(Endpoint, ct);
            string? tag = JsonSerializer.Deserialize(answer, MetadataJsonContext.Default.GitHubRelease)?.TagName;
            if (ParseVersion(tag) is not { } latest) return UpdateState.NoAnswer;

            _settings.LatestVersion = latest.ToString();
            _settings.LastUpdateCheck = _time.GetUtcNow().ToUnixTimeSeconds();
            return latest > CurrentVersion ? UpdateState.Available : UpdateState.UpToDate;
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            _logger.LogWarning("Could not check for a newer version ({ExceptionType}).", e.GetType().Name);
            return UpdateState.NoAnswer;
        }
    }

    /// <inheritdoc/>
    public async Task<Version?> CheckDailyAsync(CancellationToken ct)
    {
        if (!_settings.CheckForUpdates) return null;

        // A clock that has been put back must not stop the checks until it catches up.
        double sinceLast = _time.GetUtcNow().ToUnixTimeSeconds() - _settings.LastUpdateCheck;
        if (sinceLast is >= 0 and < 24 * 60 * 60) return null;

        Version? told = NewerVersion;
        return await CheckAsync(ct) is UpdateState.Available && NewerVersion != told ? NewerVersion : null;
    }

    /// <summary>Reads a release's tag, such as "v1.10.0", as numbers. A tag that is anything else is no version.</summary>
    internal static Version? ParseVersion(string? tag) =>
        Version.TryParse(tag?.TrimStart('v', 'V'), out Version? version)
            ? new Version(version.Major, version.Minor, Math.Max(version.Build, 0))
            : null;

    private static Version GetPackageVersion()
    {
        PackageVersion version = Package.Current.Id.Version;
        return new Version(version.Major, version.Minor, version.Build);
    }
}
