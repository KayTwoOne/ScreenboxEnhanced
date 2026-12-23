using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows;

[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

namespace Screenbox.Setup;

internal static class Program
{
    private const uint LoadLibrarySearchSystem32 = 0x800;

    [DllImport("kernel32.dll")]
    private static extern bool SetDefaultDllDirectories(uint flags);

    [STAThread]
    private static int Main(string[] args)
    {
        // Setup runs from the Downloads folder, where a planted DLL could wait beside it.
        SetDefaultDllDirectories(LoadLibrarySearchSystem32);
        return Run(args);
    }

    // Kept apart so that no WPF type is loaded before the line above has run.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int Run(string[] args)
    {
#if SETUP_TESTS
        return Tests.Run(args);
#else
        Payload payload;
        try
        {
            payload = Payload.Read();
        }
        catch (Exception)
        {
            MessageBox.Show("This setup file is damaged. Download it again.", "Screenbox Enhanced Setup", MessageBoxButton.OK, MessageBoxImage.Error);
            return 1;
        }

        var window = new SetupWindow(payload);
        window.Begin();
        return new Application().Run(window);
#endif
    }
}
