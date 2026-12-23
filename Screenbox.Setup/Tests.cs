#if SETUP_TESTS
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography.Pkcs;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Xml.Linq;

namespace Screenbox.Setup;

/// <summary>--selftest and --render. Neither shows a window or changes this PC outside its own temporary folder.</summary>
internal static class Tests
{
    private static int _failed;

    public static int Run(string[] args)
    {
        try
        {
            // The pack addresses of the fonts and the picture need an application.
            _ = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            if (args.Length == 1 && args[0] == "--selftest") Check();
            else if (args.Length == 2 && args[0] == "--render") Render(args[1]);
            else return 2;
            Console.WriteLine(_failed == 0 ? "All passed" : _failed + " failed");
            return _failed == 0 ? 0 : 1;
        }
        catch (Exception e)
        {
            Console.WriteLine(e);
            return 3;
        }
    }

    private static void Check()
    {
        const string Manifest = """
            <Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10">
              <Identity Name="Some.App" Publisher="CN=Someone" Version="1.10.2.0" />
              <Properties><DisplayName>Some App</DisplayName></Properties>
              <Dependencies>
                <TargetDeviceFamily Name="Windows.Universal" MinVersion="10.0.18362.0" MaxVersionTested="10.0.26100.0" />
                <PackageDependency Name="Some.Library" MinVersion="1.0.0.0" Publisher="CN=Other" />
              </Dependencies>
              <Applications><Application Id="App" /></Applications>
            </Package>
            """;
        Payload real = Payload.Read();
        var some = new Payload(XDocument.Parse(Manifest), real.Certificate);
        Is(some.Name == "Some.App" && some.Publisher == "CN=Someone" && some.DisplayName == "Some App" && some.AppId == "App", "manifest names");
        Is(some.Version == new Version(1, 10, 2, 0) && some.MinimumBuild == 18362 && some.Requires.SequenceEqual(["Some.Library"]), "manifest numbers");
        Is(Throws(() => new Payload(XDocument.Parse("<Package/>"), real.Certificate)), "a manifest with nothing in it is refused");

        Console.WriteLine($"payload: {real.Name} {real.Version}, build {real.MinimumBuild} and up, needs {string.Join(", ", real.Requires)}");
        Is(Payload.Dependencies().Select(d => Payload.ReadManifest(d).Root!.Elements().First(e => e.Name.LocalName == "Identity").Attribute("Name")!.Value)
            .OrderBy(n => n).SequenceEqual(real.Requires.OrderBy(n => n)), "carries exactly what the package needs");
        Is(real.Certificate.Subject == real.Publisher, "certificate names the publisher");
        Is(SignerThumbprint() == real.Certificate.Thumbprint, "package is signed with the certificate carried");
        Is(!real.Certificate.HasPrivateKey, "no private key inside");

        Version v155 = new(1, 5, 5, 0);
        Is(Pages.Choose(null, v155) == Stage.Start, "nothing installed");
        Is(Pages.Choose(new(1, 5, 1, 0), v155) == Stage.Start, "older installed");
        Is(Pages.Choose(v155, v155) == Stage.Same, "same installed");
        Is(Pages.Choose(new(1, 10, 0, 0), v155) == Stage.Newer, "1.10 is newer than 1.5.5");
        Is(Pages.Short(v155) == "1.5.5" && Pages.Short(new(1, 5, 5, 2)) == "1.5.5.2", "short version");

        Is(Pages.Blocked(18362, 18362, true, "sam", "Sam") is null, "oldest Windows allowed");
        Is(Pages.Blocked(17763, 18362, true, "sam", "sam")![0].Contains("17763"), "old Windows");
        Is(Pages.Blocked(26100, 18362, false, "sam", "sam")![0].Contains("processor"), "other processor");
        Is(Pages.Blocked(26100, 18362, true, "admin", "sam")![0].Contains("wrong account"), "other account");
        Is(Pages.Blocked(26100, 18362, true, "sam", "") is null, "unknown session");

        Page fresh = Pages.For(Stage.Start, v155, null, false, "", []), trusted = Pages.For(Stage.Start, v155, null, true, "", []), update = Pages.For(Stage.Start, v155, new(1, 5, 1, 0), true, "", []);
        Is(fresh.Text.Any(t => t.StartsWith("Windows will ask")) && !trusted.Text.Any(t => t.Contains("Windows will ask")), "asks only when needed");
        Is(update.Text[0] == "This updates version 1.5.1. Screenbox closes while it installs, and your library and settings stay." && update.Buttons.Last().Text == "Update", "update wording");
        string other = Pages.Explain(unchecked((int)0x80004005), null)[0];
        foreach (uint code in new uint[] { 0x80070070, 0x80073CF4, 0x80073CFF, 0x800B0109, 0x80073D02, 0x80073CF3, 0x80073D06, 0x80073CFB })
        {
            string[] words = Pages.Explain(unchecked((int)code), null);
            Is(words[0] != other && words[2].Contains("0x" + code.ToString("X8")), $"0x{code:X8} has its own words");
        }

        string[] untrusted = Pages.Explain(0, null, isUntrusted: true);
        Is(untrusted.Length == 2 && untrusted[0].Contains("trust"), "still untrusted, with no code to show");
        Is(Pages.Explain(0, new(1, 5, 1, 0))[1].Contains("still have version 1.5.1"), "failed update keeps the old version");

        foreach ((string name, Look look) in new[] { ("dark", Look.Dark), ("light", Look.Light) })
        {
            foreach ((string front, string back, double least) in new[]
            {
                ("Text", "Page", 4.5), ("Muted", "Page", 4.5), ("OnHover", "Hover", 4.5), ("OnAccent", "Accent", 4.5), ("OnAccent", "AccentHover", 4.5),
                ("Accent", "Page", 3), ("Control", "Page", 3), ("Accent", "Hover", 3),
            })
            {
                double ratio = Contrast(look.Colours[front], look.Colours[back]);
                Is(ratio >= least, $"{name}: {front} on {back} {ratio:0.0} to 1");
            }
        }

        // The parts that ask Windows, without changing anything.
        Console.WriteLine($"this PC: build {Installer.WindowsBuild}, x64 {Installer.IsX64}, installed {(Installer.Find(real) is { } p ? Installer.VersionOf(p) : null)}, trusted {Installer.IsTrusted(real.Certificate)}");
        Is(Installer.IsX64 && Installer.WindowsBuild >= 18362, "reads Windows and the processor");
        Is(Installer.SignedInUser.Equals(Environment.UserName, StringComparison.OrdinalIgnoreCase), "reads who is signed in");

        string file;
        using (var folder = new TempFolder())
        {
            file = folder.Hold("held.cer", real.Certificate.RawData);
            Is(File.ReadAllBytes(file).Length > 0, "a held file can be read");
            Is(Throws(() => File.WriteAllText(file, "x")) && Throws(() => File.Delete(file)), "a held file cannot be changed or deleted");
            Is(Throws(() => Directory.Move(Path.GetDirectoryName(file), Path.GetDirectoryName(file) + "x")), "nor its folder moved");
            using Stream package = Payload.Open(Payload.PackageResource);
            Is(new FileInfo(folder.Write(Payload.PackageResource).LocalPath).Length == package.Length, "writes the whole package");
        }

        Is(!Directory.Exists(Path.GetDirectoryName(file)), "the folder is deleted");

        // A handle makes Windows create the window. It is never shown.
        var window = new SetupWindow(real);
        window.Begin();
        new WindowInteropHelper(window).EnsureHandle();
        Is(!window.IsVisible, "the window is created unseen");
        window.Close();
    }

