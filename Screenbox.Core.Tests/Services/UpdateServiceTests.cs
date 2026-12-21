using System;
using System.Net;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Screenbox.Core.Contexts;
using Screenbox.Core.Enums;
using Screenbox.Core.Services;
using Screenbox.Core.Tests.Helpers;

namespace Screenbox.Core.Tests.Services;

public sealed class UpdateServiceTests
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 21, 9, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private readonly GeneralSettingsContext _settings = new(new MemorySettingsStorage());
    private readonly Clock _clock = new();

    private UpdateService Create(StubHttpMessageHandler handler, string current = "1.9.0") =>
        new(_settings, NullLogger<UpdateService>.Instance, handler, new Version(current), _clock);

    private static StubHttpMessageHandler Latest(string tag) => new(HttpStatusCode.OK, $$"""{"tag_name":"{{tag}}","html_url":"https://example.com"}""");

    [Test]
    [Arguments("v1.10.0", UpdateState.Available)]
    [Arguments("v1.9.0", UpdateState.UpToDate)]
    [Arguments("1.9", UpdateState.UpToDate)]
    [Arguments("v1.8.5", UpdateState.UpToDate)]
    [Arguments("nightly", UpdateState.NoAnswer)]
    public async Task CheckAsync_ComparesVersionsAsNumbers(string tag, UpdateState expected)
    {
        await Assert.That(await Create(Latest(tag)).CheckAsync(default)).IsEqualTo(expected);
    }

    [Test]
    [Arguments(HttpStatusCode.Forbidden, "")]
    [Arguments(HttpStatusCode.OK, "<html>")]
    public async Task CheckAsync_AnUnusableAnswerIsNotTheNewestVersion(HttpStatusCode status, string body)
    {
        await Assert.That(await Create(new StubHttpMessageHandler(status, body)).CheckAsync(default)).IsEqualTo(UpdateState.NoAnswer);
        await Assert.That(_settings.LastUpdateCheck).IsEqualTo(0d);
    }

    [Test]
    public async Task CheckDailyAsync_AsksNothingWhileSwitchedOff()
    {
        StubHttpMessageHandler handler = Latest("v2.0.0");

        await Assert.That(await Create(handler).CheckDailyAsync(default)).IsNull();
        await Assert.That(handler.CallCount).IsEqualTo(0);
    }

    [Test]
    public async Task CheckDailyAsync_AsksOnceADayAndTellsOfAVersionOnce()
    {
        _settings.CheckForUpdates = true;
        StubHttpMessageHandler handler = Latest("v2.0.0");
        UpdateService service = Create(handler);

        await Assert.That(await service.CheckDailyAsync(default)).IsEqualTo(new Version(2, 0, 0));
        _clock.Now += TimeSpan.FromHours(23);
        await Assert.That(await service.CheckDailyAsync(default)).IsNull();
        await Assert.That(handler.CallCount).IsEqualTo(1);

        _clock.Now += TimeSpan.FromHours(2);
        await Assert.That(await service.CheckDailyAsync(default)).IsNull();
        await Assert.That(handler.CallCount).IsEqualTo(2);
        await Assert.That(service.NewerVersion).IsEqualTo(new Version(2, 0, 0));

        // Updated since: the version found before is no longer newer.
        await Assert.That(Create(handler, "2.0.0").NewerVersion).IsNull();
    }
}
