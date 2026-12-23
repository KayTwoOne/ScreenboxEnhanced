using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Cryptography.X509Certificates;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using Windows.ApplicationModel;
using Windows.Management.Deployment;

namespace Screenbox.Setup;

/// <summary>Everything that asks Windows for something or changes something on this PC.</summary>
internal static class Installer
{
    private const ushort MachineAmd64 = 0x8664;
    private const int CurrentSession = -1;
    private const int SessionUserName = 5;

    public static int WindowsBuild => Environment.OSVersion.Version.Build;

    /// <summary>The PC itself, not this process, which an ARM PC runs as if it were x64.</summary>
    public static bool IsX64 => IsWow64Process2(GetCurrentProcess(), out _, out ushort native) && native == MachineAmd64;

    /// <summary>Who is signed in, which differs from who runs Setup after "Run as administrator" with another account.</summary>
    public static string SignedInUser
    {
        get
        {
            if (!WTSQuerySessionInformation(IntPtr.Zero, CurrentSession, SessionUserName, out IntPtr name, out _)) return "";
            try
            {
                return Marshal.PtrToStringUni(name) ?? "";
            }
            finally
            {
                WTSFreeMemory(name);
            }
        }
    }

    public static Package? Find(Payload payload) =>
        new PackageManager().FindPackagesForUser("", payload.Name, payload.Publisher).FirstOrDefault();

    public static Version VersionOf(Package package)
    {
        PackageVersion v = package.Id.Version;
        return new Version(v.Major, v.Minor, v.Build, v.Revision);
    }

    public static bool IsTrusted(X509Certificate2 certificate)
    {
        using var store = new X509Store(StoreName.TrustedPeople, StoreLocation.LocalMachine);
        store.Open(OpenFlags.ReadOnly);
        return store.Certificates.Find(X509FindType.FindByThumbprint, certificate.Thumbprint, false).Count > 0;
    }

    /// <summary>Lets Windows' own certutil add the certificate, after Windows has asked. Blocks until that is answered.</summary>
    /// <returns>The exit code. The caller looks in the store instead of trusting it.</returns>
    public static int Trust(X509Certificate2 certificate, TempFolder folder)
    {
        string file = folder.Hold("publisher.cer", certificate.RawData);
        using Process? process = Process.Start(new ProcessStartInfo
        {
            FileName = Path.Combine(Environment.SystemDirectory, "certutil.exe"),
            Arguments = $"-addstore TrustedPeople \"{file}\"",
            WorkingDirectory = Environment.SystemDirectory,
            Verb = "runas",
            UseShellExecute = true,
            WindowStyle = ProcessWindowStyle.Hidden,
        });
        if (process is null) throw new Win32Exception();
        process.WaitForExit();
        return process.ExitCode;
    }

    public static async Task InstallAsync(Payload payload, TempFolder folder, IProgress<DeploymentProgress> progress, CancellationToken cancel)
    {
        Uri package = await Task.Run(() => folder.Write(Payload.PackageResource));
        Uri[] dependencies = await Task.Run(() => Payload.Dependencies().Select(folder.Write).ToArray());
        cancel.ThrowIfCancellationRequested();
        DeploymentResult result = await new PackageManager()
            // Closes only Screenbox. ForceApplicationShutdown also reaches other apps that use the same libraries.
            .AddPackageAsync(package, dependencies, DeploymentOptions.ForceTargetApplicationShutdown)
            .AsTask(cancel, progress);
        if (Find(payload) is not { } found || VersionOf(found) < payload.Version) throw result.ExtendedErrorCode ?? new InvalidOperationException();
    }

    public static void Launch(Payload payload)
    {
        Package package = Find(payload) ?? throw new InvalidOperationException();
        Explorer($@"shell:AppsFolder\{package.Id.FamilyName}!{payload.AppId}");
    }

    public static void Browse(string address) => Process.Start(new ProcessStartInfo(address) { UseShellExecute = true });

    private static void Explorer(string target) =>
        Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), target) { UseShellExecute = false });

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetCurrentProcess();

    [DllImport("kernel32.dll")]
    private static extern bool IsWow64Process2(IntPtr process, out ushort processMachine, out ushort nativeMachine);

    [DllImport("wtsapi32.dll", CharSet = CharSet.Unicode)]
    private static extern bool WTSQuerySessionInformation(IntPtr server, int session, int info, out IntPtr buffer, out int bytes);

    [DllImport("wtsapi32.dll")]
    private static extern void WTSFreeMemory(IntPtr buffer);
}

/// <summary>A new folder that only this user, administrators and Windows can open. Disposing deletes it.</summary>
internal sealed class TempFolder : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), "ScreenboxEnhancedSetup-" + Guid.NewGuid().ToString("N"));
    private FileStream? _held;

    public TempFolder()
    {
        var security = new DirectorySecurity();
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        using WindowsIdentity user = WindowsIdentity.GetCurrent();
        foreach (SecurityIdentifier who in new[]
        {
            user.User!,
            new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null),
            new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null),
        })
        {
            security.AddAccessRule(new FileSystemAccessRule(who, FileSystemRights.FullControl,
                InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
        }

        Directory.CreateDirectory(_path, security);
    }

    public Uri Write(string resource)
    {
        string file = Path.Combine(_path, Path.GetFileName(resource));
        using Stream from = Payload.Open(resource);
        using var to = new FileStream(file, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        from.CopyTo(to);
        return new Uri(file);
    }

    /// <summary>Writes a file and keeps it open, so that nothing can change it before an administrator's program reads it.</summary>
    public string Hold(string name, byte[] content)
    {
        string file = Path.Combine(_path, name);
        File.WriteAllBytes(file, content);
        _held = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read);
        // It could have been swapped between the two lines above.
        var read = new MemoryStream();
        _held.CopyTo(read);
        if (!read.ToArray().SequenceEqual(content)) throw new InvalidDataException();
        return file;
    }

    public void Dispose()
    {
        _held?.Dispose();
        // shortcut: gives up after a second if a virus scanner still reads a file, sweep old folders at the start if people report leftovers.
        for (int i = 0; i < 5 && Directory.Exists(_path); i++)
        {
            try
            {
                Directory.Delete(_path, recursive: true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Thread.Sleep(200);
            }
        }
    }
}
