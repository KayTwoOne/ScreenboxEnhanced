using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using Windows.ApplicationModel;
using Windows.Management.Deployment;

namespace Screenbox.Setup;

internal partial class SetupWindow : Window
{
    private const int RefusedByUser = 1223;
    private const int FirstWindows11Build = 22000;
    private const int CornerPreference = 33;
    private const int BorderColour = 34;
    private const double BodySize = 14.6;
    private const double PictureWidth = 214;

    private readonly Payload _payload;
    private readonly string _publisher;
    private ProgressBar? _progress;
    private TextBlock? _current;
    private Stage _stage;
    private CancellationTokenSource? _attempt;
    private TempFolder? _folder;
    private bool _isClosing;
    private double _textScale = 1;

    public SetupWindow(Payload payload)
    {
        _payload = payload;
        _publisher = payload.Certificate.GetNameInfo(System.Security.Cryptography.X509Certificates.X509NameType.SimpleName, false);
        InitializeComponent();
        Heading.Text = payload.DisplayName;
        VersionText.Text = Pages.Short(payload.Version);
        MouseLeftButtonDown += (_, _) => DragMove();
    }

    /// <summary>Looks at this PC and shows where to start.</summary>
    public void Begin()
    {
        ApplyLook(Look.Current(), Look.TextScale());
        try
        {
            string[]? blocked = Pages.Blocked(Installer.WindowsBuild, _payload.MinimumBuild, Installer.IsX64, Environment.UserName, Installer.SignedInUser);
            if (blocked is not null)
            {
                Go(Stage.Blocked, problem: blocked);
                return;
            }

            Version? installed = InstalledVersion();
            Go(Pages.Choose(installed, _payload.Version), installed, Installer.IsTrusted(_payload.Certificate));
        }
        catch (Exception e)
        {
            Go(Stage.Failed, problem: Pages.Explain(e.HResult, null));
        }
    }

    public void ApplyLook(Look look, double textScale)
    {
        foreach (var colour in look.Colours) Root.Resources[colour.Key] = new SolidColorBrush(colour.Value);

        _textScale = textScale;
        double body = Scaled(BodySize);
        Root.Resources["BodySize"] = body;
        Root.Resources["ButtonSize"] = Scaled(14);
        Heading.FontSize = Scaled(58);
        Heading.LineHeight = Heading.FontSize * 0.94;
        VersionText.FontSize = Scaled(30);
        VersionText.LineHeight = VersionText.FontSize * 1.1;
        // The column of text grows with the text, as far as the screen allows. After that it scrolls.
        Width = Math.Min(PictureWidth + (680 - PictureWidth) * body / BodySize, SystemParameters.WorkArea.Width);
        MaxHeight = SystemParameters.WorkArea.Height;

        // Windows 11 draws the border and the round corners itself.
        bool isDrawnByWindows = Installer.WindowsBuild >= FirstWindows11Build;
        Root.BorderThickness = new Thickness(isDrawnByWindows ? 0 : 1);
        IntPtr handle = new WindowInteropHelper(this).Handle;
        if (isDrawnByWindows && handle != IntPtr.Zero)
        {
            Color border = look.Colours["Sub"];
            int round = 2, rgb = border.R | border.G << 8 | border.B << 16;
            DwmSetWindowAttribute(handle, CornerPreference, ref round, sizeof(int));
            DwmSetWindowAttribute(handle, BorderColour, ref rgb, sizeof(int));
        }
    }