    private static void Render(string folder)
    {
        Directory.CreateDirectory(folder);
        Payload payload = Payload.Read();
        Version older = new(1, 5, 1, 0), newer = new(1, 6, 0, 0);
        var contrast = Look.HighContrast(Colors.Black, Colors.White, Color.FromRgb(0x1A, 0xEB, 0xFF), Colors.Black);
        foreach ((string name, Look look, double scale) in new[] { ("dark", Look.Dark, 1.0), ("light", Look.Light, 1.0), ("contrast", contrast, 1.0), ("text200", Look.Dark, 2.0) })
        {
            void Draw(string state, Action<SetupWindow> go, bool hasRing = false)
            {
                var window = new SetupWindow(payload);
                window.ApplyLook(look, scale);
                go(window);
                Save(window, Path.Combine(folder, $"{name}-{state}.png"), hasRing);
            }

            Draw("1-start", w => w.Go(Stage.Start), hasRing: true);
            Draw("1-start-trusted", w => w.Go(Stage.Start, isTrusted: true));
            Draw("1-update", w => w.Go(Stage.Start, older, isTrusted: true));
            Draw("1-same", w => w.Go(Stage.Same));
            Draw("2-ask", w => w.Go(Stage.Ask));
            Draw("3-run", w => { w.Go(Stage.Run); w.Progress(30); });
            Draw("4-done", w => w.Go(Stage.Done));
            Draw("5-no", w => w.Go(Stage.Refused));
            Draw("6-newer", w => w.Go(Stage.Newer, newer));
            Draw("7-failed", w => w.Go(Stage.Failed, problem: Pages.Explain(unchecked((int)0x80073CFF), older)));
            Draw("7-in-use", w => w.Go(Stage.Failed, problem: Pages.Explain(unchecked((int)0x80073D02), null)));
            Draw("8-old", w => w.Go(Stage.Blocked, problem: Pages.Blocked(17763, 18362, true, "", "")));
            Draw("8-account", w => w.Go(Stage.Blocked, problem: Pages.Blocked(26100, 18362, true, "Admin", "Sam")));
        }
    }

