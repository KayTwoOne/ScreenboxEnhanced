using Screenbox.Core.Helpers;

namespace Screenbox.Core.Tests.Helpers;

public sealed class DiscordBridgeProtocolTests
{
    [Test]
    public async Task EncodeFrame_WritesOpAndLengthLittleEndian()
    {
        byte[] frame = DiscordBridgeProtocol.EncodeFrame(1, "{}");

        // 01 00 00 00 is op 1 and 02 00 00 00 a two-byte body, both least significant byte first.
        await Assert.That(Convert.ToHexString(frame)).IsEqualTo("01000000020000007B7D");
    }

    [Test]
    public async Task EncodeFrame_LengthCountsUtf8BytesNotCharacters()
    {
        // Three Japanese characters are nine UTF-8 bytes; counting characters would cut the body short.
        byte[] frame = DiscordBridgeProtocol.EncodeFrame(0, "\"日本語\"");

        await Assert.That(Convert.ToHexString(frame, 0, 8)).IsEqualTo("000000000B000000");
        await Assert.That(frame.Length).IsEqualTo(8 + 11);
    }

    [Test]
    public async Task TryReadHeader_ReadsWhatEncodeFrameWrote()
    {
        byte[] frame = DiscordBridgeProtocol.EncodeFrame(DiscordBridgeProtocol.PingOp, new string('a', 300));

        bool ok = DiscordBridgeProtocol.TryReadHeader(frame, out int op, out int length);

        await Assert.That(ok).IsTrue();
        await Assert.That(op).IsEqualTo(3);
        await Assert.That(length).IsEqualTo(300);
    }

    [Test]
    public async Task TryReadHeader_RefusesALengthNoRealFrameHas()
    {
        byte[] header = [1, 0, 0, 0, 0, 0, 0, 0x7F];

        await Assert.That(DiscordBridgeProtocol.TryReadHeader(header, out _, out _)).IsFalse();
    }

    [Test]
    public async Task TryGetPayload_ReturnsTheCommandInsideASetOrClearLine()
    {
        const string command = "{\"cmd\":\"SET_ACTIVITY\",\"args\":{\"pid\":7}}";

        await Assert.That(DiscordBridgeProtocol.TryGetPayload(DiscordBridgeProtocol.Set(command), out string set)).IsTrue();
        await Assert.That(set).IsEqualTo(command);
        await Assert.That(DiscordBridgeProtocol.TryGetPayload(DiscordBridgeProtocol.Clear(command), out string clear)).IsTrue();
        await Assert.That(clear).IsEqualTo(command);
    }

    [Test]
    public async Task TryGetPayload_IgnoresAnyOtherLine()
    {
        await Assert.That(DiscordBridgeProtocol.TryGetPayload(DiscordBridgeProtocol.Quit, out _)).IsFalse();
        await Assert.That(DiscordBridgeProtocol.TryGetPayload("{\"type\":\"set\",\"payload\":", out _)).IsFalse();
    }

    [Test]
    public async Task AppContainerSid_MatchesWhatWindowsGaveTheApp()
    {
        // Read from the token of the test build's running process, so this is Windows' own answer.
        string sid = DiscordBridgeProtocol.GetAppContainerSid("KayTwoOne.ScreenboxEnhancedQA_pyt7307981cqp");

        await Assert.That(sid).IsEqualTo("S-1-15-2-914211191-754362091-1836609341-43874459-2677919493-2908941270-559878299");
    }

    [Test]
    public async Task AppPipePath_IsInTheContainersNamespace()
    {
        string path = DiscordBridgeProtocol.GetAppPipePath("KayTwoOne.ScreenboxEnhancedQA_pyt7307981cqp", 1);

        await Assert.That(path).IsEqualTo(
            @"Sessions\1\AppContainerNamedObjects\S-1-15-2-914211191-754362091-1836609341-43874459-2677919493-2908941270-559878299\screenbox-discord");
    }
}
