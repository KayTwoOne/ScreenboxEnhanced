using System;
using System.Diagnostics;
using Windows.UI.ViewManagement;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;

namespace Screenbox.Helpers;

/// <summary>
/// Applies the Ember tokens from <c>Styles/Ember.xaml</c> to the colour brushes WinUI defines.
/// </summary>
/// <remarks>
/// WinUI's control keys, such as <c>ButtonForeground</c>, are aliases of its colour brushes, such as
/// <c>TextFillColorPrimaryBrush</c>. Writing the colour into the brush object those aliases already point at reaches
/// every control, whichever order the aliases were resolved in, and leaves the objects in place so a later accent
/// change can update open pages. It has to run before any control applies a style, so <see cref="App"/> calls it
/// straight after loading its resources. A local value also clears the theme reference on brushes such as
/// <c>AccentFillColorDefaultBrush</c>, so a theme change does not put the Windows accent back.
/// </remarks>
internal static class EmberThemeResources
{
    private const string DarkThemeKey = "Default";
    private const string LightThemeKey = "Light";
    private const string HighContrastThemeKey = "HighContrast";
    private const string TextFontKey = "ContentControlThemeFontFamily";
    private const string EmberMarkerKey = "EmberPageBrush";
    private const double BodyLineHeight = 20;
    private const double CaptionLineHeight = 16;

    // Each new window raises OnWindowCreated, and the app's resources only need this once.
    private static bool _isApplied;

    /// <summary>
    /// Maps each token to the WinUI brushes that take its colour. Every key exists in the theme
    /// dictionaries of WinUI 2.8.7. High Contrast is left alone because those brushes are system colours already.
    /// </summary>
    private static readonly (string Token, string[] NativeBrushes)[] NativeBrushMap =
    [
        ("EmberPageBrush", ["SolidBackgroundFillColorBaseBrush", "ApplicationPageBackgroundThemeBrush"]),
        ("EmberSurfaceBrush", ["CardBackgroundFillColorDefaultBrush"]),
        ("EmberSurfaceHoverBrush", ["SubtleFillColorSecondaryBrush"]),
        ("EmberSurfacePressedBrush", ["SubtleFillColorTertiaryBrush"]),
        ("EmberStrokeSubtleBrush", ["CardStrokeColorDefaultBrush", "DividerStrokeColorDefaultBrush"]),
        ("EmberStrokeControlBrush", ["ControlStrongStrokeColorDefaultBrush"]),
        ("EmberTextBrush", ["TextFillColorPrimaryBrush"]),
        ("EmberTextMutedBrush", ["TextFillColorSecondaryBrush", "TextFillColorTertiaryBrush"]),
        ("EmberAccentBrush",
        [
            "AccentFillColorDefaultBrush",
            "AccentFillColorSelectedTextBackgroundBrush",
            "AccentTextFillColorPrimaryBrush",
            "AccentTextFillColorSecondaryBrush",
            "AccentTextFillColorTertiaryBrush",
            "SystemFillColorAttentionBrush",
        ]),
        ("EmberAccentHoverBrush", ["AccentFillColorSecondaryBrush"]),
        ("EmberAccentPressedBrush", ["AccentFillColorTertiaryBrush"]),
        ("EmberOnAccentBrush",
        [
            "TextOnAccentFillColorPrimaryBrush",
            "TextOnAccentFillColorSecondaryBrush",
            "TextOnAccentFillColorSelectedTextBrush",
        ]),
        ("EmberDangerBrush", ["SystemFillColorCriticalBrush"]),
        ("EmberFocusOuterBrush", ["FocusStrokeColorOuterBrush"]),
        ("EmberFocusInnerBrush", ["FocusStrokeColorInnerBrush"]),
    ];

    /// <summary>
    /// Writes the token colours into WinUI's brushes for the dark and light themes.
    /// </summary>
    /// <param name="appResources">The application resources, which are WinUI's <c>XamlControlsResources</c>.</param>
    public static void Apply(Application application)
    {
        if (_isApplied) return;
        _isApplied = true;

        try
        {
            ResourceDictionary appResources = application.Resources;
            if (FindEmberDictionary(appResources) is { } ember)
            {
                ApplyToTheme(appResources, ember, DarkThemeKey);
                ApplyToTheme(appResources, ember, LightThemeKey);
                ApplyToTextStyles(appResources, ember);
            }
        }
        catch (Exception e)
        {
            // This runs before the services and the first window exist, so there is no logger yet.
            // The native colours are a better outcome than failing to launch.
            Debug.WriteLine($"Could not apply the Ember tokens: {e}");
        }
    }

