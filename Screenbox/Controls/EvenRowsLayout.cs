using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;
using Windows.UI.Xaml;

namespace Screenbox.Controls;

/// <summary>
/// Items of one height in as many equal columns as fit, with only the rows near the screen made.
/// </summary>
/// <remarks>
/// WinUI's own UniformGridLayout never finishes measuring a season's cast, which stops the app.
/// One instance belongs to one repeater, because it holds that repeater's elements.
/// </remarks>
public sealed partial class EvenRowsLayout : VirtualizingLayout
{
    private readonly List<UIElement> _elements = [];

    public double MinItemWidth { get; set; } = 1;

    public double ItemHeight { get; set; } = 1;

    public double ColumnSpacing { get; set; }

    public double RowSpacing { get; set; }

    protected override Size MeasureOverride(VirtualizingLayoutContext context, Size availableSize)
    {
        double width = double.IsInfinity(availableSize.Width) ? MinItemWidth : availableSize.Width;
        (int columns, double itemWidth) = GetColumns(width);
        (int first, int end) = GetRange(context, columns);
        _elements.Clear();
        for (int i = first; i < end; i++)
        {
            UIElement element = context.GetOrCreateElementAt(i);
            element.Measure(new Size(itemWidth, ItemHeight));
            _elements.Add(element);
        }

        int rows = (context.ItemCount + columns - 1) / columns;
        return new Size(width, Math.Max(0, (rows * (ItemHeight + RowSpacing)) - RowSpacing));
    }

    /// <summary>Gives the elements back, or a new source would show under the old one's people.</summary>
    protected override void OnItemsChangedCore(VirtualizingLayoutContext context, object source, NotifyCollectionChangedEventArgs args)
    {
        foreach (UIElement element in _elements) context.RecycleElement(element);
        _elements.Clear();
        base.OnItemsChangedCore(context, source, args);
    }

    protected override Size ArrangeOverride(VirtualizingLayoutContext context, Size finalSize)
    {
        (int columns, double itemWidth) = GetColumns(finalSize.Width);
        (int first, int end) = GetRange(context, columns);
        for (int i = first; i < end; i++)
        {
            context.GetOrCreateElementAt(i).Arrange(new Rect(
                i % columns * (itemWidth + ColumnSpacing), i / columns * (ItemHeight + RowSpacing), itemWidth, ItemHeight));
        }

        return finalSize;
    }

    private (int Columns, double ItemWidth) GetColumns(double width)
    {
        int columns = Math.Max(1, (int)((width + ColumnSpacing) / (MinItemWidth + ColumnSpacing)));
        return (columns, Math.Max(0, ((width + ColumnSpacing) / columns) - ColumnSpacing));
    }

    /// <summary>Gets the items in the rows that reach into the area to fill, which the repeater makes larger than the screen.</summary>
    private (int First, int End) GetRange(VirtualizingLayoutContext context, int columns)
    {
        Rect area = context.RealizationRect;
        if (area.Height <= 0) return (0, 0);
        double pitch = ItemHeight + RowSpacing;
        int count = context.ItemCount;
        double first = Math.Floor(area.Y / pitch) * columns;
        double end = Math.Ceiling((area.Y + area.Height) / pitch) * columns;
        return ((int)Math.Clamp(first, 0, count), (int)Math.Clamp(end, 0, count));
    }
}