    private static void Save(SetupWindow window, string file, bool hasRing)
    {
        var root = (FrameworkElement)window.Content;
        window.Content = null;
        if (hasRing)
        {
            // Stands in for the ring WPF draws around the focused button, which needs a real window.
            var buttons = (Panel)window.FindName("Buttons");
            var main = (UIElement)buttons.Children[buttons.Children.Count - 1];
            buttons.Children.Remove(main);
            var both = new Grid();
            both.Children.Add(main);
            both.Children.Add(new Control { Style = (Style)root.FindResource("Ring"), Margin = new Thickness(8, 8, 0, 0) });
            buttons.Children.Add(both);
        }

        root.Measure(new Size(window.Width, double.PositiveInfinity));
        var size = new Size(window.Width, Math.Max(root.DesiredSize.Height, window.MinHeight));
        root.Arrange(new Rect(size));
        root.UpdateLayout();
        var picture = new RenderTargetBitmap((int)Math.Ceiling(size.Width), (int)Math.Ceiling(size.Height), 96, 96, PixelFormats.Pbgra32);
        picture.Render(root);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(picture));
        using FileStream stream = File.Create(file);
        encoder.Save(stream);
        Console.WriteLine($"{Path.GetFileName(file)} {size.Width:0} by {size.Height:0}");
    }

    private static string SignerThumbprint()
    {
        using var zip = new ZipArchive(Payload.Open(Payload.PackageResource), ZipArchiveMode.Read);
        using Stream signature = zip.GetEntry("AppxSignature.p7x")!.Open();
        var bytes = new MemoryStream();
        signature.CopyTo(bytes);
        var cms = new SignedCms();
        // The file is a normal signature behind the four letters PKCX.
        cms.Decode(bytes.ToArray().Skip(4).ToArray());
        return cms.SignerInfos[0].Certificate.Thumbprint;
    }

    private static double Contrast(Color a, Color b)
    {
        static double Channel(byte c) => c / 255.0 <= 0.04045 ? c / 255.0 / 12.92 : Math.Pow((c / 255.0 + 0.055) / 1.055, 2.4);
        static double Light(Color c) => 0.2126 * Channel(c.R) + 0.7152 * Channel(c.G) + 0.0722 * Channel(c.B);
        double x = Light(a), y = Light(b);
        return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
    }

    private static bool Throws(Action action)
    {
        try
        {
            action();
            return false;
        }
        catch (Exception)
        {
            return true;
        }
    }

    private static void Is(bool isRight, string what)
    {
        if (!isRight) _failed++;
        Console.WriteLine((isRight ? "ok    " : "FAIL  ") + what);
    }
}
#endif
