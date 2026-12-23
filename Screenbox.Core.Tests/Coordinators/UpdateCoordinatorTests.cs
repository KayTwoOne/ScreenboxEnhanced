using System.Net;
using System.Security.Cryptography;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging.Abstractions;
using Screenbox.Core.Contexts;
using Screenbox.Core.Coordinators;
using Screenbox.Core.Enums;
using Screenbox.Core.Messages;
using Screenbox.Core.Services;
using Screenbox.Core.Tests.Helpers;

namespace Screenbox.Core.Tests.Coordinators;

public sealed class UpdateCoordinatorTests : IDisposable
{
    private const string Name = "KayTwoOne.ScreenboxEnhanced";
    private const string FileName = Name + "_2.0.0.0_x64.msix";

    private readonly byte[] _package = RandomNumberGenerator.GetBytes(3 * 1024 * 1024);
    private readonly TestDirectoryFixture _folder = new();
    private readonly GeneralSettingsContext _settings = new(new MemorySettingsStorage());
    private readonly UpdateContext _context = new();
    private readonly PlayerContext _player = new();
    private readonly WeakReferenceMessenger _messenger = new();
    private readonly List<NotificationMessage> _told = [];
    private readonly List<string> _installed = [];
    private Func<HttpContent>? _download;
    private Uri? _asked;
    private string? _digest;
    private string _asset = FileName;

    public UpdateCoordinatorTests() => _messenger.Register<NotificationMessage>(this, (_, message) => _told.Add(message));

    public void Dispose() => _folder.Dispose();

    private string Updates => Path.Combine(_folder.DirectoryPath, "updates");

