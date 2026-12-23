using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Screenbox.Core.Contexts;
using Screenbox.Core.Enums;
using Screenbox.Core.Models;
using Screenbox.Core.Models.Serialization;
using Windows.ApplicationModel;
using Windows.Storage;

namespace Screenbox.Core.Services;

/// <inheritdoc cref="IUpdateService"/>
public sealed class UpdateService : IUpdateService
{
    /// <summary>Where the newest version can be read about. Fixed here, so an answer can never send the user elsewhere.</summary>
    public static readonly Uri ReleasePage = new("https://github.com/KayTwoOne/ScreenboxEnhanced/releases/latest");

    private const string DownloadPage = "https://github.com/KayTwoOne/ScreenboxEnhanced/releases/download";
    private const long MaxPackageSize = 500 * 1024 * 1024;
    private const int DiskFull = unchecked((int)0x80070070);
    private const string DigestPrefix = "sha256:";

    // A connection that says nothing for this long is gone, however slow it was before.
    private static readonly TimeSpan StallLimit = TimeSpan.FromSeconds(30);

    private const string Endpoint = "https://api.github.com/repos/KayTwoOne/ScreenboxEnhanced/releases";

    private readonly GeneralSettingsContext _settings;
    private readonly ILogger<UpdateService> _logger;
    private readonly TimeProvider _time;
    private readonly string? _cacheFolder;

    // Not created until something is asked, so an app that never checks has nothing that can reach the network.
    private readonly Lazy<HttpClient> _client;
    private readonly Lazy<Version> _currentVersion;
    private readonly Lazy<(string Name, string Architecture)> _package;

    /// <inheritdoc/>
    public Version CurrentVersion => _currentVersion.Value;

    /// <inheritdoc/>
    public Version? NewerVersion => ParseVersion(_settings.LatestVersion) is { } latest && latest > CurrentVersion ? latest : null;

    /// <inheritdoc/>
    public UpdatePackage? NewerPackage
    {
        get
        {
            if (NewerVersion is not { } version || _settings.LatestPackage.Split(' ') is not [{ } size, { } sha256]
                || !long.TryParse(size, CultureInfo.InvariantCulture, out long bytes)) return null;

            // Put together here, so no answer can send the app to another place for its file.
            string fileName = GetFileName(version);
            return new UpdatePackage(version, fileName, new Uri($"{DownloadPage}/v{version}/{fileName}"), bytes, sha256);
        }
    }

    public UpdateService(GeneralSettingsContext settings, ILogger<UpdateService> logger)
        : this(settings, logger, null, null, null)
    {
    }

