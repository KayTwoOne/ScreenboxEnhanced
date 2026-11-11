using System;
using System.Collections.Generic;
using CommunityToolkit.Mvvm.Messaging;
using CommunityToolkit.WinUI;
using Microsoft.Extensions.Logging;
using Screenbox.Core.Enums;
using Screenbox.Core.Helpers;
using Screenbox.Core.Messages;
using Screenbox.Core.Services;
using Windows.System;
using Windows.UI;
using Windows.UI.ViewManagement;
using Windows.UI.Xaml;

namespace Screenbox.Helpers;

/// <summary>
/// Applies the Appearance settings to the app's resources at start-up, and again whenever Settings or Windows
/// changes them.
/// </summary>
public static class AppearanceResources
{
    /// <summary>The library tile sizes in App.xaml that Tile size scales, on both the common and the wide tiles.</summary>
    private static readonly string[] TileSizeKeys =
    [
        "CommonGridViewItemWidth",
        "CommonGridViewItemThumbnailHeight",
        "WideGridViewItemWidth",
        "WideGridViewItemThumbnailHeight",
    ];

    // App.xaml's values, read before the first change. They are the Medium size.
    private static readonly Dictionary<string, double> MediumTileSizes = [];

    // Held in a field because its change event stops firing once it is collected.
    private static readonly UISettings UISettings = new();

    private static readonly object Recipient = new();
    private static ISettingsService? _settings;
    private static DispatcherQueue? _dispatcherQueue;
    private static DispatcherQueueTimer? _themeRefreshTimer;

    /// <summary>Raised on the UI thread after the accent has been applied.</summary>
    public static event Action? AccentChanged;

    /// <summary>The colour the settings asked for when the accent was last applied, before any adjustment.</summary>
    public static Color RequestedAccent { get; private set; } = AccentPalette.Ember;

    /// <summary>The Windows accent colour.</summary>
    public static Color WindowsAccent => UISettings.GetColorValue(UIColorType.Accent);

    /// <summary>
    /// Applies the saved appearance and starts following changes. Call on the UI thread, after
    /// <see cref="EmberThemeResources.Apply"/> has put the tokens in place.
    /// </summary>
    public static void Initialize(ISettingsService settings)
    {
        if (_settings is not null) return;
        _settings = settings;
        _dispatcherQueue = DispatcherQueue.GetForCurrentThread();

        ApplyAccent();
        ApplyTileSize();
        UISettings.ColorValuesChanged += UISettings_ColorValuesChanged;
        WeakReferenceMessenger.Default.Register<object, SettingsChangedMessage>(Recipient, static (_, message) => OnSettingsChanged(message));
    }

    /// <summary>
    /// Gets one of the library tile sizes, such as <c>WideGridViewItemWidth</c>, at a Tile size setting. Not a number,
    /// which lets the layout decide, if the sizes could not be read.
    /// </summary>
    public static double GetTileSize(string key, int size) =>
        MediumTileSizes.TryGetValue(key, out double medium) ? TileSizeScale.Scale(medium, (TileSizeOption)size) : double.NaN;

    /// <summary>
    /// Gets one of the library tile sizes at the current setting. Tile templates call this each time they build a
    /// tile: a StaticResource there is fixed when App.xaml loads, before the setting has been applied.
    /// </summary>
    public static double TileSize(string key) => (double)Application.Current.Resources[key];

    private static void OnSettingsChanged(SettingsChangedMessage message)
    {
        if (message.SettingsName is nameof(ISettingsService.AccentMode) or nameof(ISettingsService.CustomAccent))
        {
            ApplyAccentLive();
        }
        else if (message.SettingsName is nameof(ISettingsService.TileSize))
        {
            ApplyTileSize();
        }
    }

    /// <summary>
    /// Writes the scaled tile sizes over App.xaml's. Pages read them as static resources while they are built, so a
    /// page that is already open keeps its tiles until it is opened again.
    /// </summary>
    private static void ApplyTileSize()
    {
        if (_settings is null) return;

        try
        {
            ResourceDictionary resources = Application.Current.Resources;
            foreach (string key in TileSizeKeys)
            {
                if (!MediumTileSizes.TryGetValue(key, out double medium))
                {
                    medium = MediumTileSizes[key] = (double)resources[key];
                }

                resources[key] = TileSizeScale.Scale(medium, _settings.TileSize);
            }
        }
        catch (Exception e)
        {
            // Medium tiles are a better outcome than a crash.
            DefaultLogging.CreateLogger(nameof(AppearanceResources)).LogError(e, "Could not apply the tile size.");
        }
    }

    private static void UISettings_ColorValuesChanged(UISettings sender, object args)
    {
        // Raised off the UI thread. Applied in every mode so the Windows swatch in Settings stays current too.
        _dispatcherQueue?.TryEnqueue(ApplyAccentLive);
    }

    /// <summary>
    /// Applies the accent while the app is open. WinUI's own controls, such as buttons, toggles and the navigation
    /// pane, keep the brushes they resolved when they were built, so they only take the new colours once the theme is
    /// applied again. That restyles every open control, so it waits for the colour picker to settle.
    /// </summary>
    private static void ApplyAccentLive()
    {
        ApplyAccent();
        _themeRefreshTimer ??= _dispatcherQueue?.CreateTimer();
        _themeRefreshTimer?.Debounce(ReapplyTheme, TimeSpan.FromMilliseconds(250));
    }

    private static void ReapplyTheme()
    {
        if (Window.Current?.Content is not FrameworkElement root) return;

        // Both changes land before the next frame is drawn, so nothing flashes.
        ElementTheme theme = root.RequestedTheme;
        root.RequestedTheme = root.ActualTheme == ElementTheme.Light ? ElementTheme.Dark : ElementTheme.Light;
        root.RequestedTheme = theme;
    }

    private static void ApplyAccent()
    {
        if (_settings is null) return;

        try
        {
            Color windowsAccent = _settings.AccentMode == AccentOption.Windows ? WindowsAccent : default;
            RequestedAccent = AccentPalette.Resolve(_settings.AccentMode, _settings.CustomAccent, windowsAccent);
            EmberThemeResources.ApplyAccent(
                Application.Current,
                AccentPalette.Create(RequestedAccent, isDarkTheme: true),
                AccentPalette.Create(RequestedAccent, isDarkTheme: false));
        }
        catch (Exception e)
        {
            // The colours already in place are a better outcome than a crash.
            DefaultLogging.CreateLogger(nameof(AppearanceResources)).LogError(e, "Could not apply the accent colour.");
        }

        AccentChanged?.Invoke();
    }
}