    private UpdateCoordinator Create(string current = "1.9.0", Func<string, Task>? install = null)
    {
        var handler = new StubHttpMessageHandler((request, _) =>
        {
            HttpContent content;
            if (request.RequestUri!.Host == "api.github.com")
            {
                string digest = _digest ?? "sha256:" + Convert.ToHexString(SHA256.HashData(_package)).ToLowerInvariant();
                content = new StringContent(
                    $$"""{"tag_name":"v2.0.0","assets":[{"name":"Setup.exe","size":9},{"name":"{{_asset}}","size":{{_package.Length}},"digest":"{{digest}}","browser_download_url":"https://example.com/other.msix"}]}""");
            }
            else
            {
                _asked = request.RequestUri;
                content = _download?.Invoke() ?? new ByteArrayContent(_package);
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
        });
        var service = new UpdateService(_settings, NullLogger<UpdateService>.Instance, handler, new Version(current), null, _folder.DirectoryPath, Name);
        return new UpdateCoordinator(service, _context, _settings, _player, NullLogger<UpdateCoordinator>.Instance, _messenger,
            install ?? (path => { _installed.Add(path); return Task.CompletedTask; }), Updates);
    }

    [Test]
    public async Task ANewerVersion_IsDownloadedCheckedAndInstalledOnlyWhenAsked()
    {
        UpdateCoordinator coordinator = Create();
        bool isSaved = false;
        _messenger.Register<SuspendingMessage>(_told, (_, message) => message.Reply(Task.Run(() => isSaved = true)));

        await coordinator.CheckAsync();
        await Assert.That(_context.State).IsEqualTo(UpdateState.Available);
        await Assert.That(_context.Megabytes).IsEqualTo(3);
        await Assert.That(_asked).IsNull();

        await coordinator.DownloadAsync();
        await Assert.That(_context.State).IsEqualTo(UpdateState.Ready);
        await Assert.That(_asked!.AbsoluteUri).IsEqualTo($"https://github.com/KayTwoOne/ScreenboxEnhanced/releases/download/v2.0.0/{FileName}");
        await Assert.That(Directory.GetFiles(Updates).Select(Path.GetFileName)).IsEquivalentTo([FileName]);
        await Assert.That(_told.Single().Kind).IsEqualTo(NotificationKind.UpdateReady);
        await Assert.That(_installed).IsEmpty();

        // Closing the app now would cut the clip short.
        _player.IsSavingClip = true;
        await coordinator.InstallAsync();
        await Assert.That(_context.State).IsEqualTo(UpdateState.WaitingForClip);
        await Assert.That(_installed).IsEmpty();

        _player.IsSavingClip = false;
        await coordinator.InstallAsync();
        await Assert.That(_installed).IsEquivalentTo([Path.Combine(Updates, FileName)]);
        await Assert.That(isSaved).IsTrue();
    }

    [Test]
    public async Task ADownloadThatIsNotWholeOrNotTheListedFile_IsThrownAway()
    {
        UpdateCoordinator coordinator = Create();
        await coordinator.CheckAsync();

        _download = () => new ByteArrayContent(_package[..^1]);
        await coordinator.DownloadAsync();
        await Assert.That(_context.State).IsEqualTo(UpdateState.DownloadInterrupted);

        byte[] changed = [.. _package];
        changed[^1]++;
        foreach (byte[] wrong in new[] { changed, [.. _package, 0] })
        {
            _download = () => new ByteArrayContent(wrong);
            await coordinator.DownloadAsync();
            await Assert.That(_context.State).IsEqualTo(UpdateState.DownloadDamaged);
        }

        _download = () => throw new HttpRequestException();
        await coordinator.DownloadAsync();
        await Assert.That(_context.State).IsEqualTo(UpdateState.DownloadInterrupted);

        await Assert.That(Directory.GetFiles(Updates)).IsEmpty();
        await coordinator.InstallAsync();
        await Assert.That(_installed).IsEmpty();
        await Assert.That(_told.All(message => message.Kind == NotificationKind.UpdateFailed)).IsTrue();
    }

    [Test]
    public async Task CancelDownload_LeavesNothingBehind()
    {
        UpdateCoordinator coordinator = Create();
        await coordinator.CheckAsync();
        _download = () => new StreamContent(new CancellingStream(coordinator, _package));

        await coordinator.DownloadAsync();

        await Assert.That(_context.State).IsEqualTo(UpdateState.Available);
        await Assert.That(Directory.GetFiles(Updates)).IsEmpty();
        await Assert.That(_told).IsEmpty();
    }

    [Test]
    public async Task AFailedInstall_SaysSoAndCanBeTriedAgain()
    {
        UpdateCoordinator coordinator = Create(install: _ => throw new InvalidOperationException());
        await coordinator.CheckAsync();
        await coordinator.DownloadAsync();
        await coordinator.InstallAsync();

        await Assert.That(_context.State).IsEqualTo(UpdateState.InstallFailed);
        await Assert.That(Directory.GetFiles(Updates)).IsEmpty();

        await coordinator.DownloadAsync();
        await Assert.That(_context.State).IsEqualTo(UpdateState.Ready);
    }

    [Test]
    public async Task ACopyUnderAnotherName_OrWithoutADigest_IsSentToTheDownloadPage()
    {
        _asset = "Someone.Else_2.0.0.0_x64.msix";
        await Create().CheckAsync();
        await Assert.That(_context.State).IsEqualTo(UpdateState.Available);
        await Assert.That(_context.Megabytes).IsEqualTo(0);

        _asset = FileName;
        foreach (string digest in new[] { "", "md5:00", "sha256:zz" })
        {
            _digest = digest;
            UpdateCoordinator coordinator = Create();
            await coordinator.CheckAsync();
            await Assert.That(_context.Megabytes).IsEqualTo(0);
            await coordinator.DownloadAsync();
            await Assert.That(_asked).IsNull();
        }
    }

    [Test]
    public async Task StartAsync_FindsAFinishedDownloadAndTidiesUpAfterAnUpdate()
    {
        Directory.CreateDirectory(Updates);
        string ready = Path.Combine(Updates, FileName);
        foreach (string name in new[] { FileName, FileName + ".partial", Name + "_1.9.5.0_x64.msix", Name + "_1.8.0.0_x64.msix" })
        {
            await File.WriteAllBytesAsync(Path.Combine(Updates, name), [0]);
        }

        // The first run of all says nothing about an update.
        UpdateCoordinator coordinator = Create();
        await coordinator.StartAsync();
        await Assert.That(_context.State).IsEqualTo(UpdateState.Ready);
        await Assert.That(_context.NewerVersion).IsEqualTo(new Version(2, 0, 0));
        await Assert.That(Directory.GetFiles(Updates)).IsEquivalentTo([ready]);
        await Assert.That(_told).IsEmpty();
        await coordinator.InstallAsync();
        await Assert.That(_installed).IsEquivalentTo([ready]);

        _context.State = UpdateState.Unknown;
        await Create("2.0.0").StartAsync();
        await Assert.That(_context.State).IsEqualTo(UpdateState.Unknown);
        await Assert.That(Directory.GetFiles(Updates)).IsEmpty();
        await Assert.That(_told.Single().Kind).IsEqualTo(NotificationKind.UpdateInstalled);
        await Assert.That(_told.Single().Title).IsEqualTo("2.0.0");
    }

    [Test]
    public async Task StartAsync_TheDailyCheckOffersTheDownload()
    {
        _settings.CheckForUpdates = true;
        await Create().StartAsync();
        await Assert.That(_told.Single().Kind).IsEqualTo(NotificationKind.UpdateAvailable);
        await Assert.That(_asked).IsNull();

        await ((IAsyncRelayCommand)_told[0].ActionCommand!).ExecuteAsync(null);
        await Assert.That(_context.State).IsEqualTo(UpdateState.Ready);
    }

    [Test]
    public async Task StartAsync_NoticesAFileAddedToAVersionAlreadyTold()
    {
        _digest = "";
        await Create().CheckAsync();
        await Assert.That(_context.Megabytes).IsEqualTo(0);

        _digest = null;
        _settings.CheckForUpdates = true;
        _settings.LastUpdateCheck = default;
        await Create().StartAsync();
        await Assert.That(_context.State).IsEqualTo(UpdateState.Available);
        await Assert.That(_context.Megabytes).IsEqualTo(3);
        await Assert.That(_told).IsEmpty();
    }

    [Test]
    public async Task StartAsync_DropsADownloadThatIsNoLongerTheNewest()
    {
        await Create().CheckAsync();
        Directory.CreateDirectory(Updates);
        await File.WriteAllBytesAsync(Path.Combine(Updates, Name + "_1.9.5.0_x64.msix"), [0]);

        await Create().StartAsync();
        await Assert.That(_context.State).IsEqualTo(UpdateState.Available);
        await Assert.That(_context.NewerVersion).IsEqualTo(new Version(2, 0, 0));
        await Assert.That(Directory.GetFiles(Updates)).IsEmpty();
    }

    [Test]
    public async Task CancelDownload_WhileTheConnectionFails_StillEndsTheDownload()
    {
        UpdateCoordinator coordinator = Create();
        await coordinator.CheckAsync();
        _download = () => new StreamContent(new CancellingStream(coordinator, _package) { Fails = true });

        await coordinator.DownloadAsync();

        await Assert.That(_context.State).IsEqualTo(UpdateState.Available);
    }

    /// <summary>Has the user press Cancel in the middle of the download.</summary>
    private sealed class CancellingStream(UpdateCoordinator coordinator, byte[] bytes) : MemoryStream(bytes)
    {
        public bool Fails { get; init; }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (Position > 0) coordinator.CancelDownload();
            if (Position > 0 && Fails) return ValueTask.FromException<int>(new IOException());
            return cancellationToken.IsCancellationRequested ? ValueTask.FromCanceled<int>(cancellationToken) : base.ReadAsync(buffer, cancellationToken);
        }
    }
}
