using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;
using Screenbox.Core.Helpers;

namespace Screenbox.DiscordBridge;

/// <summary>
/// Passes Screenbox's activity on to Discord, because a UWP app cannot open Discord's pipe. It opens three things only:
/// the app's pipe, Discord's pipes <c>discord-ipc-0</c> to <c>-9</c>, and its own log. It exits when the app's pipe closes.
/// </summary>
internal static unsafe partial class Program
{
    private const long LogLimit = 256 * 1024;
    private static readonly TimeSpan FirstRetry = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan LastRetry = TimeSpan.FromSeconds(60);
    private static readonly UTF8Encoding Utf8 = new(false);
    private static readonly Lock Gate = new();
    private static FileStream? _log;
    private static StreamWriter? _app;
    private static NamedPipeClientStream? _discord;
    private static string? _payload;
    private static string? _status;

    private static void Main()
    {
        try
        {
            string family = GetPackageFamilyName();
            _log = OpenLog(family);
            using NamedPipeClientStream app = new(".", GetAppPipePath(family), PipeDirection.InOut, PipeOptions.Asynchronous);
            app.Connect(10_000);
            _app = new StreamWriter(app, Utf8) { AutoFlush = true, NewLine = "\n" };
            new Thread(RunDiscord) { IsBackground = true }.Start();

            using StreamReader lines = new(app, Utf8);
            while (lines.ReadLine() is { } line && line != DiscordBridgeProtocol.Quit)
            {
                if (DiscordBridgeProtocol.TryGetPayload(line, out string payload))
                {
                    lock (Gate)
                    {
                        _payload = payload;
                        Send(DiscordBridgeProtocol.FrameOp, payload);
                    }
                }
            }
        }
        catch (Exception e)
        {
            Log("exit", 0, 0, e.GetType().Name);
        }

        // Returning ends the process, which closes Discord's pipe, and Discord clears the activity with it.
    }

    /// <summary>Finds Discord and stays connected, retrying after 5 s, then twice as long each time up to 60 s.</summary>
    private static void RunDiscord()
    {
        TimeSpan retry = FirstRetry;
        while (true)
        {
            if (TryConnectDiscord() is { } pipe && ReadDiscord(pipe))
            {
                retry = FirstRetry;
            }

            Report(DiscordBridgeProtocol.StatusAbsent);
            Thread.Sleep(retry);
            retry = TimeSpan.FromTicks(Math.Min(retry.Ticks * 2, LastRetry.Ticks));
        }
    }

    /// <summary>Connects to the first Discord pipe that answers, whether that is Discord, PTB or Canary, and says hello.</summary>
    private static NamedPipeClientStream? TryConnectDiscord()
    {
        for (int i = 0; i < 10; i++)
        {
            NamedPipeClientStream pipe = new(".", "discord-ipc-" + i, PipeDirection.InOut, PipeOptions.Asynchronous);
            try
            {
                pipe.Connect(0);
                lock (Gate)
                {
                    _discord = pipe;
                    Send(DiscordBridgeProtocol.HandshakeOp, DiscordBridgeProtocol.Handshake);
                }

                return pipe;
            }
            catch (Exception)
            {
                pipe.Dispose();
            }
        }

        return null;
    }

    /// <summary>Reads Discord's frames until it closes the pipe. Returns whether Discord accepted the handshake.</summary>
    private static bool ReadDiscord(NamedPipeClientStream pipe)
    {
        bool ready = false;
        byte[] header = new byte[8];
        try
        {
            while (true)
            {
                pipe.ReadExactly(header);
                if (!DiscordBridgeProtocol.TryReadHeader(header, out int op, out int length)) break;
                byte[] body = new byte[length];
                pipe.ReadExactly(body);
                string json = Utf8.GetString(body);
                Log("recv", op, length, json);

                if (op == DiscordBridgeProtocol.CloseOp) break;
                if (op == DiscordBridgeProtocol.PingOp)
                {
                    lock (Gate) Send(DiscordBridgeProtocol.PongOp, json);
                }
                else if (!ready && op == DiscordBridgeProtocol.FrameOp && json.Contains("\"evt\":\"READY\""))
                {
                    ready = true;
                    Report(DiscordBridgeProtocol.StatusConnected);
                    lock (Gate)
                    {
                        if (_payload is { } payload) Send(DiscordBridgeProtocol.FrameOp, payload);
                    }
                }
            }
        }
        catch (Exception)
        {
            // Discord closed the pipe or went away.
        }
        finally
        {
            lock (Gate) _discord = null;
            pipe.Dispose();
        }

        return ready;
    }

