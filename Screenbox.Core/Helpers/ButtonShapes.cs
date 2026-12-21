using Screenbox.Core.Enums;

namespace Screenbox.Core.Helpers;

/// <summary>The corner radii behind the Button shape setting.</summary>
/// <remarks>
/// Rounder gives each height of control half its height, so the ends are true half circles. XAML holds a larger radius
/// to half the height but not across, which draws a squashed oval, so one radius cannot serve every height.
/// </remarks>
public static class ButtonShapes
{
    /// <summary>
    /// Gets the radius WinUI's own controls take: buttons, fields and drop-downs, which are 32 px tall. Rounder is 16, a
    /// full pill at that height, which keeps a box of several lines or a card from turning into a pill of its own.
    /// </summary>
    public static double GetControlRadius(ButtonShapeOption shape) => shape switch
    {
        ButtonShapeOption.Rounder => 16,
        ButtonShapeOption.Square => 0,
        _ => 4
    };

    /// <summary>Gets the radius for the 36 px buttons in page headers and the sidebar's items.</summary>
    public static double GetMediumControlRadius(ButtonShapeOption shape) =>
        shape == ButtonShapeOption.Rounder ? 18 : GetControlRadius(shape);

    /// <summary>Gets the radius for buttons and choices 44 px tall.</summary>
    public static double GetTallControlRadius(ButtonShapeOption shape) =>
        shape == ButtonShapeOption.Rounder ? 22 : GetControlRadius(shape);

    /// <summary>
    /// Gets the radius for check boxes and menu rows, which never go round: a round check box reads as a radio button,
    /// and a round row inside a square-cornered menu touches its edge.
    /// </summary>
    public static double GetSmallRadius(ButtonShapeOption shape) => shape == ButtonShapeOption.Square ? 0 : 4;
}
