using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Screenbox.Helpers;

/// <summary>
/// Shows a page header's button names only while they fit beside its title. Without room the buttons show their icons
/// alone, with the name in the tooltip, as the narrowest window does already, rather than running off the window's edge.
/// </summary>
internal sealed class HeaderButtonLabels
{
    private static readonly Thickness LabelledPadding = new(14, 0, 14, 0);
    private static readonly Thickness IconPadding = new(11, 0, 11, 0);

    private readonly Grid _header;
    private readonly FrameworkElement _host;
    private readonly FrameworkElement _buttons;
    private readonly (Button Button, TextBlock Label)[] _items;
    private double _labelledWidth;
    private int _visibleButtons;

    /// <summary>Creates the helper, which follows the header's size from then on.</summary>
    /// <param name="header">The header grid, with the buttons in a column of their own.</param>
    /// <param name="host">What the header stretches across. A grid wider than its room keeps its own width and is clipped, so the room is read here.</param>
    /// <param name="buttons">The panel that holds the buttons.</param>
    /// <param name="items">Each button with the text beside its icon.</param>
    public HeaderButtonLabels(Grid header, FrameworkElement host, FrameworkElement buttons, params (Button Button, TextBlock Label)[] items)
    {
        _header = header;
        _host = host;
        _buttons = buttons;
        _items = items;
        // The title and count change size without the page or the buttons doing so, as when the count arrives.
        foreach (UIElement child in header.Children)
        {
            if (child is FrameworkElement element) element.SizeChanged += OnSizeChanged;
        }

        host.SizeChanged += OnSizeChanged;
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs e) => Update();

    private void Update()
    {
        // The width with names can only be read while they show. A visual state that hides them, as the narrowest
        // window does, wins over the values set here, so its icon-only width is never taken for the named one.
        bool isLabelled = false;
        int visibleButtons = 0;
        foreach ((Button button, TextBlock label) in _items)
        {
            if (button.Visibility != Visibility.Visible) continue;
            visibleButtons++;
            isLabelled |= label.Visibility == Visibility.Visible;
        }

        // A button shown or hidden makes the width with names unknown again: try the names, and measure them.
        if (visibleButtons != _visibleButtons)
        {
            _visibleButtons = visibleButtons;
            _labelledWidth = 0;
        }

        if (isLabelled) _labelledWidth = _buttons.ActualWidth;

        double room = _host.ActualWidth - _header.Padding.Left - _header.Padding.Right
                      - _header.ColumnSpacing * (_header.ColumnDefinitions.Count - 1);
        foreach (UIElement child in _header.Children)
        {
            if (child != _buttons && child is FrameworkElement { Visibility: Visibility.Visible } element)
            {
                room -= element.ActualWidth + element.Margin.Left + element.Margin.Right;
            }
        }

        bool fits = _labelledWidth <= room;
        foreach ((Button button, TextBlock label) in _items)
        {
            label.Visibility = fits ? Visibility.Visible : Visibility.Collapsed;
            button.Padding = fits ? LabelledPadding : IconPadding;
        }
    }
}
