using System;
using Screenbox.Core.Enums;

namespace Screenbox.Core.Helpers;

/// <summary>
/// Maps the App theme list in Settings to the stored <see cref="ThemeOption"/>. The list reads Light, Dark, Ultra dark,
/// Use system setting, the order the app settings guidelines recommend with Ultra dark beside Dark, while the stored
/// values keep their numbers.
/// </summary>
public static class ThemeOptionOrder
{
    private static readonly ThemeOption[] Order = [ThemeOption.Light, ThemeOption.Dark, ThemeOption.UltraDark, ThemeOption.Auto];

    /// <summary>Gets a theme's position in the list, or -1 for a stored value the list does not show.</summary>
    public static int ToIndex(ThemeOption theme) => Array.IndexOf(Order, theme);

    /// <summary>Gets the theme at a position in the list.</summary>
    /// <exception cref="IndexOutOfRangeException">The position is not in the list.</exception>
    public static ThemeOption FromIndex(int index) => Order[index];
}