    public void Go(Stage stage, Version? installed = null, bool isTrusted = false, string[]? problem = null)
    {
        _stage = stage;
        Page page = Pages.For(stage, _payload.Version, installed, isTrusted, _publisher, problem ?? []);
        double line = Scaled(BodySize) * 21 / BodySize;

        Body.Children.Clear();
        foreach ((StepState state, string text) in page.Steps) Body.Children.Add(Step(state, text));
        _progress = null;
        if (page.HasProgress)
        {
            _progress = new ProgressBar { Height = 4, Margin = new Thickness(0, 10, 0, 0), Template = (ControlTemplate)Root.FindResource("Bar") };
            AutomationProperties.SetName(_progress, "Installing");
            Body.Children.Add(_progress);
        }

        for (int i = 0; i < page.Text.Length; i++)
        {
            Body.Children.Add(new TextBlock
            {
                Text = page.Text[i],
                TextWrapping = TextWrapping.Wrap,
                LineHeight = line,
                LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
                Margin = new Thickness(0, i == 0 && page.Steps.Length > 0 ? 8 : 0, 0, 10),
            });
        }

        Buttons.Children.Clear();
        Button? main = null;
        for (int i = 0; i < page.Buttons.Length; i++)
        {
            (Command command, string text) = page.Buttons[i];
            bool isMain = page.HasMain && i == page.Buttons.Length - 1;
            var button = new Button { Content = text, Style = (Style)Root.FindResource(isMain ? "Main" : "Plain"), IsDefault = isMain, IsCancel = command is Command.Cancel };
            if (command is Command.Certificate) AddLinkIcon(button, text);
            button.Click += (_, _) => Do(command);
            Buttons.Children.Add(button);
            if (isMain) main = button;
        }

        // Esc closes, except where it means Cancel or would stop an installation by accident.
        CloseButton.IsCancel = stage is not (Stage.Ask or Stage.Run);
        // With no main button the window takes the focus: a held Enter key must not press Cancel.
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            if (main is null) Focus();
            else main.Focus();
        });
        Announce(string.Join(". ", page.Steps.Select(s => s.Text).Concat(page.Text)));
    }

    public void Progress(uint percent)
    {
        if (_progress is not null) _progress.Value = percent;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        Focusable = true;
        ApplyLook(Look.Current(), _textScale);
        // shortcut: a new text size counts from the next start, rebuild the page here if people change it with Setup open.
        SystemEvents.UserPreferenceChanged += (_, _) => Dispatcher.BeginInvoke(DispatcherPriority.Background, () => ApplyLook(Look.Current(), _textScale));
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        _attempt?.Cancel();
        if (_stage is not Stage.Run) return;

        // Windows installs all of a package or none of it. Closing asks it to stop, and the window waits
        // for the answer, because deleting the files under it would only turn a clean stop into an error.
        e.Cancel = true;
        _isClosing = true;
        if (_current is not null) _current.Text = "Stopping. Setup closes when Windows has finished.";
        Announce("Stopping. Setup closes when Windows has finished.");
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        _folder?.Dispose();
    }

    private async void Install()
    {
        using var attempt = new CancellationTokenSource();
        _attempt = attempt;
        TempFolder? folder = null;
        try
        {
            _folder = folder = new TempFolder();
            if (!Installer.IsTrusted(_payload.Certificate))
            {
                Go(Stage.Ask);
                int code = await Task.Run(() => Installer.Trust(_payload.Certificate, folder));
                if (attempt.IsCancellationRequested) return;
                if (!Installer.IsTrusted(_payload.Certificate))
                {
                    Go(Stage.Failed, problem: Pages.Explain(code, InstalledVersion(), isUntrusted: true));
                    return;
                }
            }

            Go(Stage.Run);
            await Installer.InstallAsync(_payload, folder, new Progress<DeploymentProgress>(p => Progress(p.percentage)), attempt.Token);
            Go(Stage.Done);
        }
        catch (Exception) when (attempt.IsCancellationRequested)
        {
            // Cancelled, and the window has already moved on or is about to close.
        }
        catch (Win32Exception e) when (e.NativeErrorCode == RefusedByUser)
        {
            Go(Stage.Refused);
        }
        catch (Exception e)
        {
            int code = e is Win32Exception win32 ? unchecked((int)0x80070000) | win32.NativeErrorCode : e.HResult;
            Go(Stage.Failed, problem: Pages.Explain(code, InstalledVersion()));
        }
        finally
        {
            if (_attempt == attempt) _attempt = null;
            if (folder is not null) await Task.Run(folder.Dispose);
            if (_isClosing)
            {
                _stage = Stage.Done;
                Close();
            }
        }
    }

    private void Do(Command command)
    {
        switch (command)
        {
            case Command.Certificate:
                const string Address = "https://github.com/KayTwoOne/ScreenboxEnhanced#about-the-certificate";
                Try(() => Installer.Browse(Address), "Your browser could not be opened. The page is at " + Address);
                break;
            case Command.Install:
                Install();
                break;
            case Command.Cancel:
                // Windows' question cannot be taken back, but with the certificate file gone a late Yes adds nothing.
                _attempt?.Cancel();
                _folder?.Dispose();
                Begin();
                break;
            case Command.Open:
                if (Try(() => Installer.Launch(_payload), "Screenbox could not be opened from here. Open it from Start.")) Close();
                break;
            default:
                Close();
                break;
        }
    }

    /// <summary>Says so when Windows cannot open something, and keeps Setup open.</summary>
    private bool Try(Action open, string problem)
    {
        try
        {
            open();
            return true;
        }
        catch (Exception)
        {
            MessageBox.Show(this, problem, Title, MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }
    }

    private Version? InstalledVersion()
    {
        try
        {
            return Installer.Find(_payload) is { } package ? Installer.VersionOf(package) : null;
        }
        catch (Exception) when (_attempt is not null)
        {
            // Already reporting a failure, which matters more than this one.
            return null;
        }
    }

    private Grid Step(StepState state, string text)
    {
        (string glyph, string name) = state switch
        {
            StepState.Done => ("\uE73E", "Done"),
            StepState.Now => ("\uE895", "In progress"),
            _ => ("\uE915", "Waiting"),
        };
        double size = Scaled(BodySize) * 16 / BodySize;
        var icon = new TextBlock { Text = glyph, FontFamily = (FontFamily)Root.FindResource("Icons"), FontSize = size, VerticalAlignment = VerticalAlignment.Center };
        icon.SetResourceReference(TextBlock.ForegroundProperty, "Accent");
        AutomationProperties.SetName(icon, name);
        var label = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
        if (state is StepState.Waiting) label.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        if (state is StepState.Now) _current = label;
        Grid.SetColumn(label, 1);

        var row = new Grid { Margin = new Thickness(0, 0, 0, 9), MinHeight = 20 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(size + 12) });
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.Children.Add(icon);
        row.Children.Add(label);
        return row;
    }

    private void AddLinkIcon(Button button, string text)
    {
        var content = new StackPanel { Orientation = Orientation.Horizontal };
        content.Children.Add(new TextBlock { Text = text });
        content.Children.Add(new TextBlock
        {
            Text = "\uE8A7",
            FontFamily = (FontFamily)Root.FindResource("Icons"),
            FontSize = Scaled(14) * 12 / 14,
            Margin = new Thickness(8, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
        });
        button.Content = content;
        AutomationProperties.SetName(button, text + ", opens in your browser");
    }

    private void Announce(string text)
    {
        AutomationProperties.SetName(Body, text);
        if (AutomationPeer.ListenerExists(AutomationEvents.LiveRegionChanged))
            UIElementAutomationPeer.CreatePeerForElement(Body)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }

    /// <summary>Big text grows less than small text, so the window still fits a laptop at the largest setting.</summary>
    private double Scaled(double size) => size + Math.Max(18 - Math.E * Math.Log(size), 0) * (_textScale - 1);

    private void OnScrollChanged(object sender, ScrollChangedEventArgs e) => Scroller.Focusable = Scroller.ScrollableHeight > 0;

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
}

/// <summary>Tells a screen reader about each new state.</summary>
internal sealed class LiveRegion : StackPanel
{
    protected override AutomationPeer OnCreateAutomationPeer() => new FrameworkElementAutomationPeer(this);
}