    /// <summary>
    /// Points WinUI's text styles at the Ember body font and its line heights.
    /// </summary>
    /// <remarks>
    /// Overriding <c>ContentControlThemeFontFamily</c> only reaches controls. WinUI's <c>BaseTextBlockStyle</c>, which
    /// <c>BodyTextBlockStyle</c>, <c>CaptionTextBlockStyle</c> and the rest derive from, names
    /// <c>XamlAutoFontFamily</c> outright, and its key cannot be replaced from a merged dictionary because
    /// <c>XamlControlsResources</c> finds its own keys first. So its setter is rewritten before the style is sealed.
    /// A sealed setter cannot change, so this one follows High Contrast at launch rather than while running.
    /// </remarks>
    [DynamicWindowsRuntimeCast(typeof(FontFamily))]
    [DynamicWindowsRuntimeCast(typeof(Style))]
    [DynamicWindowsRuntimeCast(typeof(Setter))]
    private static void ApplyToTextStyles(ResourceDictionary appResources, ResourceDictionary ember)
    {
        string themeKey = new AccessibilitySettings().HighContrast ? HighContrastThemeKey : DarkThemeKey;
        if (GetThemeDictionary(ember, themeKey) is { } theme &&
            theme.TryGetValue(TextFontKey, out object? fontValue) && fontValue is FontFamily textFont &&
            appResources.TryGetValue("BaseTextBlockStyle", out object? baseValue) && baseValue is Style { IsSealed: false } baseStyle)
        {
            foreach (SetterBase setterBase in baseStyle.Setters)
            {
                if (setterBase is Setter setter && setter.Property == TextBlock.FontFamilyProperty)
                {
                    setter.Value = textFont;
                    break;
                }
            }
        }

        AddLineHeight(appResources, "BodyTextBlockStyle", BodyLineHeight);
        AddLineHeight(appResources, "BodyStrongTextBlockStyle", BodyLineHeight);
        AddLineHeight(appResources, "CaptionTextBlockStyle", CaptionLineHeight);
    }

    [DynamicWindowsRuntimeCast(typeof(Style))]
    private static void AddLineHeight(ResourceDictionary appResources, string styleKey, double lineHeight)
    {
        if (appResources.TryGetValue(styleKey, out object? value) && value is Style { IsSealed: false } style)
        {
            style.Setters.Add(new Setter(TextBlock.LineHeightProperty, lineHeight));
        }
    }

    [DynamicWindowsRuntimeCast(typeof(SolidColorBrush))]
    private static void ApplyToTheme(ResourceDictionary appResources, ResourceDictionary ember, string themeKey)
    {
        if (GetThemeDictionary(appResources, themeKey) is not { } nativeTheme ||
            GetThemeDictionary(ember, themeKey) is not { } emberTheme)
        {
            return;
        }

        foreach ((string token, string[] nativeBrushes) in NativeBrushMap)
        {
            if (!emberTheme.TryGetValue(token, out object? tokenValue) || tokenValue is not SolidColorBrush tokenBrush)
            {
                continue;
            }

            foreach (string nativeBrushKey in nativeBrushes)
            {
                if (nativeTheme.TryGetValue(nativeBrushKey, out object? nativeValue) && nativeValue is SolidColorBrush nativeBrush)
                {
                    nativeBrush.Color = tokenBrush.Color;

                    // WinUI expresses accent hover and pressed through opacity. The tokens are opaque colours.
                    nativeBrush.Opacity = 1;
                }
            }
        }
    }

    [DynamicWindowsRuntimeCast(typeof(ResourceDictionary))]
    private static ResourceDictionary? GetThemeDictionary(ResourceDictionary owner, string themeKey)
    {
        return owner.ThemeDictionaries.TryGetValue(themeKey, out object? value) ? value as ResourceDictionary : null;
    }

    /// <summary>Finds the merged dictionary holding the tokens. App.xaml merges it last, so the search starts there.</summary>
    private static ResourceDictionary? FindEmberDictionary(ResourceDictionary appResources)
    {
        var mergedDictionaries = appResources.MergedDictionaries;
        for (int i = mergedDictionaries.Count - 1; i >= 0; i--)
        {
            ResourceDictionary dictionary = mergedDictionaries[i];
            if (GetThemeDictionary(dictionary, DarkThemeKey)?.ContainsKey(EmberMarkerKey) is true)
            {
                return dictionary;
            }
        }

        return null;
    }
}