    internal UpdateService(GeneralSettingsContext settings, ILogger<UpdateService> logger, HttpMessageHandler? handler,
        Version? currentVersion, TimeProvider? time, string? cacheFolder = null, string? packageName = null)
    {
        _settings = settings;
        _logger = logger;
        _time = time ?? TimeProvider.System;
        _cacheFolder = cacheFolder;
        _currentVersion = new Lazy<Version>(() => currentVersion ?? GetPackageVersion());
        _package = new Lazy<(string, string)>(() => packageName is null
            ? (Package.Current.Id.Name, Package.Current.Id.Architecture.ToString().ToLowerInvariant())
            : (packageName, "x64"));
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
            string answer = await _client.Value.GetStringAsync($"{Endpoint}/latest", ct);
            GitHubRelease? release = JsonSerializer.Deserialize(answer, MetadataJsonContext.Default.GitHubRelease);
            if (ParseVersion(release?.TagName) is not { } latest) return UpdateState.NoAnswer;

            _settings.LatestVersion = latest.ToString();
            _settings.LatestPackage = latest > CurrentVersion ? DescribePackage(release!, latest) : string.Empty;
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

    /// <inheritdoc/>
    public async Task<ReleaseNotes?> GetReleaseNotesAsync(CancellationToken ct, Version? version = null)
    {
        version ??= CurrentVersion;

        // A file, because one stored setting holds only 8 KB.
        string path = Path.Combine(_cacheFolder ?? ApplicationData.Current.LocalCacheFolder.Path, $"release-notes-{version}.json");
        (ReleaseNotes? kept, bool isFresh) = await ReadKeptNotesAsync(path, ct);
        if (isFresh) return kept;

        string answer;
        ReleaseNotes? notes;
        try
        {
            try
            {
                answer = await _client.Value.GetStringAsync($"{Endpoint}/tags/v{version}", ct);
            }
            catch (HttpRequestException e) when (e.StatusCode == HttpStatusCode.NotFound)
            {
                answer = await _client.Value.GetStringAsync($"{Endpoint}/latest", ct);
            }

            notes = ParseNotes(answer);
            if (notes is null) return kept;
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            _logger.LogWarning("Could not get the release notes ({ExceptionType}).", e.GetType().Name);
            return kept;
        }

        try
        {
            await File.WriteAllTextAsync(path, answer, ct);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning("Could not keep the release notes ({ExceptionType}).", e.GetType().Name);
        }

        return notes;
    }

    /// <inheritdoc/>
    public async Task<UpdateState> DownloadAsync(UpdatePackage package, string path, IProgress<long> progress, CancellationToken ct)
    {
        string partial = path + ".partial";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using HttpResponseMessage response = await _client.Value.GetAsync(package.Address, HttpCompletionOption.ResponseHeadersRead, ct);
            response.EnsureSuccessStatusCode();
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            long total = 0;
            await using (Stream input = await response.Content.ReadAsStreamAsync(ct))
            await using (var output = new FileStream(partial, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var stall = CancellationTokenSource.CreateLinkedTokenSource(ct))
            {
                byte[] buffer = new byte[128 * 1024];
                while (true)
                {
                    stall.CancelAfter(StallLimit);
                    int read = await input.ReadAsync(buffer, stall.Token);
                    if (read == 0) break;
                    total += read;
                    if (total > package.Size) return UpdateState.DownloadDamaged;
                    hash.AppendData(buffer, 0, read);
                    await output.WriteAsync(buffer.AsMemory(0, read), ct);
                    progress.Report(total);
                }
            }

            if (total < package.Size) return UpdateState.DownloadInterrupted;
            if (!string.Equals(Convert.ToHexString(hash.GetHashAndReset()), package.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogError("A downloaded update is not the file GitHub lists.");
                return UpdateState.DownloadDamaged;
            }

            File.Move(partial, path, overwrite: true);
            return UpdateState.Ready;
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            _logger.LogWarning("Could not download an update ({ExceptionType}, 0x{HResult:X8}).", e.GetType().Name, e.HResult);
            return e.HResult == DiskFull ? UpdateState.DownloadTooLarge : UpdateState.DownloadInterrupted;
        }
        finally
        {
            try
            {
                File.Delete(partial);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // Goes at the next start instead.
            }
        }
    }

    private string GetFileName(Version version) => $"{_package.Value.Name}_{version}.0_{_package.Value.Architecture}.msix";

    /// <summary>
    /// Gets the size and SHA-256 of the release's package for this very app, or nothing. A copy under another name, such as
    /// a development build, finds none, because Windows would install the package beside it and not over it.
    /// </summary>
    private string DescribePackage(GitHubRelease release, Version version) =>
        release.TagName == $"v{version}"
        && release.Assets?.FirstOrDefault(asset => asset.Name == GetFileName(version)) is { Size: > 0 and <= MaxPackageSize, Digest: { } digest } asset
        && digest.StartsWith(DigestPrefix, StringComparison.Ordinal) && digest[DigestPrefix.Length..] is { Length: 64 } sha256 && sha256.All(char.IsAsciiHexDigit)
            ? $"{asset.Size.ToString(CultureInfo.InvariantCulture)} {sha256}"
            : string.Empty;

    /// <summary>Reads the kept notes, and whether they are recent enough not to ask again. Notes are sometimes corrected.</summary>
    private async Task<(ReleaseNotes? Notes, bool IsFresh)> ReadKeptNotesAsync(string path, CancellationToken ct)
    {
        try
        {
            if (!File.Exists(path)) return (null, false);
            TimeSpan age = _time.GetUtcNow().UtcDateTime - File.GetLastWriteTimeUtc(path);
            ReleaseNotes? notes = ParseNotes(await File.ReadAllTextAsync(path, ct));
            return (notes, notes is not null && age >= TimeSpan.Zero && age < TimeSpan.FromDays(1));
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            // A damaged or locked copy is only a reason to ask GitHub.
            _logger.LogWarning("Could not read the kept release notes ({ExceptionType}).", e.GetType().Name);
            return (null, false);
        }
    }

    private static ReleaseNotes? ParseNotes(string answer) =>
        JsonSerializer.Deserialize(answer, MetadataJsonContext.Default.GitHubRelease) is { Body.Length: > 0 } release
        && ParseVersion(release.TagName) is { } version
            ? new ReleaseNotes(version, release.PublishedAt, release.Body)
            : null;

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
