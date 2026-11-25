using System;
using System.Buffers.Binary;
using System.Text;

namespace Screenbox.Core.Helpers;

/// <summary>
/// What the app and its Discord helper say to each other, and how a frame on Discord's pipe is laid out. The helper
/// compiles this same file, so the two sides cannot drift apart.
/// </summary>
public static class DiscordBridgeProtocol
{
    /// <summary>The app's pipe, in the package's own namespace: <c>\\.\pipe\LOCAL\screenbox-discord</c>.</summary>
    public const string AppPipeName = "screenbox-discord";

    /// <summary>The Discord application the activity belongs to. It is public, not a secret.</summary>
    public const string ClientId = "1570242754003341352";

    /// <summary>The first frame on Discord's pipe, which names the application.</summary>
    public const int HandshakeOp = 0;

    /// <summary>A command, and Discord's answer to one.</summary>
    public const int FrameOp = 1;

    /// <summary>Discord closing the connection.</summary>
    public const int CloseOp = 2;

    /// <summary>Discord checking the connection is alive.</summary>
    public const int PingOp = 3;

    /// <summary>The answer to <see cref="PingOp"/>.</summary>
    public const int PongOp = 4;

    /// <summary>The longest body either side accepts. Discord's own frames are a few kilobytes at most.</summary>
    public const int MaxFrameLength = 64 * 1024;

    /// <summary>The handshake body.</summary>
    public const string Handshake = "{\"v\":1,\"client_id\":\"" + ClientId + "\"}";

    /// <summary>
    /// Where the helper finds the app's pipe. Outside the app container <c>LOCAL\</c> is not redirected, so the full name is
    /// built: <c>Sessions\N\AppContainerNamedObjects\SID\screenbox-discord</c>.
    /// </summary>
    /// <param name="packageFamilyName">The package family name, which is also the app container's name.</param>
    /// <param name="session">The Windows session both processes run in.</param>
    public static string GetAppPipePath(string packageFamilyName, uint session) =>
        $@"Sessions\{session}\AppContainerNamedObjects\{GetAppContainerSid(packageFamilyName)}\{AppPipeName}";

    /// <summary>
    /// Works out an app container's SID the way Windows does: the first seven 32-bit words of the SHA-256 of its name in
    /// lower case. DeriveAppContainerSidFromAppContainerName would do this, but from inside the package it returns
    /// success with no SID.
    /// </summary>
    public static string GetAppContainerSid(string appContainerName)
    {
        byte[] hash = System.Security.Cryptography.SHA256.HashData(Encoding.Unicode.GetBytes(appContainerName.ToLowerInvariant()));
        StringBuilder sid = new("S-1-15-2");
        for (int i = 0; i < 7; i++)
        {
            sid.Append('-').Append(BinaryPrimitives.ReadUInt32LittleEndian(hash.AsSpan(i * 4)));
        }

        return sid.ToString();
    }

    /// <summary>The line that tells the helper to exit.</summary>
    public const string Quit = "{\"type\":\"quit\"}";

    /// <summary>The line the helper sends once Discord has answered the handshake.</summary>
    public const string StatusConnected = "{\"type\":\"status\",\"discord\":\"connected\"}";

    /// <summary>The line the helper sends when no Discord pipe answers, or the one it had closes.</summary>
    public const string StatusAbsent = "{\"type\":\"status\",\"discord\":\"absent\"}";

    // The helper matches these exact shapes, so it needs no JSON parser of its own.
    private const string SetPrefix = "{\"type\":\"set\",\"payload\":";
    private const string ClearPrefix = "{\"type\":\"clear\",\"payload\":";

    /// <summary>Wraps a command that shows an activity.</summary>
    /// <param name="payload">The SET_ACTIVITY command, as one line of JSON.</param>
    public static string Set(string payload) => SetPrefix + payload + "}";

    /// <summary>Wraps a command that clears the activity.</summary>
    /// <param name="payload">The SET_ACTIVITY command with no activity, as one line of JSON.</param>
    public static string Clear(string payload) => ClearPrefix + payload + "}";

    /// <summary>Reads the command a set or clear line carries for Discord.</summary>
    /// <param name="line">One line from the app.</param>
    /// <param name="payload">The command, or an empty string when the line is not a set or clear line.</param>
    /// <returns>True when the line was a set or clear line.</returns>
    public static bool TryGetPayload(string line, out string payload)
    {
        string? prefix = line.StartsWith(SetPrefix, StringComparison.Ordinal) ? SetPrefix
            : line.StartsWith(ClearPrefix, StringComparison.Ordinal) ? ClearPrefix
            : null;
        if (prefix is null || line.Length <= prefix.Length + 1 || !line.EndsWith('}'))
        {
            payload = string.Empty;
            return false;
        }

        payload = line[prefix.Length..^1];
        return true;
    }

    /// <summary>Lays out a frame: the opcode and the body's length, each 32-bit little-endian, then the UTF-8 body.</summary>
    /// <param name="op">The opcode.</param>
    /// <param name="json">The body.</param>
    public static byte[] EncodeFrame(int op, string json)
    {
        int length = Encoding.UTF8.GetByteCount(json);
        byte[] frame = new byte[8 + length];
        BinaryPrimitives.WriteInt32LittleEndian(frame, op);
        BinaryPrimitives.WriteInt32LittleEndian(frame.AsSpan(4), length);
        Encoding.UTF8.GetBytes(json, frame.AsSpan(8));
        return frame;
    }

    /// <summary>Reads a frame's 8-byte header.</summary>
    /// <param name="header">The first 8 bytes of the frame.</param>
    /// <param name="op">The opcode.</param>
    /// <param name="length">The length of the body that follows.</param>
    /// <returns>False when the length is negative or longer than any real frame, so the connection should end.</returns>
    public static bool TryReadHeader(ReadOnlySpan<byte> header, out int op, out int length)
    {
        op = BinaryPrimitives.ReadInt32LittleEndian(header);
        length = BinaryPrimitives.ReadInt32LittleEndian(header[4..]);
        return length is >= 0 and <= MaxFrameLength;
    }
}