    /// <summary>Writes one frame to Discord, when connected. The caller holds <see cref="Gate"/>.</summary>
    private static void Send(int op, string json)
    {
        if (_discord is not { } pipe) return;
        byte[] frame = DiscordBridgeProtocol.EncodeFrame(op, json);
        Log("send", op, frame.Length - 8, json);
        try
        {
            pipe.Write(frame);
        }
        catch (IOException)
        {
            // The reading side notices the closed pipe and reconnects.
        }
    }

    /// <summary>Tells the app whether Discord is there, once per change.</summary>
    private static void Report(string status)
    {
        lock (Gate)
        {
            if (status == _status) return;
            _status = status;
            try
            {
                _app?.WriteLine(status);
            }
            catch (IOException)
            {
                // The app has gone; the main thread is about to exit.
            }
        }
    }

    /// <summary>Opens LocalState\discord-bridge.log in the package's own data folder. Running without a log is fine.</summary>
    private static FileStream? OpenLog(string family)
    {
        try
        {
            string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Packages", family, "LocalState", "discord-bridge.log");
            FileStream log = new(path, FileMode.OpenOrCreate, FileAccess.Write, FileShare.Read);
            log.Seek(0, SeekOrigin.End);
            return log;
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>Writes one line per frame. A log that would pass 256 KB is emptied first.</summary>
    private static void Log(string direction, int op, int length, string text)
    {
        if (_log is not { } log) return;

        // Newlines outside JSON strings are only whitespace, and inside them JSON escapes them, so this keeps one line per frame.
        byte[] line = Utf8.GetBytes($"{DateTime.UtcNow:O} {direction} op={op} len={length} {text.ReplaceLineEndings(" ")}\n");
        lock (log)
        {
            if (log.Length + line.Length > LogLimit) log.SetLength(0);
            log.Write(line);
            log.Flush();
        }
    }

    private static string GetPackageFamilyName()
    {
        uint length = 256;
        char* name = stackalloc char[(int)length];
        if (GetCurrentPackageFamilyName(ref length, name) != 0) throw new InvalidOperationException("The helper runs only from the app's package.");
        return new string(name);
    }

    /// <summary>
    /// The app's <c>LOCAL\</c> pipe lives in its app container's namespace. Outside the container that prefix is not
    /// redirected, so the full name is built: <c>Sessions\N\AppContainerNamedObjects\SID\screenbox-discord</c>.
    /// </summary>
    private static string GetAppPipePath(string family)
    {
        Marshal.ThrowExceptionForHR(DeriveAppContainerSidFromAppContainerName(family, out nint sid));
        char* path = stackalloc char[256];
        if (!GetAppContainerNamedObjectPath(0, sid, 256, path, out _)) throw new InvalidOperationException("No app container path.");
        if (!ProcessIdToSessionId((uint)Environment.ProcessId, out uint session)) throw new InvalidOperationException("No session.");
        return $@"Sessions\{session}\{new string(path)}\{DiscordBridgeProtocol.AppPipeName}";
    }

    [LibraryImport("kernel32.dll")]
    private static partial int GetCurrentPackageFamilyName(ref uint length, char* name);

    [LibraryImport("userenv.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int DeriveAppContainerSidFromAppContainerName(string name, out nint sid);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetAppContainerNamedObjectPath(nint token, nint sid, uint length, char* path, out uint returned);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ProcessIdToSessionId(uint processId, out uint sessionId);
}
