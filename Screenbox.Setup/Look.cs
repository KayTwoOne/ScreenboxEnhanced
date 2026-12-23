using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace Screenbox.Setup;

/// <summary>The colours, which are those of the app's own Ember theme.</summary>
internal sealed class Look(string page, string hover, string sub, string control, string text, string muted, string accent, string accentHover, string onAccent, string? onHover = null)
{
    public static readonly Look Dark = new("#15100D", "#2B221D", "#3D3129", "#9A8778", "#F8F0E7", "#C2B4A8", "#FF6D45", "#FF8560", "#1A0B05");
    public static readonly Look Light = new("#F6EFE6", "#EFE6DA", "#DCCFBF", "#7E6C5D", "#1B1411", "#5C4E44", "#BF3517", "#A92C11", "#FFF8F1");

    public IReadOnlyDictionary<string, Color> Colours { get; } = new Dictionary<string, Color>
    {
        ["Page"] = Parse(page),
        ["Hover"] = Parse(hover),
        ["Sub"] = Parse(sub),
        ["Control"] = Parse(control),
        ["Text"] = Parse(text),
        ["Muted"] = Parse(muted),
        ["Accent"] = Parse(accent),
        ["AccentHover"] = Parse(accentHover),
        ["OnAccent"] = Parse(onAccent),
        ["OnHover"] = Parse(onHover ?? text),
    };

    public static Look Current() =>
        SystemParameters.HighContrast ? HighContrast(SystemColors.WindowColor, SystemColors.WindowTextColor, SystemColors.HighlightColor, SystemColors.HighlightTextColor)
        : Setting(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) == 0 ? Dark : Light;

    public static Look HighContrast(Color window, Color text, Color highlight, Color highlightText)
    {
        string w = window.ToString(), t = text.ToString(), h = highlight.ToString(), on = highlightText.ToString();
        return new Look(w, h, t, t, t, t, h, h, on, on);
    }

    /// <summary>Windows' text size setting, from 1 to 2.25.</summary>
    public static double TextScale() => Math.Min(Math.Max(Setting(@"Software\Microsoft\Accessibility", "TextScaleFactor", 100), 100), 225) / 100.0;

    private static int Setting(string key, string name, int otherwise) =>
        Registry.GetValue(@"HKEY_CURRENT_USER\" + key, name, otherwise) as int? ?? otherwise;

    private static Color Parse(string colour) => (Color)ColorConverter.ConvertFromString(colour);
}
