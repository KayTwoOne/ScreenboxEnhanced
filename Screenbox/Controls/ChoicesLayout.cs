using System;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;
using Windows.UI.ViewManagement;
using Windows.UI.Xaml;

namespace Screenbox.Controls;

/// <summary>
/// A settings card's choices in four equal columns, or two when four do not fit: three would leave Bar size's 125% alone.
/// Large text can leave room for only one. Every card switches at the same width, so the choices stay one width down the page.
/// </summary>
/// <remarks>
/// It makes every button at once. A layout that only makes those near the screen, as UniformGridLayout does, loses the
/// choice of a card further down the page, because RadioButtons marks it on loading and forgets it when its button goes.
/// </remarks>
public sealed partial class ChoicesLayout : NonVirtualizingLayout
{
    private readonly double _textScale = new UISettings().TextScaleFactor;

    /// <summary>The least width of a choice at the normal text size.</summary>
    public double MinItemWidth { get; set; } = 1;

    /// <summary>The gap between choices, both ways.</summary>
    public double Spacing { get; set; }

    protected override Size MeasureOverride(NonVirtualizingLayoutContext context, Size availableSize)
    {
        double width = double.IsInfinity(availableSize.Width) ? (4 * MinItemWidth * _textScale) + (3 * Spacing) : availableSize.Width;
        (int columns, double itemWidth) = GetColumns(width);
        foreach (UIElement choice in context.Children) choice.Measure(new Size(itemWidth, double.PositiveInfinity));

        int rows = (context.Children.Count + columns - 1) / columns;
        return new Size(width, Math.Max(0, (rows * (GetRowHeight(context) + Spacing)) - Spacing));
    }

    protected override Size ArrangeOverride(NonVirtualizingLayoutContext context, Size finalSize)
    {
        (int columns, double itemWidth) = GetColumns(finalSize.Width);
        double rowHeight = GetRowHeight(context);
        for (int i = 0; i < context.Children.Count; i++)
        {
            context.Children[i].Arrange(new Rect(
                i % columns * (itemWidth + Spacing), i / columns * (rowHeight + Spacing), itemWidth, rowHeight));
        }

        return finalSize;
    }

    private static double GetRowHeight(NonVirtualizingLayoutContext context)
    {
        double height = 0;
        foreach (UIElement choice in context.Children) height = Math.Max(height, choice.DesiredSize.Height);
        return height;
    }

    private (int Columns, double ItemWidth) GetColumns(double width)
    {
        double least = MinItemWidth * _textScale;
        int columns = width >= (4 * least) + (3 * Spacing) ? 4 : width >= (2 * least) + Spacing ? 2 : 1;
        return (columns, Math.Max(0, ((width + Spacing) / columns) - Spacing));
    }
}
